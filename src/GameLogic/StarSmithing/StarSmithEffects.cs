// <copyright file="StarSmithEffects.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;

/// <summary>
/// The effect kinds of PR 7b-1 (Readme.md "PR 7b-1 contract"): their facts, the tier scaling and the attributes they
/// feed.
/// </summary>
public static class StarSmithEffects
{
    /// <summary>The per-item cap over the value: the Chroma share.</summary>
    public const double ChromaFactor = 1.2;

    private static readonly int[] Percents = [20, 40, 60, 80, 100, 120];

    private static readonly Dictionary<StarSmithEffectKind, StarSmithEffectDefinition> ByKind = new StarSmithEffectDefinition[]
    {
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
        new(StarSmithEffectKind.Aegis, StarSmithEffectCategory.Defence, false, 5, StarSmithEffectPvp.Split),
        new(StarSmithEffectKind.Mirror, StarSmithEffectCategory.Defence, false, 6, StarSmithEffectPvp.Half),
        new(StarSmithEffectKind.Frugality, StarSmithEffectCategory.Skills, false, 12, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Fleetfoot, StarSmithEffectCategory.Movement, false, 6, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Prosperity, StarSmithEffectCategory.Fortune, false, 10, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Treasure, StarSmithEffectCategory.Fortune, false, 5, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.Wisdom, StarSmithEffectCategory.Fortune, false, 5, StarSmithEffectPvp.Self),
        new(StarSmithEffectKind.SmithsEye, StarSmithEffectCategory.Fortune, false, 15, StarSmithEffectPvp.Self),
    }.ToDictionary(d => d.Kind);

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
        _ => 1,
    };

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
            _ => [],
        };
    }
}
