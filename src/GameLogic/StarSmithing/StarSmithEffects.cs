// <copyright file="StarSmithEffects.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// The effect kinds (Readme.md "PR 7b-1 contract", "PR 7b-2 contract"): their facts, the tier scaling and the attributes they
/// feed.
/// </summary>
public static class StarSmithEffects
{
    /// <summary>The per-item cap over the value: the Chroma share.</summary>
    public const double ChromaFactor = 1.2;

    private static readonly int[] Percents = [20, 40, 60, 80, 100, 120];

    private static readonly Dictionary<StarSmithEffectKind, StarSmithEffectDefinition> ByKind = new StarSmithEffectDefinition[]
    {
        new(StarSmithEffectKind.Freedom, StarSmithEffectCategory.Freedom, true, 1, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Lightness, StarSmithEffectCategory.Binding, false, 30, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Endurance, StarSmithEffectCategory.Binding, false, 60, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Steadfast, StarSmithEffectCategory.Binding, true, 1, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Kinship, StarSmithEffectCategory.Binding, false, 25, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Strength, StarSmithEffectCategory.Stats, false, 6, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Agility, StarSmithEffectCategory.Stats, false, 6, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Vitality, StarSmithEffectCategory.Stats, false, 6, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Energy, StarSmithEffectCategory.Stats, false, 6, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Command, StarSmithEffectCategory.Stats, false, 6, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.TheWhole, StarSmithEffectCategory.Stats, false, 3, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Lifeblood, StarSmithEffectCategory.Stats, false, 8, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Wellspring, StarSmithEffectCategory.Stats, false, 8, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Fortitude, StarSmithEffectCategory.Stats, false, 8, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Stamina, StarSmithEffectCategory.Stats, false, 8, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Bulwark, StarSmithEffectCategory.Stats, false, 8, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Swiftness, StarSmithEffectCategory.Stats, true, 12, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.KeenEdge, StarSmithEffectCategory.Offence, false, 5, StarSmithEffectPvp.Half),
        new(StarSmithEffectKind.Brilliance, StarSmithEffectCategory.Offence, false, 5, StarSmithEffectPvp.Half),
        new(StarSmithEffectKind.Twinstrike, StarSmithEffectCategory.Offence, false, 4, StarSmithEffectPvp.Half),
        new(StarSmithEffectKind.Piercing, StarSmithEffectCategory.Offence, false, 4, StarSmithEffectPvp.Half),
        new(StarSmithEffectKind.Wrath, StarSmithEffectCategory.Offence, false, 6, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.EmberBite, StarSmithEffectCategory.Offence, false, 8, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.VenomBite, StarSmithEffectCategory.Offence, false, 10, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Frostbite, StarSmithEffectCategory.Offence, false, 20, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Thunderclap, StarSmithEffectCategory.Offence, false, 8, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Bleed, StarSmithEffectCategory.Offence, false, 10, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Sundering, StarSmithEffectCategory.Offence, false, 10, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Vampire, StarSmithEffectCategory.Offence, false, 3, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.ManaThief, StarSmithEffectCategory.Offence, false, 3, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Executioner, StarSmithEffectCategory.Offence, false, 15, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Giantslayer, StarSmithEffectCategory.Offence, false, 10, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Aegis, StarSmithEffectCategory.Defence, false, 5, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Mirror, StarSmithEffectCategory.Defence, false, 6, StarSmithEffectPvp.Half),
        new(StarSmithEffectKind.Thorns, StarSmithEffectCategory.Defence, false, 20, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Ward, StarSmithEffectCategory.Defence, false, 5, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Evasion, StarSmithEffectCategory.Defence, false, 4, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Renewal, StarSmithEffectCategory.Defence, false, 50, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Shieldwell, StarSmithEffectCategory.Defence, false, 50, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.LastStand, StarSmithEffectCategory.Defence, false, 30, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Unshaken, StarSmithEffectCategory.Defence, false, 40, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Phoenix, StarSmithEffectCategory.Defence, false, 20, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Stoneskin, StarSmithEffectCategory.Defence, false, 10, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Cleanse, StarSmithEffectCategory.Defence, false, 25, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Quickening, StarSmithEffectCategory.Skills, false, 10, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Frugality, StarSmithEffectCategory.Skills, false, 12, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Echo, StarSmithEffectCategory.Skills, false, 5, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Overcharge, StarSmithEffectCategory.Skills, false, 25, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Splinter, StarSmithEffectCategory.Skills, false, 20, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Momentum, StarSmithEffectCategory.Skills, false, 2, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Blink, StarSmithEffectCategory.Triggers, true, 6, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Nova, StarSmithEffectCategory.Triggers, true, 2, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Meteor, StarSmithEffectCategory.Triggers, false, 6, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.LightningCall, StarSmithEffectCategory.Triggers, true, 3, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Haste, StarSmithEffectCategory.Triggers, false, 20, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.SecondWind, StarSmithEffectCategory.Triggers, false, 3, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.TimeSlip, StarSmithEffectCategory.Triggers, false, 4, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Veil, StarSmithEffectCategory.Triggers, true, 3, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Retribution, StarSmithEffectCategory.Triggers, false, 10, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Overflow, StarSmithEffectCategory.Triggers, false, 20, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Rally, StarSmithEffectCategory.Triggers, false, 10, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Fleetfoot, StarSmithEffectCategory.Movement, false, 6, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Prosperity, StarSmithEffectCategory.Fortune, false, 10, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Treasure, StarSmithEffectCategory.Fortune, false, 5, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Wisdom, StarSmithEffectCategory.Fortune, false, 5, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Ruud, StarSmithEffectCategory.Fortune, false, 10, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.LuckyStrike, StarSmithEffectCategory.Fortune, false, 1, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.SmithsEye, StarSmithEffectCategory.Fortune, false, 15, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Reach, StarSmithEffectCategory.Skills, true, 2, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Expanse, StarSmithEffectCategory.Skills, false, 20, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Volley, StarSmithEffectCategory.Skills, true, 1, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Lingering, StarSmithEffectCategory.Skills, false, 25, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Pull, StarSmithEffectCategory.Skills, true, 1, StarSmithEffectPvp.PveOnly),
        new(StarSmithEffectKind.Focus, StarSmithEffectCategory.Skills, false, 25, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Dominion, StarSmithEffectCategory.Control, false, 3, StarSmithEffectPvp.PveOnly),
        new(StarSmithEffectKind.Dread, StarSmithEffectCategory.Control, false, 5, StarSmithEffectPvp.Control),
        new(StarSmithEffectKind.Snare, StarSmithEffectCategory.Control, false, 4, StarSmithEffectPvp.Control),
        new(StarSmithEffectKind.Lull, StarSmithEffectCategory.Control, false, 4, StarSmithEffectPvp.Control),
        new(StarSmithEffectKind.Taunt, StarSmithEffectCategory.Control, false, 50, StarSmithEffectPvp.PveOnly),
        new(StarSmithEffectKind.Confusion, StarSmithEffectCategory.Control, false, 3, StarSmithEffectPvp.Control),
        new(StarSmithEffectKind.MirrorImage, StarSmithEffectCategory.Summoning, true, 4, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.WolfSpirit, StarSmithEffectCategory.Summoning, false, 15, StarSmithEffectPvp.PveOnly),
        new(StarSmithEffectKind.EmberImp, StarSmithEffectCategory.Summoning, false, 12, StarSmithEffectPvp.PveOnly),
        new(StarSmithEffectKind.StoneGuardian, StarSmithEffectCategory.Summoning, true, 8, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Wisp, StarSmithEffectCategory.Summoning, false, 1, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Raven, StarSmithEffectCategory.Summoning, false, 6, StarSmithEffectPvp.PveOnly),
        new(StarSmithEffectKind.Swarm, StarSmithEffectCategory.Summoning, true, 3, StarSmithEffectPvp.PveOnly),
        new(StarSmithEffectKind.Wraith, StarSmithEffectCategory.Summoning, true, 6, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.PhantomSteed, StarSmithEffectCategory.Summoning, false, 10, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Skystep, StarSmithEffectCategory.Movement, false, 20, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Waterstride, StarSmithEffectCategory.Movement, false, 30, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Homeward, StarSmithEffectCategory.Movement, false, 20, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Trailblazer, StarSmithEffectCategory.Movement, true, 2, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Trail, StarSmithEffectCategory.Cosmetic, true, 1, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Footfall, StarSmithEffectCategory.Cosmetic, true, 1, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Crown, StarSmithEffectCategory.Cosmetic, true, 1, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Halo, StarSmithEffectCategory.Cosmetic, true, 1, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.WingsOfLight, StarSmithEffectCategory.Cosmetic, true, 1, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Aurora, StarSmithEffectCategory.Cosmetic, true, 1, StarSmithEffectPvp.Self),
    }.ToDictionary(d => d.Kind);

    /// <summary>The worn value attributes of the event kinds (PR 7b-2): per kind (its byte), against monsters (0) and players (1).</summary>
    private static readonly AttributeDefinition?[,] WornValues = CreateWornValues();

    /// <summary>Gets every kind's facts, by catalogue number.</summary>
    public static IReadOnlyCollection<StarSmithEffectDefinition> All => ByKind.Values;

    /// <summary>
    /// Whether a kind is one the server knows.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>True when known.</returns>
    public static bool IsKnown(StarSmithEffectKind kind) => ByKind.ContainsKey(kind);

    /// <summary>
    /// A known kind's facts.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>Its facts.</returns>
    public static StarSmithEffectDefinition Definition(StarSmithEffectKind kind) => ByKind[kind];

    /// <summary>
    /// A value scaled by a seal's tier: Faint 20% to Chroma 120%.
    /// </summary>
    /// <param name="value">The value at Virulent.</param>
    /// <param name="tier">The tier.</param>
    /// <returns>The scaled value.</returns>
    public static double Scaled(double value, StarSmithSignTier tier) => value * Percents[Math.Clamp((int)tier, 0, Percents.Length - 1)] / 100.0;

    /// <summary>
    /// The share a value keeps by a kind's PvP rule.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="pvp">Whether against players.</param>
    /// <returns>1 or 0.5.</returns>
    public static double Share(StarSmithEffectKind kind, bool pvp) => Definition(kind).Pvp switch
    {
        StarSmithEffectPvp.Split => pvp ? 0.5 : 1,
        StarSmithEffectPvp.Half => 0.5,
        StarSmithEffectPvp.PveOnly => pvp ? 0 : 1,
        _ => 1,
    };

    /// <summary>
    /// Whether a kind is read by an event hook (PR 7b-2) from its worn value rather than fed into an existing attribute.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>True for an event kind.</returns>
    public static bool IsEventKind(StarSmithEffectKind kind) => WornValues[(int)kind, 0] is not null;

    /// <summary>
    /// The worn value attribute of an event kind (Readme.md "PR 7b-2 contract"): a percent kind's value as a factor, a
    /// flat kind's as its number, capped in total. A kind without a PvP value has one attribute for both.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="pvp">Whether against players.</param>
    /// <returns>The attribute.</returns>
    public static AttributeDefinition Worn(StarSmithEffectKind kind, bool pvp)
        => WornValues[(int)kind, pvp && Definition(kind).Pvp == StarSmithEffectPvp.Split ? 1 : 0]
           ?? throw new ArgumentException($"{kind} has no worn value.", nameof(kind));

    /// <summary>
    /// The experience of an ended attempt raised by Smith's Eye.
    /// </summary>
    /// <param name="earned">The experience earned.</param>
    /// <param name="increase">The smith's Star Smithing experience increase, as a factor.</param>
    /// <returns>The raised experience, rounded down.</returns>
    public static int Experience(int earned, float increase)
        => earned + (int)Math.Floor((earned * (double)Math.Max(0, increase)) + 1e-6);

    /// <summary>
    /// The pools of a kind: against monsters, and for a split kind against players too.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The PvP flags of its pools.</returns>
    internal static bool[] Contexts(StarSmithEffectKind kind) => Definition(kind).Pvp == StarSmithEffectPvp.Split ? [false, true] : [false];

    /// <summary>
    /// The attributes a kind's pool feeds, how its value maps, and how it aggregates.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="pvp">Whether the pool against players.</param>
    /// <returns>The targets.</returns>
    internal static (AttributeDefinition Target, Func<double, float> Map, AggregateType Type)[] TargetsOf(StarSmithEffectKind kind, bool pvp)
    {
        static (AttributeDefinition, Func<double, float>, AggregateType) Times(AttributeDefinition target) => (target, v => (float)(1 + (v / 100)), AggregateType.Multiplicate);
        static (AttributeDefinition, Func<double, float>, AggregateType) Share(AttributeDefinition target) => (target, v => (float)(v / 100), AggregateType.AddRaw);
        static (AttributeDefinition, Func<double, float>, AggregateType) Flat(AttributeDefinition target) => (target, v => (float)v, AggregateType.AddRaw);
        return kind switch
        {
            StarSmithEffectKind.Strength => [Times(Stats.TotalStrength)],
            StarSmithEffectKind.Agility => [Times(Stats.TotalAgility)],
            StarSmithEffectKind.Vitality => [Times(Stats.TotalVitality)],
            StarSmithEffectKind.Energy => [Times(Stats.TotalEnergy)],
            StarSmithEffectKind.Command => [Times(Stats.TotalLeadership)],
            StarSmithEffectKind.TheWhole => [Times(Stats.TotalStrength), Times(Stats.TotalAgility), Times(Stats.TotalVitality), Times(Stats.TotalEnergy), Times(Stats.TotalLeadership)],
            StarSmithEffectKind.Lifeblood => [Times(Stats.MaximumHealth)],
            StarSmithEffectKind.Wellspring => [Times(Stats.MaximumMana)],
            StarSmithEffectKind.Fortitude => [Times(Stats.MaximumShield)],
            StarSmithEffectKind.Stamina => [Times(Stats.MaximumAbility)],
            StarSmithEffectKind.Bulwark => [Times(pvp ? Stats.DefensePvp : Stats.DefensePvm)],
            StarSmithEffectKind.Swiftness => [Flat(Stats.AttackSpeed), Flat(Stats.MagicSpeed)],
            StarSmithEffectKind.KeenEdge => [Share(Stats.CriticalDamageChance)],
            StarSmithEffectKind.Brilliance => [Share(Stats.ExcellentDamageChance)],
            StarSmithEffectKind.Twinstrike => [Share(Stats.DoubleDamageChance)],
            StarSmithEffectKind.Piercing => [Share(Stats.DefenseIgnoreChance)],
            StarSmithEffectKind.Wrath => [Share(pvp ? Stats.StarSmithDamageIncreasePvp : Stats.FinalDamageIncreasePvm)],
            StarSmithEffectKind.Aegis => [Share(pvp ? Stats.StarSmithDamageReceiveDecrementPvp : Stats.FinalDamageReceiveDecrementPvm)],
            StarSmithEffectKind.Mirror => [Share(Stats.DamageReflection)],
            StarSmithEffectKind.Frugality => [Share(Stats.ManaUsageReduction), Share(Stats.AbilityUsageReduction)],
            StarSmithEffectKind.Fleetfoot => [Times(Stats.MovementSpeedFactor)],
            StarSmithEffectKind.Prosperity => [Times(Stats.MoneyAmountRate)],
            StarSmithEffectKind.Treasure => [Share(Stats.ItemDropRateBonus)],
            StarSmithEffectKind.Wisdom => [Times(Stats.ExperienceRate), Times(Stats.MasterExperienceRate)],
            StarSmithEffectKind.SmithsEye => [Share(Stats.StarSmithExperienceIncrease)],
            StarSmithEffectKind.Renewal => [Times(Stats.HealthRecoveryMultiplier), Times(Stats.HealthRecoveryAbsolute)],
            StarSmithEffectKind.Shieldwell => [Times(Stats.ShieldRecoveryMultiplier), Times(Stats.ShieldRecoveryAbsolute)],
            StarSmithEffectKind.Waterstride => [Times(Stats.MovementSpeedUnderwater)],
            _ when IsEventKind(kind) => [Definition(kind).Flat ? Flat(Worn(kind, pvp)) : Share(Worn(kind, pvp))],
            _ => [],
        };
    }

    private static AttributeDefinition?[,] CreateWornValues()
    {
        StarSmithEffectKind[] kinds =
        [
            StarSmithEffectKind.EmberBite, StarSmithEffectKind.VenomBite, StarSmithEffectKind.Frostbite, StarSmithEffectKind.Thunderclap,
            StarSmithEffectKind.Bleed, StarSmithEffectKind.Sundering, StarSmithEffectKind.Vampire, StarSmithEffectKind.ManaThief,
            StarSmithEffectKind.Executioner, StarSmithEffectKind.Giantslayer, StarSmithEffectKind.Thorns, StarSmithEffectKind.Ward,
            StarSmithEffectKind.Evasion, StarSmithEffectKind.LastStand, StarSmithEffectKind.Unshaken, StarSmithEffectKind.Phoenix,
            StarSmithEffectKind.Stoneskin, StarSmithEffectKind.Cleanse, StarSmithEffectKind.Quickening, StarSmithEffectKind.Echo,
            StarSmithEffectKind.Overcharge, StarSmithEffectKind.Splinter, StarSmithEffectKind.Momentum, StarSmithEffectKind.Blink,
            StarSmithEffectKind.Nova, StarSmithEffectKind.Meteor, StarSmithEffectKind.LightningCall, StarSmithEffectKind.Haste,
            StarSmithEffectKind.SecondWind, StarSmithEffectKind.TimeSlip, StarSmithEffectKind.Veil, StarSmithEffectKind.Retribution,
            StarSmithEffectKind.Overflow, StarSmithEffectKind.Rally, StarSmithEffectKind.Ruud, StarSmithEffectKind.LuckyStrike,
            StarSmithEffectKind.Reach, StarSmithEffectKind.Expanse, StarSmithEffectKind.Volley, StarSmithEffectKind.Lingering,
            StarSmithEffectKind.Pull, StarSmithEffectKind.Focus, StarSmithEffectKind.Dominion, StarSmithEffectKind.Dread,
            StarSmithEffectKind.Snare, StarSmithEffectKind.Lull, StarSmithEffectKind.Taunt, StarSmithEffectKind.Confusion,
            StarSmithEffectKind.MirrorImage, StarSmithEffectKind.WolfSpirit, StarSmithEffectKind.EmberImp, StarSmithEffectKind.StoneGuardian,
            StarSmithEffectKind.Wisp, StarSmithEffectKind.Raven, StarSmithEffectKind.Swarm, StarSmithEffectKind.Wraith,
            StarSmithEffectKind.PhantomSteed, StarSmithEffectKind.Skystep, StarSmithEffectKind.Homeward, StarSmithEffectKind.Trailblazer,
            StarSmithEffectKind.Kinship,
        ];
        var worn = new AttributeDefinition?[byte.MaxValue + 1, 2];
        foreach (var kind in kinds)
        {
            for (var pvp = 0; pvp < 2; pvp++)
            {
                var index = ((int)kind * 2) + pvp;
                worn[(int)kind, pvp] = new AttributeDefinition(new Guid($"5E1A2C3D-7B6F-4E21-9C4A-2D8F1B3E9{index:X3}"), $"Star Smith {kind} ({(pvp == 0 ? "PvE" : "PvP")})", "The worn value of a constellation effect on a hit or an event, after the total cap.");
            }
        }

        return worn;
    }
}
