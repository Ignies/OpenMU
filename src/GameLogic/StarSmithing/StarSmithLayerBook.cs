// <copyright file="StarSmithLayerBook.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

using System.Collections.Concurrent;

/// <summary>
/// The constellation layers of the items in play, by the item's persistent id, so the power-up factory (synchronous)
/// can give their effects. Filled with the boost book.
/// </summary>
public static class StarSmithLayerBook
{
    private static readonly ConcurrentDictionary<Guid, IReadOnlyList<StarSmithLayer>> Layers = new();

    /// <summary>
    /// Sets an item's layers; none forgets it.
    /// </summary>
    /// <param name="itemId">The item's persistent id.</param>
    /// <param name="layers">The layers.</param>
    public static void Set(Guid itemId, IReadOnlyList<StarSmithLayer> layers)
    {
        if (layers.Count == 0)
        {
            Forget(itemId);
            return;
        }

        Layers[itemId] = layers;
    }

    /// <summary>
    /// Gets an item's layers.
    /// </summary>
    /// <param name="itemId">The item's persistent id.</param>
    /// <returns>The layers, empty when it has none.</returns>
    public static IReadOnlyList<StarSmithLayer> Get(Guid itemId) => Layers.TryGetValue(itemId, out var layers) ? layers : [];

    /// <summary>
    /// Forgets an item's layers.
    /// </summary>
    /// <param name="itemId">The item's persistent id.</param>
    public static void Forget(Guid itemId) => Layers.TryRemove(itemId, out _);
}
