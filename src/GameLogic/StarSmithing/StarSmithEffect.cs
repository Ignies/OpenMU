// <copyright file="StarSmithEffect.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

/// <summary>
/// A recipe's effect (Readme.md "PR 7b-1 contract"): its kind and its value at Virulent, in the kind's unit.
/// </summary>
public sealed record StarSmithEffect
{
    /// <summary>Gets or sets the kind.</summary>
    public StarSmithEffectKind Kind { get; set; }

    /// <summary>Gets or sets the value at Virulent.</summary>
    public double Value { get; set; }
}

/// <summary>
/// A kind's fixed facts: category, unit, catalogue value, code ceiling and PvP rule.
/// </summary>
/// <param name="Kind">The kind.</param>
/// <param name="Category">Its category.</param>
/// <param name="Flat">Whether its unit is flat (else percent).</param>
/// <param name="Value">The catalogue's value at Virulent.</param>
/// <param name="Pvp">How it counts against players.</param>
public sealed record StarSmithEffectDefinition(StarSmithEffectKind Kind, StarSmithEffectCategory Category, bool Flat, double Value, StarSmithEffectPvp Pvp)
{
    /// <summary>Gets the code ceiling of a value: three times the catalogue's.</summary>
    public double Ceiling => 3 * this.Value;
}

/// <summary>
/// A layer's effect as EE 36 shows it; the default is a layer without an effect.
/// </summary>
/// <param name="Kind">The kind.</param>
/// <param name="Active">Whether it is in effect (its category's switch is on).</param>
/// <param name="Pve">The value against monsters, x100.</param>
/// <param name="Pvp">The value against players, x100.</param>
public readonly record struct StarSmithLayerEffect(StarSmithEffectKind Kind, bool Active, int Pve, int Pvp);

/// <summary>
/// A recipe's effect at Virulent as the Guidebook's shape line shows it.
/// </summary>
/// <param name="Kind">The kind.</param>
/// <param name="Category">Its category.</param>
/// <param name="Active">Whether its category's switch is on.</param>
/// <param name="Flat">Whether its unit is flat.</param>
/// <param name="Pve">The value against monsters, x100.</param>
/// <param name="Pvp">The value against players, x100.</param>
public sealed record StarSmithEffectInfo(StarSmithEffectKind Kind, StarSmithEffectCategory Category, bool Active, bool Flat, int Pve, int Pvp);
