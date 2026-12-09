// <copyright file="StarSmithEffectSwitches.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

/// <summary>
/// The world switches of the effect categories (Readme.md "PR 7b-1 contract", "World switches"). A category off keeps
/// the looks and drops the effects.
/// </summary>
public class StarSmithEffectSwitches
{
    /// <summary>Gets or sets a value indicating whether empowered stats work.</summary>
    public bool Stats { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether offence effects work.</summary>
    public bool Offence { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether defence effects work.</summary>
    public bool Defence { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether skill-altering effects work.</summary>
    public bool Skills { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether movement effects work.</summary>
    public bool Movement { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether fortune effects work.</summary>
    public bool Fortune { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether triggers work (PR 7b-2).</summary>
    public bool Triggers { get; set; }

    /// <summary>Gets or sets a value indicating whether control effects work (PR 7b-2).</summary>
    public bool Control { get; set; }

    /// <summary>Gets or sets a value indicating whether summoning works (PR 7b-2).</summary>
    public bool Summoning { get; set; }

    /// <summary>Gets or sets a value indicating whether the cosmetics show (PR 7b-3).</summary>
    public bool Cosmetic { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether control acts on players on this world (PR 7b-3).</summary>
    public bool ControlPvp { get; set; }

    /// <summary>Gets or sets a value indicating whether Freedom exists on this world (PR 7c); off, freed items keep their lock.</summary>
    public bool Freedom { get; set; }

    /// <summary>Gets or sets a value indicating whether the binding rules work (PR 7c).</summary>
    public bool Binding { get; set; } = true;

    /// <summary>
    /// Whether a category is on.
    /// </summary>
    /// <param name="category">The category.</param>
    /// <returns>True when on.</returns>
    public bool IsOn(StarSmithEffectCategory category) => category switch
    {
        StarSmithEffectCategory.Stats => this.Stats,
        StarSmithEffectCategory.Offence => this.Offence,
        StarSmithEffectCategory.Defence => this.Defence,
        StarSmithEffectCategory.Skills => this.Skills,
        StarSmithEffectCategory.Movement => this.Movement,
        StarSmithEffectCategory.Fortune => this.Fortune,
        StarSmithEffectCategory.Triggers => this.Triggers,
        StarSmithEffectCategory.Control => this.Control,
        StarSmithEffectCategory.Summoning => this.Summoning,
        StarSmithEffectCategory.Cosmetic => this.Cosmetic,
        StarSmithEffectCategory.Freedom => this.Freedom,
        StarSmithEffectCategory.Binding => this.Binding,
        _ => false,
    };

    /// <summary>
    /// Sets a category.
    /// </summary>
    /// <param name="category">The category.</param>
    /// <param name="on">Whether on.</param>
    public void Set(StarSmithEffectCategory category, bool on)
    {
        switch (category)
        {
            case StarSmithEffectCategory.Stats: this.Stats = on; break;
            case StarSmithEffectCategory.Offence: this.Offence = on; break;
            case StarSmithEffectCategory.Defence: this.Defence = on; break;
            case StarSmithEffectCategory.Skills: this.Skills = on; break;
            case StarSmithEffectCategory.Movement: this.Movement = on; break;
            case StarSmithEffectCategory.Fortune: this.Fortune = on; break;
            case StarSmithEffectCategory.Triggers: this.Triggers = on; break;
            case StarSmithEffectCategory.Control: this.Control = on; break;
            case StarSmithEffectCategory.Summoning: this.Summoning = on; break;
            case StarSmithEffectCategory.Cosmetic: this.Cosmetic = on; break;
            case StarSmithEffectCategory.Freedom: this.Freedom = on; break;
            case StarSmithEffectCategory.Binding: this.Binding = on; break;
            default: break;
        }
    }
}
