// <copyright file="StarSmithFreedom.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

using System.Collections.Concurrent;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.GameLogic.ItemCustomization;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Freedom (Readme.md "PR 7c contract"): sealed at Lustre or better on a class-locked item, every class may equip it
/// where Freedom is in effect (Star Smithing on, the <c>freedom</c> switch on). The flag lives on the item's
/// customisation record; the book here keeps it for the items in play, so the equip checks (synchronous) can read it.
/// A changed record is forgotten, so the next equip reads it again.
/// </summary>
public static class StarSmithFreedom
{
    /// <summary>The least tier that frees an item; a weaker seal gives the look only.</summary>
    public const StarSmithSignTier MinimumTier = StarSmithSignTier.Lustre;

    private static readonly ConcurrentDictionary<Guid, bool> Book = new();

    static StarSmithFreedom()
    {
        ItemCustomizationCache.Forgotten += itemId => Book.TryRemove(itemId, out _);
    }

    /// <summary>
    /// Whether an item's layers free it: a Freedom layer at Lustre or better, while Freedom exists on the world.
    /// </summary>
    /// <param name="table">The world's effects.</param>
    /// <param name="layers">The item's layers.</param>
    /// <returns>True when they free it.</returns>
    public static bool Frees(StarSmithEffectTable table, IReadOnlyList<StarSmithLayer> layers)
        => table.IsOn(StarSmithEffectKind.Freedom)
           && layers.Any(l => l.Tier >= MinimumTier && table.EffectOf(l.Number)?.Kind == StarSmithEffectKind.Freedom);

    /// <summary>
    /// Whether an item is freed after a seal: it was (nothing a smith does clears it), or the seal frees a class-locked item.
    /// </summary>
    /// <param name="wasFreed">Whether it was freed before.</param>
    /// <param name="table">The world's effects.</param>
    /// <param name="layers">The item's layers after the seal.</param>
    /// <param name="classLocked">Whether some class may not wear it by its definition.</param>
    /// <returns>True when freed.</returns>
    public static bool FreedAfterSeal(bool wasFreed, StarSmithEffectTable table, IReadOnlyList<StarSmithLayer> layers, bool classLocked)
        => wasFreed || (classLocked && Frees(table, layers));

    /// <summary>
    /// Whether an item definition is class-locked: some class of the configuration is not in its list.
    /// </summary>
    /// <param name="definition">The definition.</param>
    /// <param name="classes">The classes of the configuration.</param>
    /// <returns>True when locked.</returns>
    public static bool IsClassLocked(ItemDefinition definition, IEnumerable<CharacterClass> classes)
        => classes.Any(c => !definition.QualifiedCharacters.Contains(c));

    /// <summary>
    /// The recipes that exist on a world: without Freedom while its switch is off.
    /// </summary>
    /// <param name="recipes">The configured recipes.</param>
    /// <param name="switches">The world's switches.</param>
    /// <returns>The recipes.</returns>
    public static IReadOnlyList<StarSmithRecipe> Existing(IReadOnlyList<StarSmithRecipe> recipes, StarSmithEffectSwitches switches)
        => switches.Freedom ? recipes : recipes.Where(r => r.Effect?.Kind != StarSmithEffectKind.Freedom).ToList();

    /// <summary>
    /// Books whether an item is freed, as its record says.
    /// </summary>
    /// <param name="itemId">The item's persistent id.</param>
    /// <param name="freed">Whether freed.</param>
    public static void Set(Guid itemId, bool freed) => Book[itemId] = freed;

    /// <summary>
    /// Whether an item is booked as freed.
    /// </summary>
    /// <param name="itemId">The item's persistent id.</param>
    /// <returns>True when freed.</returns>
    public static bool IsFreed(Guid itemId) => Book.TryGetValue(itemId, out var freed) && freed;

    /// <summary>
    /// Whether an item's record was read into the book.
    /// </summary>
    /// <param name="itemId">The item's persistent id.</param>
    /// <returns>True when known.</returns>
    public static bool IsKnown(Guid itemId) => Book.ContainsKey(itemId);

    /// <summary>
    /// Whether Freedom is in effect on a world: Star Smithing on and the <c>freedom</c> switch on.
    /// </summary>
    /// <param name="gameContext">The world.</param>
    /// <returns>True when in effect.</returns>
    public static bool InEffect(IGameContext gameContext)
        => StarSmithingFeaturePlugIn.Get(gameContext)?.Effects.IsOn(StarSmithEffectKind.Freedom) ?? false;

    /// <summary>
    /// The equip rule's class check: the item's class list, or every class when the item is freed and Freedom is in
    /// effect on the player's world.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="item">The item.</param>
    /// <returns>True when the player's class may wear it.</returns>
    public static bool MayWear(Player player, Item item)
        => item.Definition!.QualifiedCharacters.Contains(player.SelectedCharacter!.CharacterClass!)
           || (item is IIdentifiable { Id: var id } && IsFreed(id) && InEffect(player.GameContext));

    /// <summary>
    /// The Freedom flags of the wire (EE 36 byte 640): 1 freed, 2 in effect on this world.
    /// </summary>
    /// <param name="freed">Whether the record says freed.</param>
    /// <param name="inEffect">Whether Freedom is in effect on the world.</param>
    /// <returns>The flags.</returns>
    public static byte Flags(bool freed, bool inEffect) => (byte)((freed ? 1 : 0) | (freed && inEffect ? 2 : 0));

    /// <summary>
    /// The Freedom flags of a record on a world.
    /// </summary>
    /// <param name="gameContext">The world.</param>
    /// <param name="record">The record.</param>
    /// <returns>The flags.</returns>
    public static byte FlagsOf(IGameContext gameContext, DataModel.Entities.ItemCustomization record)
        => record.Freed ? Flags(true, InEffect(gameContext)) : (byte)0;
}
