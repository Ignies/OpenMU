// <copyright file="StarSmithEffectCategory.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

/// <summary>
/// The catalogue's categories of effects, each a world switch (Readme.md "PR 7b-1 contract", "World switches"); the byte
/// is the wire value.
/// </summary>
public enum StarSmithEffectCategory : byte
{
    /// <summary>Empowered stats.</summary>
    Stats,

    /// <summary>Offence.</summary>
    Offence,

    /// <summary>Defence.</summary>
    Defence,

    /// <summary>Skill-altering.</summary>
    Skills,

    /// <summary>Movement.</summary>
    Movement,

    /// <summary>Fortune.</summary>
    Fortune,

    /// <summary>Triggers (PR 7b-2).</summary>
    Triggers,

    /// <summary>Control (PR 7b-2).</summary>
    Control,

    /// <summary>Summoning (PR 7b-2).</summary>
    Summoning,
}

/// <summary>
/// How an effect counts against players (Readme.md "PR 7b-1 contract").
/// </summary>
public enum StarSmithEffectPvp : byte
{
    /// <summary>The wearer's own stats, resources and rewards: in full everywhere.</summary>
    Self,

    /// <summary>Its own PvP attribute: half against players.</summary>
    Split,

    /// <summary>An attribute that cannot tell a player from a monster: half everywhere.</summary>
    Half,
}
