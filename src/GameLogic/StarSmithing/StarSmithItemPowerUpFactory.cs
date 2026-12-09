// <copyright file="StarSmithItemPowerUpFactory.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

using System.Runtime.CompilerServices;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.Persistence;

/// <summary>
/// The power-up factory decorator of smithed boosts (Readme.md "PR 6 contract", "Boosts in play") and of the layers'
/// effects (Readme.md "PR 7b-1 contract"). A worn item's boosts and effects, each clamped to its per-item cap, go into
/// a pool attribute per stat or kind and context; one capped element per pool feeds the real attribute, so the sum over
/// all worn items never passes the total cap, whichever item came first, and is recounted when one comes off. Caps are
/// clamped to the code ceilings. While Star Smithing is off nothing is added.
/// </summary>
/// <param name="inner">The factory it decorates.</param>
/// <param name="balance">The balance tables, or null while Star Smithing is off.</param>
/// <param name="effects">The world's effects, or null while Star Smithing is off.</param>
public sealed class StarSmithItemPowerUpFactory(IItemPowerUpFactory inner, Func<StarSmithBalance?> balance, Func<StarSmithEffectTable?>? effects = null) : IItemPowerUpFactory
{
    private static readonly StarSmithBoostStat[] AllStats = Enum.GetValues<StarSmithBoostStat>();

    /// <summary>The pools: per stat, against monsters (index 0) and against players (index 1).</summary>
    private static readonly AttributeDefinition[,] Pools = CreatePools();

    /// <summary>The effect pools: per kind (its byte), against monsters (index 0) and against players (index 1).</summary>
    private static readonly AttributeDefinition[,] EffectPools = CreateEffectPools();

    private static readonly ConditionalWeakTable<AttributeSystem, object> Bridged = new();

    /// <summary>The effect kinds already fed into each attribute system.</summary>
    private static readonly ConditionalWeakTable<AttributeSystem, HashSet<StarSmithEffectKind>> BridgedEffects = new();

    /// <inheritdoc />
    public IEnumerable<PowerUpWrapper> GetPowerUps(Item item, AttributeSystem attributeSystem)
    {
        foreach (var powerUp in inner.GetPowerUps(item, attributeSystem))
        {
            yield return powerUp;
        }

        if (item.Durability <= 0
            || !InventoryConstants.IsEquippedSlot(item.ItemSlot)
            || item is not IIdentifiable { Id: var id })
        {
            yield break;
        }

        if (balance() is { } table && StarSmithBoostBook.Get(id) is { Count: > 0 } boosts)
        {
            this.Bridge(attributeSystem);
            foreach (var boost in boosts)
            {
                var value = boost.Value / 100.0;
                yield return new PowerUpWrapper(new ConstantElement((float)Math.Clamp(value, 0, table.PerItem(boost.Stat, pvp: false))), Pools[(int)boost.Stat, 0], attributeSystem);
                if (StarSmithBalance.HasPvpValue(boost.Stat))
                {
                    yield return new PowerUpWrapper(new ConstantElement((float)Math.Clamp(value, 0, table.PerItem(boost.Stat, pvp: true))), Pools[(int)boost.Stat, 1], attributeSystem);
                }
            }
        }

        if (effects?.Invoke() is { } effectTable && StarSmithLayerBook.Get(id) is { Count: > 0 } layers)
        {
            foreach (var ((kind, pvp), sum) in Sums(effectTable, layers))
            {
                this.BridgeEffect(attributeSystem, kind);
                yield return new PowerUpWrapper(new ConstantElement((float)Math.Clamp(sum, 0, effectTable.PerItem(kind, pvp))), EffectPools[(int)kind, pvp ? 1 : 0], attributeSystem);
            }
        }
    }

    /// <inheritdoc />
    public IEnumerable<PowerUpWrapper> GetSetPowerUps(IEnumerable<Item> equippedItems, AttributeSystem attributeSystem, GameConfiguration gameConfiguration)
        => inner.GetSetPowerUps(equippedItems, attributeSystem, gameConfiguration);

    /// <summary>
    /// The pool attribute of a boost stat (Kinship puts a share into a receiver's pools, PR 7c).
    /// </summary>
    /// <param name="stat">The stat.</param>
    /// <param name="pvp">Whether the pool against players.</param>
    /// <returns>The pool.</returns>
    internal static AttributeDefinition PoolOf(StarSmithBoostStat stat, bool pvp) => Pools[(int)stat, pvp ? 1 : 0];

    /// <summary>
    /// Feeds the boost pools of an attribute system into their attributes through the total caps, once.
    /// </summary>
    /// <param name="attributeSystem">The attribute system.</param>
    internal void EnsureBridged(AttributeSystem attributeSystem) => this.Bridge(attributeSystem);

    /// <summary>
    /// Per kind and context, the sum of an item's layers whose effect is on.
    /// </summary>
    private static Dictionary<(StarSmithEffectKind Kind, bool Pvp), double> Sums(StarSmithEffectTable table, IReadOnlyList<StarSmithLayer> layers)
    {
        var sums = new Dictionary<(StarSmithEffectKind Kind, bool Pvp), double>();
        foreach (var layer in layers)
        {
            if (table.EffectOf(layer.Number) is not { } effect || !table.IsOn(effect.Kind))
            {
                continue;
            }

            foreach (var pvp in StarSmithEffects.Contexts(effect.Kind))
            {
                sums[(effect.Kind, pvp)] = sums.GetValueOrDefault((effect.Kind, pvp)) + table.ValueOf(effect, layer.Tier, pvp);
            }
        }

        return sums;
    }

    /// <summary>
    /// The attribute a pool feeds, how its value maps, and how it aggregates.
    /// </summary>
    private static (AttributeDefinition Target, Func<double, float> Map, AggregateType Type) TargetOf(StarSmithBoostStat stat, bool pvp) => stat switch
    {
        StarSmithBoostStat.Damage => (pvp ? Stats.StarSmithDamageIncreasePvp : Stats.FinalDamageIncreasePvm, v => (float)(v / 100), AggregateType.AddRaw),
        StarSmithBoostStat.Defense => (pvp ? Stats.DefensePvp : Stats.DefensePvm, v => (float)(1 + (v / 100)), AggregateType.Multiplicate),
        StarSmithBoostStat.MaxHealth => (Stats.MaximumHealth, v => (float)v, AggregateType.AddRaw),
        StarSmithBoostStat.MaxMana => (Stats.MaximumMana, v => (float)v, AggregateType.AddRaw),
        StarSmithBoostStat.AttackSpeed => (Stats.AttackSpeed, v => (float)v, AggregateType.AddRaw),
        StarSmithBoostStat.CriticalRate => (Stats.CriticalDamageChance, v => (float)(v / 100), AggregateType.AddRaw),
        StarSmithBoostStat.ExcellentRate => (Stats.ExcellentDamageChance, v => (float)(v / 100), AggregateType.AddRaw),
        _ => (pvp ? Stats.StarSmithDamageReceiveDecrementPvp : Stats.FinalDamageReceiveDecrementPvm, v => (float)(v / 100), AggregateType.AddRaw),
    };

    private static AttributeDefinition[,] CreatePools()
    {
        var pools = new AttributeDefinition[AllStats.Length, 2];
        foreach (var stat in AllStats)
        {
            for (var pvp = 0; pvp < 2; pvp++)
            {
                var index = ((int)stat * 2) + pvp;
                pools[(int)stat, pvp] = new AttributeDefinition(new Guid($"5E1A2C3D-7B6F-4E21-9C4A-2D8F1B3E7{index:X3}"), $"Star Smith {stat} pool ({(pvp == 0 ? "PvE" : "PvP")})", "The smithed boosts of the worn items before the total cap.");
            }
        }

        return pools;
    }

    private static AttributeDefinition[,] CreateEffectPools()
    {
        var pools = new AttributeDefinition[byte.MaxValue + 1, 2];
        foreach (var definition in StarSmithEffects.All)
        {
            for (var pvp = 0; pvp < 2; pvp++)
            {
                var index = ((int)definition.Kind * 2) + pvp;
                pools[(int)definition.Kind, pvp] = new AttributeDefinition(new Guid($"5E1A2C3D-7B6F-4E21-9C4A-2D8F1B3E8{index:X3}"), $"Star Smith {definition.Kind} effect pool ({(pvp == 0 ? "PvE" : "PvP")})", "The constellation effects of the worn items before the total cap.");
            }
        }

        return pools;
    }

    /// <summary>
    /// Feeds each pool into its attribute through the total cap, once per attribute system.
    /// </summary>
    private void Bridge(AttributeSystem attributeSystem)
    {
        lock (Bridged)
        {
            if (Bridged.TryGetValue(attributeSystem, out _))
            {
                return;
            }

            Bridged.Add(attributeSystem, new object());
        }

        foreach (var stat in AllStats)
        {
            foreach (var pvp in StarSmithBalance.HasPvpValue(stat) ? new[] { false, true } : [false])
            {
                var (target, map, type) = TargetOf(stat, pvp);
                var pool = attributeSystem.GetOrCreateAttribute(Pools[(int)stat, pvp ? 1 : 0]);
                attributeSystem.AddElement(new CappedElement(pool, () => balance()?.Total(stat, pvp) ?? 0, map, type), target);
            }
        }
    }

    /// <summary>
    /// Feeds a kind's pools into its attributes through the total cap, once per attribute system and kind, so only the
    /// attributes of kinds actually worn get an element.
    /// </summary>
    private void BridgeEffect(AttributeSystem attributeSystem, StarSmithEffectKind kind)
    {
        lock (BridgedEffects)
        {
            if (!BridgedEffects.GetValue(attributeSystem, _ => []).Add(kind))
            {
                return;
            }
        }

        foreach (var pvp in StarSmithEffects.Contexts(kind))
        {
            var pool = attributeSystem.GetOrCreateAttribute(EffectPools[(int)kind, pvp ? 1 : 0]);
            foreach (var (target, map, type) in StarSmithEffects.TargetsOf(kind, pvp))
            {
                attributeSystem.AddElement(new CappedElement(pool, () => effects?.Invoke()?.Total(kind, pvp) ?? 0, map, type), target);
            }
        }
    }

    /// <summary>
    /// A pool's value up to the total cap, mapped onto its attribute; it changes when the pool does.
    /// </summary>
    private sealed class CappedElement : IElement
    {
        private readonly IElement _pool;
        private readonly Func<double> _cap;
        private readonly Func<double, float> _map;

        public CappedElement(IElement pool, Func<double> cap, Func<double, float> map, AggregateType aggregateType)
        {
            this._pool = pool;
            this._cap = cap;
            this._map = map;
            this.AggregateType = aggregateType;
            pool.ValueChanged += (_, args) => this.ValueChanged?.Invoke(this, args);
        }

        public event EventHandler? ValueChanged;

        public float Value => this._map(Math.Clamp(this._pool.Value, 0, Math.Max(0, this._cap())));

        public AggregateType AggregateType { get; }
    }
}
