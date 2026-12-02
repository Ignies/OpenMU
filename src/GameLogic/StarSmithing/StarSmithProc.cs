// <copyright file="StarSmithProc.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

using MUnique.OpenMU.Pathfinding;

/// <summary>
/// An event effect that fired, as EE AB shows it (Readme.md "PR 7b-2 contract", "Proc wire").
/// </summary>
/// <param name="Kind">The kind.</param>
/// <param name="Source">The wearer.</param>
/// <param name="Target">The other object, or null.</param>
/// <param name="Value">The value, by kind.</param>
/// <param name="Count">Stacks, foes or 0, by kind.</param>
/// <param name="At">The point, by kind.</param>
/// <param name="DurationMs">The duration in ms, 0 none.</param>
public sealed record StarSmithProc(StarSmithEffectKind Kind, IAttackable Source, IIdentifiable? Target, int Value, byte Count, Point At, int DurationMs)
{
    /// <summary>
    /// Gets a value indicating whether only the wearer gets it (the frequent number procs).
    /// </summary>
    public bool WearerOnly => this.Kind is StarSmithEffectKind.Vampire or StarSmithEffectKind.ManaThief or StarSmithEffectKind.Momentum
                              || (this.Kind == StarSmithEffectKind.Wisp && this.Count == 2);
}
