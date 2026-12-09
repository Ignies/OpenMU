// <copyright file="StarSmithingFeaturePlugIn.Combat.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

using MUnique.OpenMU.GameLogic.PlugIns;

/// <summary>
/// The effects on a hit or an event (Readme.md "PR 7b-2 contract"): the world's engine, kills and moves.
/// </summary>
public partial class StarSmithingFeaturePlugIn : IAttackableGotKilledPlugIn, IAttackableMovedPlugIn
{
    private StarSmithCombat? _combat;

    /// <summary>
    /// Gets or sets the world's engine of the event effects.
    /// </summary>
    public StarSmithCombat Combat
    {
        get => this._combat ??= new StarSmithCombat { ControlPvp = () => this.Configuration?.EffectSwitches?.ControlPvp ?? false };
        set => this._combat = value;
    }

    /// <inheritdoc />
    public ValueTask AttackableGotKilledAsync(IAttackable killed, IAttacker? killer) => this.Combat.OnKilledAsync(killed, killer);

    /// <inheritdoc />
    public void AttackableMoved(IAttackable attackable)
    {
        this.Combat.Moved(attackable);
        if (attackable is Player player)
        {
            StarSmithKinship.Moved(player);
        }
    }
}
