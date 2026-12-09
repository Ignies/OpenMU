// <copyright file="FreedItem.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence;

using MUnique.OpenMU.DataModel.Entities;

/// <summary>
/// A freed item (Star Smithing PR 7c, Freedom) and where it is, for the admin list.
/// </summary>
/// <param name="Customization">The customisation record.</param>
/// <param name="DefinitionId">The id of the item's definition; null when the item is gone.</param>
/// <param name="Level">The item's level; null when the item is gone.</param>
/// <param name="Character">The character whose inventory holds it, or null.</param>
/// <param name="Account">The account whose vault holds it, or null.</param>
public sealed record FreedItem(ItemCustomization Customization, Guid? DefinitionId, byte? Level, string? Character, string? Account);
