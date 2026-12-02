// <copyright file="StarSmithEffectKind.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

/// <summary>
/// The effects a constellation gives (Readme.md "PR 7b-1 contract" while worn, "PR 7b-2 contract" on a hit or an
/// event); the byte is the catalogue number (Hidden-Babylon docs/star_constellations.md) and the wire value.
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

    /// <summary>Hits burn for x% of the hit over 3 s.</summary>
    EmberBite = 45,

    /// <summary>Hits poison for x% over 5 s, stacking 3.</summary>
    VenomBite = 46,

    /// <summary>Hits slow by x% for 2 s.</summary>
    Frostbite = 47,

    /// <summary>x% chance a hit chains to 2 more foes for half damage.</summary>
    Thunderclap = 48,

    /// <summary>x% chance to open a wound.</summary>
    Bleed = 49,

    /// <summary>Hits lower the target's defence by x% for 4 s.</summary>
    Sundering = 50,

    /// <summary>Heals x% of damage dealt.</summary>
    Vampire = 51,

    /// <summary>Restores x% of damage dealt as mana.</summary>
    ManaThief = 52,

    /// <summary>Damage +x% against targets under 30% HP.</summary>
    Executioner = 53,

    /// <summary>Damage +x% against bosses and elites.</summary>
    Giantslayer = 54,

    /// <summary>Damage absorbed +x%.</summary>
    Aegis = 55,

    /// <summary>Reflects x% of damage.</summary>
    Mirror = 56,

    /// <summary>Attackers take x% of your defence as damage.</summary>
    Thorns = 57,

    /// <summary>x% chance to block a hit.</summary>
    Ward = 58,

    /// <summary>x% chance to dodge.</summary>
    Evasion = 59,

    /// <summary>HP regeneration +x%.</summary>
    Renewal = 60,

    /// <summary>SD regeneration +x%.</summary>
    Shieldwell = 61,

    /// <summary>Under 20% HP: damage taken -x% for 6 s, once a minute.</summary>
    LastStand = 62,

    /// <summary>Stun, freeze and slow last x% shorter.</summary>
    Unshaken = 63,

    /// <summary>Once per 10 minutes, a killing blow leaves you at x% HP.</summary>
    Phoenix = 64,

    /// <summary>After standing still 2 s, damage taken -x%.</summary>
    Stoneskin = 65,

    /// <summary>x% chance a debuff on you ends at once.</summary>
    Cleanse = 66,

    /// <summary>Skill cooldowns -x%.</summary>
    Quickening = 67,

    /// <summary>Skill mana and AG cost -x%.</summary>
    Frugality = 68,

    /// <summary>x% chance a skill casts twice.</summary>
    Echo = 72,

    /// <summary>The first skill after 5 s idle deals +x%.</summary>
    Overcharge = 74,

    /// <summary>Single-target skills splash x% to foes beside the target.</summary>
    Splinter = 76,

    /// <summary>Each hit within 2 s: +x% damage, 5 stacks.</summary>
    Momentum = 77,

    /// <summary>On taking a critical hit: teleport up to x tiles away.</summary>
    Blink = 79,

    /// <summary>On being hit under 40% HP: a frost nova freezes foes x s.</summary>
    Nova = 81,

    /// <summary>On a critical hit: x% chance of a meteor for 150% damage.</summary>
    Meteor = 82,

    /// <summary>On a kill: a bolt strikes x nearby foes.</summary>
    LightningCall = 83,

    /// <summary>On a kill: movement and attack speed +x% for 4 s.</summary>
    Haste = 84,

    /// <summary>On a kill: heal x% of max HP.</summary>
    SecondWind = 85,

    /// <summary>On a skill cast: x% chance its cooldown resets.</summary>
    TimeSlip = 86,

    /// <summary>On taking damage under 25% HP: invisible to monsters x s.</summary>
    Veil = 87,

    /// <summary>On being stunned: the stunner takes x% of your max HP as damage.</summary>
    Retribution = 88,

    /// <summary>On a full-mana cast: the next skill deals +x%.</summary>
    Overflow = 89,

    /// <summary>On a party member's death near you: party damage +x% for 10 s.</summary>
    Rally = 90,

    /// <summary>Movement speed +x%.</summary>
    Fleetfoot = 105,

    /// <summary>Zen found +x%.</summary>
    Prosperity = 110,

    /// <summary>Item drop rate +x%.</summary>
    Treasure = 111,

    /// <summary>Experience +x%.</summary>
    Wisdom = 112,

    /// <summary>Ruud found +x%.</summary>
    Ruud = 113,

    /// <summary>x% chance a kill drops a second jewel roll.</summary>
    LuckyStrike = 114,

    /// <summary>Star Smithing experience +x%.</summary>
    SmithsEye = 115,
}
