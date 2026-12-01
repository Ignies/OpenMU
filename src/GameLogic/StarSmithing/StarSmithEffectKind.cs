// <copyright file="StarSmithEffectKind.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

/// <summary>
/// The effects a constellation gives while worn (Readme.md "PR 7b-1 contract"); the byte is the catalogue number
/// (Hidden-Babylon docs/star_constellations.md) and the wire value.
/// </summary>
public enum StarSmithEffectKind : byte
{
    /// <summary>No effect.</summary>
    None = 0,

    /// <summary>Strength +x%.</summary>
    Strength = 28,

    /// <summary>Agility +x%.</summary>
    Agility = 29,

    /// <summary>Vitality +x%.</summary>
    Vitality = 30,

    /// <summary>Energy +x%.</summary>
    Energy = 31,

    /// <summary>Command +x%.</summary>
    Command = 32,

    /// <summary>Every stat +x%.</summary>
    TheWhole = 33,

    /// <summary>Maximum HP +x%.</summary>
    Lifeblood = 34,

    /// <summary>Maximum mana +x%.</summary>
    Wellspring = 35,

    /// <summary>Maximum SD +x%.</summary>
    Fortitude = 36,

    /// <summary>Maximum AG +x%.</summary>
    Stamina = 37,

    /// <summary>Defence +x%.</summary>
    Bulwark = 38,

    /// <summary>Attack and cast speed +x.</summary>
    Swiftness = 39,

    /// <summary>Critical damage rate +x%.</summary>
    KeenEdge = 40,

    /// <summary>Excellent damage rate +x%.</summary>
    Brilliance = 41,

    /// <summary>Double damage chance +x%.</summary>
    Twinstrike = 42,

    /// <summary>Ignore defence chance +x%.</summary>
    Piercing = 43,

    /// <summary>Damage +x%.</summary>
    Wrath = 44,

    /// <summary>Damage absorbed +x%.</summary>
    Aegis = 55,

    /// <summary>Reflects x% of damage.</summary>
    Mirror = 56,

    /// <summary>Skill mana and AG cost -x%.</summary>
    Frugality = 68,

    /// <summary>Movement speed +x%.</summary>
    Fleetfoot = 105,

    /// <summary>Zen found +x%.</summary>
    Prosperity = 110,

    /// <summary>Item drop rate +x%.</summary>
    Treasure = 111,

    /// <summary>Experience +x%.</summary>
    Wisdom = 112,

    /// <summary>Star Smithing experience +x%.</summary>
    SmithsEye = 115,
}
