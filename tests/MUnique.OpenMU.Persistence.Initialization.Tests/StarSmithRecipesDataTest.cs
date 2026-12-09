// <copyright file="StarSmithRecipesDataTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Persistence.Initialization.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic.StarSmithing;
using MUnique.OpenMU.Persistence.Initialization.Updates;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The Constellation Forge's recipes as data (GameLogic/StarSmithing/Readme.md "Recipes"): the five weapon shapes of the
/// design (The Serpent, Twin Fangs, Ember Ring, Storm Spine, Wyrm Coil), in a new database's Star Smithing configuration
/// and added by an update to an existing one whose list is empty.
/// </summary>
[TestFixture]
internal class StarSmithRecipesDataTest
{
    private const string UpdateTypeName = "MUnique.OpenMU.Persistence.Initialization.Updates.AddStarSmithRecipesUpdatePlugIn, MUnique.OpenMU.Persistence.Initialization";

    private static readonly string[] Names = ["The Serpent", "Twin Fangs", "Ember Ring", "Storm Spine", "Wyrm Coil", "Aegis Weave", "Bulwark Knot", "Featherfall", "Tempest Pinions", "Heart of Embers", "Circle of Tides", "Fire", "Poison", "Frost", "Storm", "Shadow", "Light", "Blood", "Earth", "Water", "Wind", "Arcane", "Nature", "Gold", "Silver", "Obsidian", "Jade", "Crimson Steel", "Starlight", "Prism", "Chroma", "Pearl", "Bronze", "Freedom", "Lightness", "Endurance", "Steadfast", "Kinship", "Strength", "Agility", "Vitality", "Energy", "Command", "The Whole", "Lifeblood", "Wellspring", "Fortitude", "Stamina", "Bulwark", "Swiftness", "Keen Edge", "Brilliance", "Twinstrike", "Piercing", "Wrath", "Ember Bite", "Venom Bite", "Frostbite", "Thunderclap", "Bleed", "Sundering", "Vampire", "Mana Thief", "Executioner", "Giantslayer", "Aegis", "Mirror", "Thorns", "Ward", "Evasion", "Renewal", "Shieldwell", "Last Stand", "Unshaken", "Phoenix", "Stoneskin", "Cleanse", "Quickening", "Frugality", "Reach", "Expanse", "Volley", "Echo", "Lingering", "Overcharge", "Pull", "Splinter", "Momentum", "Focus", "Blink", "Mirror Image", "Nova", "Meteor", "Lightning Call", "Haste", "Second Wind", "Time Slip", "Veil", "Retribution", "Overflow", "Rally", "Dominion", "Dread", "Snare", "Lull", "Taunt", "Confusion", "Wolf Spirit", "Ember Imp", "Stone Guardian", "Wisp", "Raven", "Swarm", "Wraith", "Phantom Steed", "Fleetfoot", "Skystep", "Waterstride", "Homeward", "Trailblazer", "Prosperity", "Treasure", "Wisdom", "Ruud", "Lucky Strike", "Smith's Eye", "Trail", "Footfall", "Crown", "Halo", "Wings of Light", "Aurora"];

    private static readonly int[] EffectNumbers = [223, 224, 225, 226, 227, 228, 229, 230, 231, 232, 233, 234, 235, 236, 237, 238, 239, 240, 241, 242, 243, 244, 245, 246, 247, 248, 249, 250, 251, 252, 253, 254, 255, 256, 257, 258, 259, 260, 261, 262, 263, 264, 265, 266, 267, 268, 269, 270, 271, 272, 273, 274, 275, 276, 277, 278, 279, 280, 281, 282, 283, 284, 285, 286, 287, 288, 289, 290, 291, 292, 293, 294, 295, 296, 297, 298, 299, 300, 301, 302, 303, 304, 305, 306, 307, 308, 309, 310, 311, 312, 313, 314, 315, 316, 317, 318, 319, 320, 321];

    /// <summary>The effect constellations of PR 7b-1 and 7b-2, the rest are 7b-3's.</summary>
    private static readonly int[] EventEffectNumbers = [228, 229, 230, 231, 232, 233, 234, 235, 236, 237, 238, 239, 240, 241, 242, 243, 244, 245, 246, 247, 248, 249, 250, 251, 252, 253, 254, 255, 256, 257, 258, 259, 260, 261, 262, 263, 264, 265, 266, 267, 268, 272, 274, 276, 277, 279, 281, 282, 283, 284, 285, 286, 287, 288, 289, 290, 305, 310, 311, 312, 313, 314, 315];

    /// <summary>The effect constellations of PR 7b-1, the rest are 7b-2's.</summary>
    private static readonly int[] WornEffectNumbers = [228, 229, 230, 231, 232, 233, 234, 235, 236, 237, 238, 239, 240, 241, 242, 243, 244, 255, 256, 268, 305, 310, 311, 312, 315];

    /// <summary>
    /// The default recipes: the design's five weapon shapes, then armour, wings, a pendant and a ring, every one made
    /// from the skill orbs and scrolls, with a name, experience, a hint and an outcome table, and every orb and scroll
    /// of the item data an ingredient.
    /// </summary>
    [Test]
    public async Task TheDefaultRecipesAreTheDesignsAsync()
    {
        var recipes = StarSmithingConfiguration.DefaultRecipes();
        Assert.Multiple(() =>
        {
            Assert.That(recipes.Select(r => r.Name), Is.EqualTo(Names));
            Assert.That(recipes.Select(r => r.Number), Is.EqualTo(Enumerable.Range(1, 11).Concat(Enumerable.Range(101, 22)).Concat(EffectNumbers).Select(n => (short)n)));
            Assert.That(recipes.Take(11).Select(r => r.Geometry!.Nodes), Is.EqualTo(new[] { 6, 3, 3, 4, 4, 4, 3, 4, 5, 3, 3 }));
            Assert.That(recipes.Skip(11).Take(22).Select(r => (int)r.Look), Is.EqualTo(Enumerable.Range(1, 22)), "the looks in catalogue order");
            Assert.That(recipes.Skip(11).All(r => r.Targets == StarSmithingConfiguration.AnyItem && r.Outcomes.Count == 0 && r.HintKind == StarSmithHintKind.None && r.Experience == 10 * r.Geometry!.Placements), Is.True);
            Assert.That(recipes.Take(11).Select(r => r.Targets), Is.EqualTo(new[]
            {
                StarSmithTargetKind.Weapon, StarSmithTargetKind.Weapon, StarSmithTargetKind.Weapon, StarSmithTargetKind.Weapon, StarSmithTargetKind.Weapon,
                StarSmithTargetKind.Armor, StarSmithTargetKind.Armor, StarSmithTargetKind.Wings, StarSmithTargetKind.Wings, StarSmithTargetKind.Pendant, StarSmithTargetKind.Ring,
            }));
            Assert.That(recipes.All(r => r.Experience > 0 && r.BaseChance > 0) && recipes.Take(11).All(r => r.Outcomes.Count > 0), Is.True);
            Assert.That(recipes.Select(r => r.HintKind).Distinct(), Is.EquivalentTo(new[] { StarSmithHintKind.None, StarSmithHintKind.Riddle, StarSmithHintKind.Ingredient }), "every hint kind");
            Assert.That(recipes.Count(r => r.Risky), Is.EqualTo(1), "one risky recipe; the Guardian protects it");
            Assert.That(recipes.All(r => StarSmithConfigValidator.Validate(new StarSmithingConfiguration { Recipes = [r] }, (_, _) => true).Count == 0), Is.True, "each one valid");
        });

        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var ingredients = recipes[0].Ingredients.Select(i => (i.Group, i.Number)).ToHashSet();
        Assert.That(ingredients, Has.Count.GreaterThanOrEqualTo(20), "the Season 6 skill orbs and scrolls");
        Assert.That(ingredients.Where(i => !gameConfiguration.Items.Any(d => d.Group == i.Group && d.Number == i.Number && d.Skill is not null)), Is.Empty, "each one a skill item of the data");
        Assert.That(recipes.SelectMany(r => r.Ingredients).All(i => i is { Minimum: 0, Maximum: 10 }), Is.True, "any mix of them, up to ten each");
        Assert.That(recipes.All(r => r.Ingredients.Select(i => (i.Group, i.Number)).ToHashSet().SetEquals(ingredients)), Is.True, "one family, so a sky holds every shape");
    }

    /// <summary>
    /// A new database's Star Smithing configuration holds the recipes.
    /// </summary>
    [Test]
    public async Task NewDatabaseHasTheRecipesAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        Assert.That(Configuration(gameConfiguration).Recipes.Select(r => r.Name), Is.EqualTo(Names));
    }

    /// <summary>
    /// The update fills an empty recipe list, once; a list the operator made stays.
    /// </summary>
    [Test]
    public async Task UpdateFillsAnEmptyListOnceAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var smithing = PlugIn(gameConfiguration);
        var emptied = Configuration(gameConfiguration);
        emptied.Recipes = [];
        smithing.SetConfiguration(emptied, null);

        var update = CreateUpdate();
        Assert.That(update.IsMandatory, Is.True);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        Assert.That(Configuration(gameConfiguration).Recipes.Select(r => r.Name), Is.EqualTo(Names));
        Assert.That(Configuration(gameConfiguration).Dyes, Has.Count.EqualTo(15), "the rest of the configuration stays");

        var own = Configuration(gameConfiguration);
        own.Recipes = [new StarSmithRecipe { Number = 77, Name = "Own" }];
        smithing.SetConfiguration(own, null);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);
        Assert.That(Configuration(gameConfiguration).Recipes.Select(r => r.Number), Is.EqualTo(new short[] { 77 }));
    }

    /// <summary>
    /// The PR 6 update adds the default recipes a database lacks by number and gives a stored default recipe without
    /// outcomes its default table; the operator's own recipes and numbers stay as they are.
    /// </summary>
    [Test]
    public async Task ItemRecipesUpdateAddsOnlyWhatIsMissingAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var smithing = PlugIn(gameConfiguration);
        var old = Configuration(gameConfiguration);
        old.Recipes = StarSmithingConfiguration.DefaultRecipes().Take(5).ToList();
        old.Recipes.ForEach(r => r.Outcomes.Clear());
        old.Recipes[1].Name = "Mine";
        old.Recipes.Add(new StarSmithRecipe { Number = 6, Name = "Own six", Outcomes = [new StarSmithOutcome { Weight = 1 }] });
        old.Recipes.Add(new StarSmithRecipe { Number = 77, Name = "Own" });
        smithing.SetConfiguration(old, null);

        var type = Type.GetType("MUnique.OpenMU.Persistence.Initialization.Updates.AddStarSmithItemRecipesUpdatePlugIn, MUnique.OpenMU.Persistence.Initialization");
        Assert.That(type, Is.Not.Null, "The update AddStarSmithItemRecipesUpdatePlugIn is missing.");
        var update = (UpdatePlugInBase)Activator.CreateInstance(type!)!;
        Assert.That(update.IsMandatory, Is.True);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        var recipes = Configuration(gameConfiguration).Recipes;
        var defaults = StarSmithingConfiguration.DefaultRecipes();
        Assert.That(recipes.Select(r => r.Number), Is.EquivalentTo(Enumerable.Range(1, 11).Concat(Enumerable.Range(101, 22)).Concat(EffectNumbers).Append(77).Select(n => (short)n)));
        Assert.That(recipes.Single(r => r.Number == 2).Name, Is.EqualTo("Mine"), "the operator's name stays");
        Assert.That(recipes.Where(r => r.Number <= 5).All(r => r.Outcomes.Count == defaults.Single(d => d.Number == r.Number).Outcomes.Count), Is.True, "the default tables");
        Assert.That(recipes.Single(r => r.Number == 6).Name, Is.EqualTo("Own six"), "never overwritten");
        Assert.That(recipes.Single(r => r.Number == 77).Outcomes, Is.Empty, "not a default number: untouched");
        Assert.That(recipes.Single(r => r.Number == 9).HintKind, Is.EqualTo(StarSmithHintKind.Ingredient));
    }

    /// <summary>
    /// The PR 7a update adds the 22 looks constellations a database lacks and gives a stored default boost recipe
    /// without a shape (a PR 5/6 star shape no longer reads) its default geometry; an operator's own recipes and
    /// numbers stay, and the defaults it writes pass the validator together.
    /// </summary>
    [Test]
    public async Task ConstellationsUpdateAddsTheLooksAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var smithing = PlugIn(gameConfiguration);
        var old = Configuration(gameConfiguration);
        old.Recipes = StarSmithingConfiguration.DefaultRecipes().Take(11).ToList();
        old.Recipes.ForEach(r => r.Geometry = null);
        old.Recipes[1].Name = "Mine";
        old.Recipes.Add(new StarSmithRecipe { Number = 105, Name = "Own five", Look = StarSmithLook.Gold });
        old.Recipes.Add(new StarSmithRecipe { Number = 77, Name = "Own" });
        smithing.SetConfiguration(old, null);

        var type = Type.GetType("MUnique.OpenMU.Persistence.Initialization.Updates.AddStarSmithConstellationsUpdatePlugIn, MUnique.OpenMU.Persistence.Initialization");
        Assert.That(type, Is.Not.Null, "The update AddStarSmithConstellationsUpdatePlugIn is missing.");
        var update = (UpdatePlugInBase)Activator.CreateInstance(type!)!;
        Assert.That(update.IsMandatory, Is.True);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        var recipes = Configuration(gameConfiguration).Recipes;
        var defaults = StarSmithingConfiguration.DefaultRecipes();
        Assert.Multiple(() =>
        {
            Assert.That(recipes.Select(r => r.Number), Is.EqualTo(Enumerable.Range(1, 11).Append(77).Concat(Enumerable.Range(101, 22)).Concat(EffectNumbers).Select(n => (short)n)));
            Assert.That(recipes.Where(r => r.Number <= 11).All(r => r.Geometry!.Turns.SequenceEqual(defaults.Single(d => d.Number == r.Number).Geometry!.Turns)), Is.True, "the default shapes");
            Assert.That(recipes.Single(r => r.Number == 2).Name, Is.EqualTo("Mine"), "the operator's name stays");
            Assert.That(recipes.Single(r => r.Number == 105).Name, Is.EqualTo("Own five"), "never overwritten");
            Assert.That(recipes.Single(r => r.Number == 105).Geometry, Is.Null, "an operator's recipe gets no shape");
            Assert.That(recipes.Single(r => r.Number == 77).Geometry, Is.Null);
            Assert.That(recipes.Single(r => r.Number == 113).Look, Is.EqualTo(StarSmithLook.Gold));
        });
    }

    /// <summary>
    /// The PR 7b-1 update adds the effect constellations a world lacks; a number the operator took keeps the
    /// operator's recipe, and nothing else changes.
    /// </summary>
    [Test]
    public async Task EffectsUpdateAddsTheEffectConstellationsAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var smithing = PlugIn(gameConfiguration);
        var old = Configuration(gameConfiguration);
        old.Recipes = StarSmithingConfiguration.DefaultRecipes().Where(r => r.Effect is null).ToList();
        old.Recipes[1].Name = "Mine";
        old.Recipes.Add(new StarSmithRecipe { Number = 244, Name = "Own wrath", Look = StarSmithLook.Fire });
        smithing.SetConfiguration(old, null);

        var type = Type.GetType("MUnique.OpenMU.Persistence.Initialization.Updates.AddStarSmithEffectsUpdatePlugIn, MUnique.OpenMU.Persistence.Initialization");
        Assert.That(type, Is.Not.Null, "The update AddStarSmithEffectsUpdatePlugIn is missing.");
        var update = (UpdatePlugInBase)Activator.CreateInstance(type!)!;
        Assert.That(update.IsMandatory, Is.True);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        var stored = Configuration(gameConfiguration);
        Assert.Multiple(() =>
        {
            Assert.That(stored.Recipes.Select(r => r.Number), Is.EqualTo(Enumerable.Range(1, 11).Concat(Enumerable.Range(101, 22)).Concat(EffectNumbers).Select(n => (short)n)));
            Assert.That(stored.Recipes.Single(r => r.Number == 2).Name, Is.EqualTo("Mine"), "the operator's name stays");
            Assert.That(stored.Recipes.Single(r => r.Number == 244).Name, Is.EqualTo("Own wrath"), "never overwritten");
            Assert.That(stored.Recipes.Single(r => r.Number == 244).Effect, Is.Null);
            Assert.That(stored.Recipes.Single(r => r.Number == 228).Effect!.Kind, Is.EqualTo(StarSmithEffectKind.Strength));
            Assert.That(stored.EffectSwitches.Stats && !stored.EffectSwitches.Control, Is.True, "the default switches");
        });
    }

    /// <summary>
    /// The PR 7b-2 update adds the event constellations to a world that has 7b-1's; the operator's recipes stay.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task EventEffectsUpdateAddsTheEventConstellationsAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var smithing = PlugIn(gameConfiguration);
        var old = Configuration(gameConfiguration);
        old.Recipes = StarSmithingConfiguration.DefaultRecipes().Where(r => r.Effect is null || WornEffectNumbers.Contains(r.Number)).ToList();
        old.Recipes.Add(new StarSmithRecipe { Number = 279, Name = "Own blink", Look = StarSmithLook.Storm });
        smithing.SetConfiguration(old, null);

        var type = Type.GetType("MUnique.OpenMU.Persistence.Initialization.Updates.AddStarSmithEventEffectsUpdatePlugIn, MUnique.OpenMU.Persistence.Initialization");
        Assert.That(type, Is.Not.Null, "The update AddStarSmithEventEffectsUpdatePlugIn is missing.");
        var update = (UpdatePlugInBase)Activator.CreateInstance(type!)!;
        Assert.That(update.IsMandatory, Is.True);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        var stored = Configuration(gameConfiguration);
        Assert.Multiple(() =>
        {
            Assert.That(stored.Recipes.Select(r => r.Number), Is.EqualTo(Enumerable.Range(1, 11).Concat(Enumerable.Range(101, 22)).Concat(EffectNumbers).Select(n => (short)n)));
            Assert.That(stored.Recipes.Single(r => r.Number == 279).Name, Is.EqualTo("Own blink"), "never overwritten");
            Assert.That(stored.Recipes.Single(r => r.Number == 245).Effect!.Kind, Is.EqualTo(StarSmithEffectKind.EmberBite));
            Assert.That(stored.EffectSwitches.Triggers, Is.False, "triggers stay off");
        });
    }

    /// <summary>
    /// The PR 7b-3 update adds the constellations of the new systems to a world that has 7b-2's; the operator's recipes
    /// stay, control and summoning stay off, the cosmetics are on.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task SystemEffectsUpdateAddsTheSystemConstellationsAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var smithing = PlugIn(gameConfiguration);
        var old = Configuration(gameConfiguration);
        old.Recipes = StarSmithingConfiguration.DefaultRecipes().Where(r => r.Effect is null || EventEffectNumbers.Contains(r.Number)).ToList();
        old.Recipes.Add(new StarSmithRecipe { Number = 297, Name = "Own wolf", Look = StarSmithLook.Storm });
        smithing.SetConfiguration(old, null);

        var type = Type.GetType("MUnique.OpenMU.Persistence.Initialization.Updates.AddStarSmithSystemEffectsUpdatePlugIn, MUnique.OpenMU.Persistence.Initialization");
        Assert.That(type, Is.Not.Null, "The update AddStarSmithSystemEffectsUpdatePlugIn is missing.");
        var update = (UpdatePlugInBase)Activator.CreateInstance(type!)!;
        Assert.That(update.IsMandatory, Is.True);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        var stored = Configuration(gameConfiguration);
        Assert.Multiple(() =>
        {
            Assert.That(stored.Recipes.Select(r => r.Number), Is.EqualTo(Enumerable.Range(1, 11).Concat(Enumerable.Range(101, 22)).Concat(EffectNumbers).Select(n => (short)n)));
            Assert.That(stored.Recipes.Single(r => r.Number == 297).Name, Is.EqualTo("Own wolf"), "never overwritten");
            Assert.That(stored.Recipes.Single(r => r.Number == 321).Effect!.Kind, Is.EqualTo(StarSmithEffectKind.Aurora));
            Assert.That((stored.EffectSwitches.Control, stored.EffectSwitches.Summoning, stored.EffectSwitches.Cosmetic, stored.EffectSwitches.ControlPvp), Is.EqualTo((false, false, true, false)));
        });
    }

    /// <summary>
    /// The PR 7c update adds Freedom and the binding constellations to a world that has 7b-3's; the operator's recipes
    /// stay, Freedom stays off and binding is on.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task FreedomUpdateAddsTheBindingConstellationsAsync()
    {
        var (context, gameConfiguration) = await CreateSeason6ConfigurationAsync().ConfigureAwait(false);
        using var _ = context;
        var smithing = PlugIn(gameConfiguration);
        var old = Configuration(gameConfiguration);
        old.Recipes = StarSmithingConfiguration.DefaultRecipes().Where(r => r.Number is < 223 or > 227).ToList();
        old.Recipes.Add(new StarSmithRecipe { Number = 226, Name = "Own anchor", Look = StarSmithLook.Earth });
        smithing.SetConfiguration(old, null);

        var type = Type.GetType("MUnique.OpenMU.Persistence.Initialization.Updates.AddStarSmithFreedomUpdatePlugIn, MUnique.OpenMU.Persistence.Initialization");
        Assert.That(type, Is.Not.Null, "The update AddStarSmithFreedomUpdatePlugIn is missing.");
        var update = (UpdatePlugInBase)Activator.CreateInstance(type!)!;
        Assert.That(update.IsMandatory, Is.True);
        await update.ApplyUpdateAsync(context, gameConfiguration).ConfigureAwait(false);

        var stored = Configuration(gameConfiguration);
        Assert.Multiple(() =>
        {
            Assert.That(stored.Recipes.Select(r => r.Number), Is.EqualTo(Enumerable.Range(1, 11).Concat(Enumerable.Range(101, 22)).Concat(EffectNumbers).Select(n => (short)n)));
            Assert.That(stored.Recipes.Single(r => r.Number == 226).Name, Is.EqualTo("Own anchor"), "never overwritten");
            Assert.That(stored.Recipes.Single(r => r.Number == 223).Effect!.Kind, Is.EqualTo(StarSmithEffectKind.Freedom));
            Assert.That((stored.EffectSwitches.Freedom, stored.EffectSwitches.Binding), Is.EqualTo((false, true)));
        });
    }

    private static PlugInConfiguration PlugIn(GameConfiguration gameConfiguration)
        => gameConfiguration.PlugInConfigurations.Single(c => c.TypeId == typeof(StarSmithingFeaturePlugIn).GUID);

    private static StarSmithingConfiguration Configuration(GameConfiguration gameConfiguration)
        => PlugIn(gameConfiguration).GetConfiguration<StarSmithingConfiguration>(new IdIgnoringReferenceHandler())!;

    private static UpdatePlugInBase CreateUpdate()
    {
        var type = Type.GetType(UpdateTypeName);
        Assert.That(type, Is.Not.Null, "The update AddStarSmithRecipesUpdatePlugIn is missing.");
        return (UpdatePlugInBase)Activator.CreateInstance(type!)!;
    }

    private static async Task<(IContext Context, GameConfiguration GameConfiguration)> CreateSeason6ConfigurationAsync()
    {
        var contextProvider = new InMemoryPersistenceContextProvider();
        var dataInitialization = new VersionSeasonSix.DataInitialization(contextProvider, new NullLoggerFactory());
        await dataInitialization.CreateInitialDataAsync(1, true).ConfigureAwait(false);

        var context = contextProvider.CreateNewContext();
        var gameConfiguration = (await context.GetAsync<GameConfiguration>().ConfigureAwait(false)).First();
        return (context, gameConfiguration);
    }
}
