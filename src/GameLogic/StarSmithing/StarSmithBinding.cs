// <copyright file="StarSmithBinding.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

using MUnique.OpenMU.Persistence;

/// <summary>
/// The rules of the item itself (Readme.md "PR 7c contract", binding): Lightness, Endurance and Steadfast act on the
/// item that carries them. Their value is the sum of the item's layers of the kind, tier-scaled, at most the per-item
/// cap, and a reduction is at most <see cref="MaximumShare"/>.
/// </summary>
public static class StarSmithBinding
{
    /// <summary>The most a requirement or a wear rate is lowered, whatever an operator sets.</summary>
    public const double MaximumShare = 0.9;

    /// <summary>
    /// An item's value of a kind on a world: a percent as a factor, a flat value as its number; 0 while Star Smithing
    /// or the kind's category is off.
    /// </summary>
    /// <param name="gameContext">The world.</param>
    /// <param name="item">The item.</param>
    /// <param name="kind">The kind.</param>
    /// <returns>The value.</returns>
    public static double Share(IGameContext gameContext, Item item, StarSmithEffectKind kind)
        => item is IIdentifiable { Id: var id } && StarSmithingFeaturePlugIn.Get(gameContext)?.Effects is { } table
            ? Share(table, StarSmithLayerBook.Get(id), kind)
            : 0;

    /// <summary>
    /// An item's value of a kind from its layers.
    /// </summary>
    /// <param name="table">The world's effects.</param>
    /// <param name="layers">The item's layers.</param>
    /// <param name="kind">The kind.</param>
    /// <returns>The value: a percent as a factor, a flat value as its number.</returns>
    public static double Share(StarSmithEffectTable table, IReadOnlyList<StarSmithLayer> layers, StarSmithEffectKind kind)
    {
        if (layers.Count == 0 || !table.IsOn(kind))
        {
            return 0;
        }

        var sum = 0.0;
        foreach (var layer in layers)
        {
            if (table.EffectOf(layer.Number) is { } effect && effect.Kind == kind)
            {
                sum += table.ValueOf(effect, layer.Tier, false);
            }
        }

        var capped = Math.Clamp(sum, 0, table.PerItem(kind, false));
        return StarSmithEffects.Definition(kind).Flat ? capped : capped / 100;
    }

    /// <summary>
    /// A strength or agility requirement lowered by Lightness, rounded up.
    /// </summary>
    /// <param name="requirement">The requirement of the item's definition.</param>
    /// <param name="share">The item's Lightness, a factor.</param>
    /// <returns>The lowered requirement.</returns>
    public static int Lightened(int requirement, double share)
        => requirement <= 0 ? requirement : (int)Math.Ceiling((requirement * (1 - Math.Clamp(share, 0, MaximumShare))) - 1e-9);

    /// <summary>
    /// A durability loss slowed by Endurance.
    /// </summary>
    /// <param name="decrement">The loss before Endurance.</param>
    /// <param name="share">The item's Endurance, a factor.</param>
    /// <returns>The slowed loss.</returns>
    public static double Worn(double decrement, double share) => decrement * (1 - Math.Clamp(share, 0, MaximumShare));

    /// <summary>
    /// Whether Steadfast keeps an item on death: any tier, while binding is on. Every rule that drops a player's items
    /// on death asks it (OpenMU drops none today).
    /// </summary>
    /// <param name="gameContext">The world.</param>
    /// <param name="item">The item.</param>
    /// <returns>True when the item stays.</returns>
    public static bool KeepsOnDeath(IGameContext gameContext, Item item) => Share(gameContext, item, StarSmithEffectKind.Steadfast) > 0;
}
