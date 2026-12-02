// <copyright file="AddStarSmithEffectsUpdatePlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Updates;

using System.Runtime.InteropServices;
using System.Text.Json;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.StarSmithing;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Star Smithing PR 7b-1 for an existing database (GameLogic/StarSmithing/Readme.md "PR 7b-1 contract"): adds every
/// default effect constellation (228 to 315) whose number the configuration lacks. A number the operator took keeps the
/// operator's recipe, and nothing else changes.
/// </summary>
[PlugIn]
[Display(Name = nameof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.AddStarSmithEffectsUpdatePlugIn_Name), Description = nameof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.AddStarSmithEffectsUpdatePlugIn_Description), ResourceType = typeof(MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources))]
[Guid("5E7A1C2B-3D4F-4A6B-8C9D-0E1F2A3B4C73")]
public class AddStarSmithEffectsUpdatePlugIn : UpdatePlugInBase
{
    /// <inheritdoc />
    public override string DataInitializationKey => VersionSeasonSix.DataInitialization.Id;

    /// <inheritdoc />
    public override string Name => MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.AddStarSmithEffectsUpdatePlugIn_Name;

    /// <inheritdoc />
    public override string Description => MUnique.OpenMU.Persistence.Initialization.Properties.PlugInResources.AddStarSmithEffectsUpdatePlugIn_Description;

    /// <inheritdoc />
    public override bool IsMandatory => true;

    /// <inheritdoc />
    public override DateTime CreatedAt => new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    /// <summary>
    /// Adds the missing default effect constellations; the rest stays.
    /// </summary>
    /// <param name="configuration">The configuration, changed in place.</param>
    public static void Apply(StarSmithingConfiguration configuration)
    {
        foreach (var recipe in StarSmithingConfiguration.DefaultRecipes().Where(r => r.Effect is not null))
        {
            if (configuration.Recipes.All(r => r.Number != recipe.Number))
            {
                configuration.Recipes.Add(recipe);
            }
        }

        configuration.Recipes = [.. configuration.Recipes.OrderBy(r => r.Number)];
    }

    /// <inheritdoc />
    protected override ValueTask ApplyAsync(IContext context, GameConfiguration gameConfiguration) => AddMissingAsync(gameConfiguration);

    /// <summary>
    /// Adds the missing default effect constellations to the stored configuration (PR 7b-1 and 7b-2 updates).
    /// </summary>
    /// <param name="gameConfiguration">The game configuration.</param>
    /// <returns>The task.</returns>
    internal static ValueTask AddMissingAsync(GameConfiguration gameConfiguration)
    {
        if (gameConfiguration.PlugInConfigurations.FirstOrDefault(c => c.TypeId == typeof(StarSmithingFeaturePlugIn).GUID) is not { } smithing)
        {
            return ValueTask.CompletedTask;
        }

        StarSmithingConfiguration? configuration;
        try
        {
            configuration = smithing.GetConfiguration<StarSmithingConfiguration>(new IdIgnoringReferenceHandler());
        }
        catch (JsonException)
        {
            // A configuration which can't be read is the operator's; it stays.
            return ValueTask.CompletedTask;
        }

        configuration ??= new StarSmithingConfiguration();
        Apply(configuration);
        smithing.SetConfiguration(configuration, null);
        return ValueTask.CompletedTask;
    }
}
