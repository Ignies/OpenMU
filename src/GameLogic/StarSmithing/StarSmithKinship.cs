// <copyright file="StarSmithKinship.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Kinship (Readme.md "PR 7c contract"): the party member nearest the wearer (alive, same map, within
/// <see cref="Range"/> tiles, the lower party index on a tie) gets the wearer's Kinship worn value times the wearer's
/// smithed boosts, as the wearer itself gets them, into its own boost pools, so its own total caps hold. A share is never
/// shared again: it is made of the giver's own worn items.
/// </summary>
public static class StarSmithKinship
{
    /// <summary>The tiles within which a party member can be the receiver.</summary>
    public const double Range = 10;

    private static readonly object Sync = new();

    private static readonly Dictionary<Player, Grant> Grants = [];

    /// <summary>
    /// The receiver of a giver's share now.
    /// </summary>
    /// <param name="giver">The giver.</param>
    /// <returns>The receiver, or null.</returns>
    public static Player? ReceiverOf(Player giver)
    {
        lock (Sync)
        {
            return Grants.TryGetValue(giver, out var grant) ? grant.Receiver : null;
        }
    }

    /// <summary>
    /// Makes a giver's share again: to its nearest party member now, with its boosts and Kinship now; nothing when it
    /// has none, is dead or has nobody in range.
    /// </summary>
    /// <param name="giver">The giver.</param>
    public static void Refresh(Player giver)
    {
        lock (Sync)
        {
            var kin = Math.Clamp((double)StarSmithCombat.Worn(giver, StarSmithEffectKind.Kinship, false), 0, 1);
            var receiver = kin > 0 ? Nearest(giver) : null;
            var shares = receiver is null ? [] : Shares(giver, kin);
            Grants.TryGetValue(giver, out var old);
            if (old is not null && ReferenceEquals(old.Receiver, receiver) && old.Same(shares))
            {
                return;
            }

            old?.Take();
            Grants.Remove(giver);
            if (receiver is not null && shares.Count > 0)
            {
                Grants[giver] = Grant.Give(receiver, shares);
            }
        }
    }

    /// <summary>
    /// After a player moved: its own share, its party's and every share it receives are made again.
    /// </summary>
    /// <param name="player">The player.</param>
    public static void Moved(Player player)
    {
        var givers = new List<Player> { player };
        if (player.Party is { } party)
        {
            givers.AddRange(party.PartyList.OfType<Player>().Where(m => !ReferenceEquals(m, player)));
        }

        lock (Sync)
        {
            givers.AddRange(Grants.Where(g => ReferenceEquals(g.Value.Receiver, player)).Select(g => g.Key));
        }

        foreach (var giver in givers.Distinct())
        {
            Refresh(giver);
        }
    }

    /// <summary>
    /// The giver's party member nearest to it.
    /// </summary>
    private static Player? Nearest(Player giver)
    {
        if (!giver.IsAlive || giver.CurrentMap is not { } map || giver.Party is not { } party)
        {
            return null;
        }

        return party.PartyList.OfType<Player>()
            .Select((member, index) => (Member: member, Index: index))
            .Where(x => !ReferenceEquals(x.Member, giver) && x.Member.IsAlive && x.Member.CurrentMap == map && x.Member.Attributes is not null && x.Member.GetDistanceTo(giver) <= Range)
            .OrderBy(x => x.Member.GetDistanceTo(giver))
            .ThenBy(x => x.Index)
            .Select(x => x.Member)
            .FirstOrDefault();
    }

    /// <summary>
    /// Per stat and context, the giver's boosts as it gets them (each worn item at most the per-item cap, summed, at
    /// most the total cap), times its Kinship.
    /// </summary>
    private static Dictionary<(StarSmithBoostStat Stat, bool Pvp), double> Shares(Player giver, double kin)
    {
        var sums = new Dictionary<(StarSmithBoostStat Stat, bool Pvp), double>();
        if (StarSmithingFeaturePlugIn.Get(giver.GameContext)?.Balance is not { } balance || giver.Inventory is not { } inventory)
        {
            return sums;
        }

        foreach (var item in inventory.EquippedItems)
        {
            if (item.Durability <= 0 || item is not IIdentifiable { Id: var id })
            {
                continue;
            }

            foreach (var boost in StarSmithBoostBook.Get(id))
            {
                foreach (var pvp in StarSmithBalance.HasPvpValue(boost.Stat) ? new[] { false, true } : [false])
                {
                    sums[(boost.Stat, pvp)] = sums.GetValueOrDefault((boost.Stat, pvp)) + Math.Clamp(boost.Value / 100.0, 0, balance.PerItem(boost.Stat, pvp));
                }
            }
        }

        foreach (var key in sums.Keys.ToList())
        {
            sums[key] = Math.Clamp(sums[key], 0, balance.Total(key.Stat, key.Pvp)) * kin;
        }

        return sums.Where(s => s.Value > 0).ToDictionary(s => s.Key, s => s.Value);
    }

    /// <summary>
    /// A share given: the receiver and the elements put into its pools.
    /// </summary>
    private sealed class Grant
    {
        private readonly List<(AttributeDefinition Pool, IElement Element)> _elements = [];

        private readonly Dictionary<(StarSmithBoostStat Stat, bool Pvp), double> _shares;

        private Grant(Player receiver, Dictionary<(StarSmithBoostStat Stat, bool Pvp), double> shares)
        {
            this.Receiver = receiver;
            this._shares = shares;
        }

        public Player Receiver { get; }

        public static Grant Give(Player receiver, Dictionary<(StarSmithBoostStat Stat, bool Pvp), double> shares)
        {
            var grant = new Grant(receiver, shares);
            if (receiver.Attributes is not { } attributes)
            {
                return grant;
            }

            (receiver.GameContext.ItemPowerUpFactory as StarSmithItemPowerUpFactory)?.EnsureBridged(attributes);
            foreach (var ((stat, pvp), value) in shares)
            {
                var pool = StarSmithItemPowerUpFactory.PoolOf(stat, pvp);
                var element = new ConstantElement((float)value);
                attributes.AddElement(element, pool);
                grant._elements.Add((pool, element));
            }

            return grant;
        }

        public bool Same(Dictionary<(StarSmithBoostStat Stat, bool Pvp), double> shares)
            => shares.Count == this._shares.Count && shares.All(s => this._shares.TryGetValue(s.Key, out var value) && Math.Abs(value - s.Value) < 1e-6);

        public void Take()
        {
            if (this.Receiver.Attributes is { } attributes)
            {
                foreach (var (pool, element) in this._elements)
                {
                    attributes.RemoveElement(element, pool);
                }
            }

            this._elements.Clear();
        }
    }
}
