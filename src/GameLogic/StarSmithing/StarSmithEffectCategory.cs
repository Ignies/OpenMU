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

    /// <summary>Summoning (PR 7b-3).</summary>
    Summoning,

    /// <summary>Cosmetics: looks only (PR 7b-3).</summary>
    Cosmetic,

    /// <summary>Freedom: the class unlock (PR 7c), off by default; off, the constellation does not exist.</summary>
    Freedom,

    /// <summary>Binding: the rules of the item itself (PR 7c).</summary>
    Binding,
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

    /// <summary>Never acts on a player (PR 7b-3): 0 against players.</summary>
    PveOnly,

    /// <summary>Control (PR 7b-3): the same chance against a player where the world allows it, a third of the duration.</summary>
    Control,
}
