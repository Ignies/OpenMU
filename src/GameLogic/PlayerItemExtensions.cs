// <copyright file="PlayerItemExtensions.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic;

using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.Classes;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Progression;
using MUnique.OpenMU.GameLogic.StarSmithing;
using MUnique.OpenMU.GameLogic.Views.Inventory;
using MUnique.OpenMU.Persistence;

/// <summary>
/// Extensions for the items of a <see cref="Player"/>.
/// </summary>
public static class PlayerItemExtensions
{
    /// <summary>
    /// Determines whether the player complies with the requirements of the specified item.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="item">The item.</param>
    /// <returns><c>True</c>, if the player complies with the requirements of the specified item; Otherwise, <c>false</c>.</returns>
    public static bool CompliesRequirements(this Player player, Item item)
    {
        item.ThrowNotInitializedProperty(item.Definition is null, nameof(item.Definition));

        var progressionLevel = player.GetItemRequirementLevel();

        // Lightness (Star Smithing PR 7c) lowers the item's own strength and agility requirements.
        var lightness = StarSmithBinding.Share(player.GameContext, item, StarSmithEffectKind.Lightness);
        foreach (var requirement in item.GetRequirements(player.GameContext.Configuration))
        {
            if (requirement.Attr == Stats.Level && requirement.Value > ProgressionMapping.Season21LevelCap)
            {
                // A Season 21 total level (Wings of Virtue: 1200), read through the world's mode like an evolution.
                var attributes = player.Attributes!;
                if (!EvolutionRules.IsMet(requirement.Value, (int)attributes[Stats.Level], (int)attributes[Stats.MasterLevel], (int)attributes[Stats.Resets], ProgressionFeaturePlugIn.GetConfiguration(player.GameContext)))
                {
                    return false;
                }

                continue;
            }

            var value = requirement.Attr == Stats.Level && progressionLevel is { } level ? level : player.Attributes![requirement.Attr];
            var required = requirement.Attr == Stats.TotalStrength || requirement.Attr == Stats.TotalAgility
                ? StarSmithBinding.Lightened(requirement.Value, lightness)
                : requirement.Value;
            if (value < required)
            {
                return false;
            }
        }

        // A freed item (Star Smithing PR 7c, Freedom) may be worn by every class where Freedom is in effect.
        return StarSmithFreedom.MayWear(player, item);
    }

    /// <summary>
    /// Destroys an item of the <see cref="Player.Inventory"/>.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="item">The item.</param>
    public static async ValueTask DestroyInventoryItemAsync(this Player player, Item item)
    {
        await player.Inventory!.RemoveItemAsync(item).ConfigureAwait(false);
        await player.PersistenceContext.DeleteAsync(item).ConfigureAwait(false);
        await player.InvokeViewPlugInAsync<IItemRemovedPlugIn>(p => p.RemoveItemAsync(item.ItemSlot)).ConfigureAwait(false);
        player.GameContext.PlugInManager.GetPlugInPoint<IItemDestroyedPlugIn>()?.ItemDestroyed(item);
    }

    /// <summary>
    /// Logs the items of the vault of the account which have no item definition.
    /// </summary>
    /// <param name="player">The player.</param>
    internal static void LogInvalidVaultItems(this Player player)
    {
        var invalidItems = player.Account?.Vault?.Items.Where(i => i.Definition is null);
        if (invalidItems is null)
        {
            return;
        }

        foreach (var item in invalidItems)
        {
            player.Logger.LogWarning("Account {name} has item without definition in vault, Slot: {slot}, ID: {id}", player.Account?.LoginName, item.ItemSlot, item.GetId());
        }
    }

    /// <summary>
    /// Logs the items of the inventory of the selected character which have no item definition.
    /// </summary>
    /// <param name="player">The player.</param>
    internal static void LogInvalidInventoryItems(this Player player)
    {
        var invalidItems = player.SelectedCharacter?.Inventory?.Items.Where(i => i.Definition is null);
        if (invalidItems is null)
        {
            return;
        }

        foreach (var item in invalidItems)
        {
            player.Logger.LogWarning("Character {name} has item without definition in inventory, Slot: {slot}, ID: {id}", player.SelectedCharacter?.Name, item.ItemSlot, item.GetId());
        }
    }
}
