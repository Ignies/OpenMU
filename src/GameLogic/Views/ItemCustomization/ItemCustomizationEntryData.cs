// <copyright file="ItemCustomizationEntryData.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.Views.ItemCustomization;

using MUnique.OpenMU.GameLogic.ItemCustomization;

/// <summary>
/// One customised item of an answer.
/// </summary>
/// <param name="Storage">The storage, as asked.</param>
/// <param name="ObjectId">The object id, as asked.</param>
/// <param name="Slot">The slot of the item.</param>
/// <param name="Customization">The customisation.</param>
public record ItemCustomizationEntryData(ItemCustomizationStorage Storage, ushort ObjectId, byte Slot, DataModel.Entities.ItemCustomization Customization)
{
    /// <summary>Gets the effects of the item's constellation layers, in their order (Star Smithing PR 7b-1); empty while Star Smithing is off.</summary>
    public IReadOnlyList<MUnique.OpenMU.GameLogic.StarSmithing.StarSmithLayerEffect> Effects { get; init; } = [];

    /// <summary>Gets the Freedom flags (Star Smithing PR 7c): 1 freed, 2 in effect on this world.</summary>
    public byte Freedom { get; init; }
}
