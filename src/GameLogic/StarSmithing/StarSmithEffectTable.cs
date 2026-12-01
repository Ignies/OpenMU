// <copyright file="StarSmithEffectTable.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

/// <summary>
/// A world's effects (Readme.md "PR 7b-1 contract"): each recipe's effect by number, the caps per kind (from the highest
/// value of the kind, clamped to the ceiling) and the category switches, read live.
/// </summary>
public sealed class StarSmithEffectTable
{
    private readonly Dictionary<short, StarSmithEffect> _byRecipe;

    private readonly Dictionary<StarSmithEffectKind, double> _highest;

    private readonly StarSmithEffectSwitches _switches;

    private StarSmithEffectTable(Dictionary<short, StarSmithEffect> byRecipe, StarSmithEffectSwitches switches)
    {
        this._byRecipe = byRecipe;
        this._switches = switches;
        this._highest = byRecipe.Values.GroupBy(e => e.Kind).ToDictionary(g => g.Key, g => g.Max(e => Clamp(e)));
    }

    /// <summary>
    /// The table of a configuration.
    /// </summary>
    /// <param name="config">The configuration.</param>
    /// <returns>The table.</returns>
    public static StarSmithEffectTable From(StarSmithingConfiguration config)
    {
        var byRecipe = new Dictionary<short, StarSmithEffect>();
        foreach (var recipe in config.Recipes)
        {
            if (recipe.Effect is { } effect && StarSmithEffects.IsKnown(effect.Kind) && effect.Value > 0)
            {
                byRecipe.TryAdd(recipe.Number, effect);
            }
        }

        return new StarSmithEffectTable(byRecipe, config.EffectSwitches ?? new StarSmithEffectSwitches());
    }

    /// <summary>
    /// A recipe's effect.
    /// </summary>
    /// <param name="number">The recipe number.</param>
    /// <returns>The effect, or null.</returns>
    public StarSmithEffect? EffectOf(short number) => this._byRecipe.GetValueOrDefault(number);

    /// <summary>
    /// Whether a kind's category is on.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>True when on.</returns>
    public bool IsOn(StarSmithEffectKind kind) => this._switches.IsOn(StarSmithEffects.Definition(kind).Category);

    /// <summary>
    /// A layer's value of an effect: scaled by its tier, after the PvP rule.
    /// </summary>
    /// <param name="effect">The effect.</param>
    /// <param name="tier">The layer's tier.</param>
    /// <param name="pvp">Whether against players.</param>
    /// <returns>The value.</returns>
    public double ValueOf(StarSmithEffect effect, StarSmithSignTier tier, bool pvp)
        => StarSmithEffects.Scaled(Clamp(effect), tier) * StarSmithEffects.Share(effect.Kind, pvp);

    /// <summary>
    /// The cap of a kind per item: the Chroma value of its highest recipe, after the PvP rule.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="pvp">Whether against players.</param>
    /// <returns>The cap.</returns>
    public double PerItem(StarSmithEffectKind kind, bool pvp)
        => StarSmithEffects.ChromaFactor * this._highest.GetValueOrDefault(kind) * StarSmithEffects.Share(kind, pvp);

    /// <summary>
    /// The cap of a kind across the worn set: twice the per-item cap, 0 while its category is off.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <param name="pvp">Whether against players.</param>
    /// <returns>The cap.</returns>
    public double Total(StarSmithEffectKind kind, bool pvp) => this.IsOn(kind) ? 2 * this.PerItem(kind, pvp) : 0;

    /// <summary>
    /// The effects of an item's layers for EE 36, in their order; a layer without an effect is the default.
    /// </summary>
    /// <param name="layers">The layers.</param>
    /// <returns>One per layer.</returns>
    public IReadOnlyList<StarSmithLayerEffect> Of(IReadOnlyList<StarSmithLayer> layers)
        => layers.Select(l => this.EffectOf(l.Number) is not { } e
            ? default
            : new StarSmithLayerEffect(
                e.Kind,
                this.IsOn(e.Kind),
                Hundredths(Math.Min(this.ValueOf(e, l.Tier, false), this.PerItem(e.Kind, false))),
                Hundredths(Math.Min(this.ValueOf(e, l.Tier, true), this.PerItem(e.Kind, true)))))
            .ToList();

    /// <summary>
    /// A recipe's effect at Virulent for the Guidebook.
    /// </summary>
    /// <param name="number">The recipe number.</param>
    /// <returns>The effect, or null.</returns>
    public StarSmithEffectInfo? Info(short number)
    {
        if (this.EffectOf(number) is not { } e)
        {
            return null;
        }

        var definition = StarSmithEffects.Definition(e.Kind);
        return new StarSmithEffectInfo(
            e.Kind,
            definition.Category,
            this.IsOn(e.Kind),
            definition.Flat,
            Hundredths(this.ValueOf(e, StarSmithSignTier.Virulent, false)),
            Hundredths(this.ValueOf(e, StarSmithSignTier.Virulent, true)));
    }

    private static double Clamp(StarSmithEffect effect) => Math.Clamp(effect.Value, 0, StarSmithEffects.Definition(effect.Kind).Ceiling);

    private static int Hundredths(double value) => (int)Math.Round(value * 100, MidpointRounding.AwayFromZero);
}
