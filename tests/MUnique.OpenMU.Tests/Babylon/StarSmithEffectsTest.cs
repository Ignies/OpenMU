// <copyright file="StarSmithEffectsTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.Babylon;

using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.StarSmithing;

/// <summary>
/// The effects engine while worn (Readme.md "PR 7b-1 contract"): a sealed layer's recipe effect, scaled by its tier,
/// capped per item and in total, PvP by its kind's rule, behind its category's switch.
/// </summary>
[TestFixture]
public class StarSmithEffectsTest
{
    private readonly List<Guid> _booked = [];

    private AttributeSystem _attributes = null!;

    private StarSmithingConfiguration? _config;

    /// <summary>
    /// Sets up an attribute system with base stats and the default configuration.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._attributes = new AttributeSystem([], [], []);
        this._attributes.AddElement(new ConstantElement(100), Stats.TotalStrength);
        this._attributes.AddElement(new ConstantElement(1000), Stats.MaximumHealth);
        this._config = new StarSmithingConfiguration();
    }

    /// <summary>
    /// Forgets the layers the test booked.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        this._booked.ForEach(StarSmithLayerBook.Forget);
        this._booked.Clear();
    }

    /// <summary>
    /// The tiers scale the Virulent value: Faint 20% to Chroma 120%.
    /// </summary>
    [Test]
    public void TiersScaleTheValue()
    {
        var scaled = Enum.GetValues<StarSmithSignTier>().Select(t => StarSmithEffects.Scaled(6, t)).ToArray();
        Assert.That(scaled, Is.EqualTo(new[] { 1.2, 2.4, 3.6, 4.8, 6, 7.2 }).Within(0.0001));
    }

    /// <summary>
    /// A worn item's Strength layer at Virulent multiplies the total strength by 1.06, Lifeblood at Faint the maximum
    /// health by 1.016.
    /// </summary>
    [Test]
    public void AWornLayerApplies()
    {
        this.Wear(Layer(228, StarSmithSignTier.Virulent), Layer(234, StarSmithSignTier.Faint));
        Assert.That(this.Value(Stats.TotalStrength), Is.EqualTo(106f).Within(0.01f));
        Assert.That(this.Value(Stats.MaximumHealth), Is.EqualTo(1016f).Within(0.01f));
    }

    /// <summary>
    /// Two Chroma Strength layers on one item count only to the per-item cap, the Chroma value (7.2%).
    /// </summary>
    [Test]
    public void CapsPerItem()
    {
        this.Wear(Layer(228, StarSmithSignTier.Chroma), Layer(228, StarSmithSignTier.Chroma));
        Assert.That(this.Value(Stats.TotalStrength), Is.EqualTo(107.2f).Within(0.01f));
    }

    /// <summary>
    /// Across worn items the total stops at twice the per-item cap (14.4%), whichever came first, and is recounted when
    /// one comes off.
    /// </summary>
    [Test]
    public void CapsInTotal()
    {
        var first = this.Wear(Layer(228, StarSmithSignTier.Chroma));
        this.Wear(Layer(228, StarSmithSignTier.Chroma));
        this.Wear(Layer(228, StarSmithSignTier.Virulent));
        Assert.That(this.Value(Stats.TotalStrength), Is.EqualTo(114.4f).Within(0.01f));

        first.ForEach(p => p.Dispose());
        Assert.That(this.Value(Stats.TotalStrength), Is.EqualTo(113.2f).Within(0.01f));
    }

    /// <summary>
    /// PvP: Wrath (split) counts half against players; Keen Edge (half) counts half everywhere; Strength (self) has no
    /// PvP value.
    /// </summary>
    [Test]
    public void PvpCountsHalf()
    {
        this.Wear(Layer(244, StarSmithSignTier.Virulent), Layer(240, StarSmithSignTier.Virulent));
        Assert.That(this.Value(Stats.FinalDamageIncreasePvm), Is.EqualTo(0.06f).Within(0.0001f));
        Assert.That(this.Value(Stats.StarSmithDamageIncreasePvp), Is.EqualTo(0.03f).Within(0.0001f));
        Assert.That(this.Value(Stats.CriticalDamageChance), Is.EqualTo(0.025f).Within(0.0001f));
    }

    /// <summary>
    /// A category switched off drops its effects at once and keeps the others.
    /// </summary>
    [Test]
    public void ACategoryOffDropsItsEffects()
    {
        this.Wear(Layer(228, StarSmithSignTier.Virulent), Layer(244, StarSmithSignTier.Virulent));
        this._config!.EffectSwitches.Stats = false;
        Assert.That(this.Value(Stats.TotalStrength), Is.EqualTo(100f).Within(0.01f), "off at once");
        Assert.That(this.Value(Stats.FinalDamageIncreasePvm), Is.EqualTo(0.06f).Within(0.0001f), "offence stays on");
        Assert.That(this.Wear(Layer(228, StarSmithSignTier.Virulent)), Is.Empty, "an item worn while off adds nothing");
    }

    /// <summary>
    /// Nothing for a broken item, an item in the bag, a recipe without an effect, or while Star Smithing is off.
    /// </summary>
    [Test]
    public void OnlyWhileWornAndOn()
    {
        var broken = Item(InventoryConstants.ArmorSlot, durability: 0);
        this.Book(broken, Layer(228, StarSmithSignTier.Virulent));
        Assert.That(this.Factory().GetPowerUps(broken, this._attributes), Is.Empty, "durability 0");

        var bag = Item(20);
        this.Book(bag, Layer(228, StarSmithSignTier.Virulent));
        Assert.That(this.Factory().GetPowerUps(bag, this._attributes), Is.Empty, "in the bag");

        Assert.That(this.Wear(Layer(101, StarSmithSignTier.Chroma)), Is.Empty, "a looks layer has no effect");

        this._config = null;
        Assert.That(this.Wear(Layer(228, StarSmithSignTier.Virulent)), Is.Empty, "off");
        Assert.That(this.Value(Stats.TotalStrength), Is.EqualTo(100f).Within(0.01f));
    }

    /// <summary>
    /// A layer's effect as the wire shows it: kind, in effect, the values against monsters and players (x100), after
    /// the PvP rule and the per-item cap.
    /// </summary>
    [Test]
    public void TheLayersEffectsForTheWire()
    {
        this._config!.EffectSwitches.Defence = false;
        var effects = StarSmithEffectTable.From(this._config).Of([Layer(244, StarSmithSignTier.Chroma), Layer(101, StarSmithSignTier.Hue), Layer(255, StarSmithSignTier.Faint), Layer(240, StarSmithSignTier.Virulent)]);
        Assert.That(effects, Is.EqualTo(new[]
        {
            new StarSmithLayerEffect(StarSmithEffectKind.Wrath, true, 720, 360),
            default,
            new StarSmithLayerEffect(StarSmithEffectKind.Aegis, false, 100, 50),
            new StarSmithLayerEffect(StarSmithEffectKind.KeenEdge, true, 250, 250),
        }));
    }

    /// <summary>
    /// Smith's Eye raises the experience an ended attempt gives.
    /// </summary>
    [Test]
    public void SmithsEyeRaisesSmithingExperience()
    {
        this.Wear(Layer(315, StarSmithSignTier.Virulent));
        Assert.That(this.Value(Stats.StarSmithExperienceIncrease), Is.EqualTo(0.15f).Within(0.0001f));
        Assert.That(StarSmithEffects.Experience(100, 0.15f), Is.EqualTo(115));
        Assert.That(StarSmithEffects.Experience(33, 0.15f), Is.EqualTo(37));
    }

    /// <summary>
    /// The effect constellations of PR 7b-1, 7b-2, 7b-3 and 7c are default recipes 200 + their catalogue number, with the catalogue's
    /// shape, its Virulent value, no look, no outcome table and the default extension; with the boost and looks
    /// recipes they pass the validator, so no two shapes can match one drawing.
    /// </summary>
    [Test]
    public void TheDefaultsHoldTheEffectConstellations()
    {
        var effects = StarSmithingConfiguration.DefaultRecipes().Where(r => r.Effect is not null).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(effects.Select(r => (int)r.Number), Is.EqualTo(new[] { 223, 224, 225, 226, 227, 228, 229, 230, 231, 232, 233, 234, 235, 236, 237, 238, 239, 240, 241, 242, 243, 244, 245, 246, 247, 248, 249, 250, 251, 252, 253, 254, 255, 256, 257, 258, 259, 260, 261, 262, 263, 264, 265, 266, 267, 268, 269, 270, 271, 272, 273, 274, 275, 276, 277, 278, 279, 280, 281, 282, 283, 284, 285, 286, 287, 288, 289, 290, 291, 292, 293, 294, 295, 296, 297, 298, 299, 300, 301, 302, 303, 304, 305, 306, 307, 308, 309, 310, 311, 312, 313, 314, 315, 316, 317, 318, 319, 320, 321 }));
            Assert.That(effects.All(r => r.Number == 200 + (int)r.Effect!.Kind), Is.True);
            Assert.That(effects.All(r => r.Effect!.Value == StarSmithEffects.Definition(r.Effect.Kind).Value), Is.True);
            Assert.That(effects.All(r => r is { Look: StarSmithLook.None, Outcomes.Count: 0, HintKind: StarSmithHintKind.None, Targets: StarSmithingConfiguration.AnyItem }), Is.True);
            Assert.That(effects.All(r => r.Experience == 10 * r.Geometry!.Placements && r.Geometry.Extension is { Length: 0.5 }), Is.True);
            var strength = effects.Single(r => r.Number == 228).Geometry!;
            Assert.That((strength.Nodes, strength.Closed, strength.Turns, strength.Lengths), Is.EqualTo((5, false, new List<double> { -90, 30, -150 }, new List<double> { 1, 2, 1.5, 1 })));
            var smithsEye = effects.Single(r => r.Number == 315).Geometry!;
            Assert.That((smithsEye.Turns, smithsEye.Lengths), Is.EqualTo((new List<double> { -120, 90, 30, 90, -30 }, new List<double> { 1, 1, 0.5, 1, 1.5, 1 })));
            Assert.That(StarSmithConfigValidator.Validate(new StarSmithingConfiguration(), (_, _) => true), Is.Empty);
        });
    }

    /// <summary>
    /// An effect is checked: a known kind, more than 0 and at most the code ceiling; a recipe needs an outcome, a look
    /// or an effect. At load a recipe with a bad effect is dropped.
    /// </summary>
    [Test]
    public void EffectsAreChecked()
    {
        var config = new StarSmithingConfiguration();
        config.Recipes.Single(r => r.Number == 228).Effect = new StarSmithEffect { Kind = (StarSmithEffectKind)122, Value = 6 };
        config.Recipes.Single(r => r.Number == 312).Effect!.Value = 15.01;
        config.Recipes.Single(r => r.Number == 229).Effect!.Value = 0;
        config.Recipes.Single(r => r.Number == 230).Effect = null;
        int At(short number) => config.Recipes.FindIndex(r => r.Number == number);

        var errors = StarSmithConfigValidator.Validate(config, (_, _) => true);
        Assert.That(errors.Select(e => e.Field), Is.EquivalentTo(new[]
        {
            $"recipes[{At(228)}].effect.kind",
            $"recipes[{At(312)}].effect.value",
            $"recipes[{At(229)}].effect.value",
            $"recipes[{At(230)}].outcomes",
        }));

        StarSmithConfigValidator.Sanitize(config);
        Assert.That(config.Recipes.Select(r => (int)r.Number), Is.Not.Contains(228).And.Not.Contains(312).And.Not.Contains(229).And.Contains(230));
    }

    /// <summary>
    /// The bridge writes and reads a recipe's effect and the world switches, and names a field it cannot read.
    /// </summary>
    [Test]
    public void TheBridgeCarriesEffectsAndSwitches()
    {
        var config = new StarSmithingConfiguration();
        config.EffectSwitches.Fortune = false;
        var json = StarSmithConfigJson.Write(config);
        var strength = json["recipes"]!.AsArray().Single(r => (int)r!["number"]! == 228)!;
        Assert.That(strength["effect"]!.ToJsonString(), Is.EqualTo("""{"kind":"strength","value":6}"""));
        Assert.That(json["recipes"]!.AsArray().Single(r => (int)r!["number"]! == 101)!["effect"], Is.Null);
        Assert.That(json["effectSwitches"]!.ToJsonString(), Is.EqualTo("""{"stats":true,"offence":true,"defence":true,"skills":true,"movement":true,"fortune":false,"triggers":false,"control":false,"summoning":false,"cosmetic":true,"freedom":false,"binding":true,"controlPvp":false}"""));

        var read = StarSmithConfigJson.Read(json.ToJsonString());
        Assert.That(read.Errors, Is.Empty);
        Assert.That(read.Recipes!.Single(r => r.Number == 315).Effect, Is.EqualTo(new StarSmithEffect { Kind = StarSmithEffectKind.SmithsEye, Value = 15 }));
        Assert.That(read.Recipes!.Single(r => r.Number == 101).Effect, Is.Null);
        Assert.That((read.Switches!.Fortune, read.Switches.Stats, read.Switches.Control), Is.EqualTo((false, true, false)));

        var bad = StarSmithConfigJson.Read("""{"recipes":[{"number":228,"onFail":"ingredientsLost","look":"none","effect":{"kind":"flying","value":"x"}}],"effectSwitches":{"stats":1}}""");
        Assert.That(bad.Errors.Select(e => e.Field), Is.EquivalentTo(new[] { "recipes[0].effect.kind", "recipes[0].effect.value", "effectSwitches.stats" }));
        Assert.That(StarSmithConfigJson.Read("""{"recipes":[]}""").Switches, Is.Null, "left out: kept");
    }

    private static StarSmithLayer Layer(short number, StarSmithSignTier tier)
        => new(number, tier, 0, [new(0, 0), new(100, 0), new(0, 100)]);

    private static Item Item(byte slot, double durability = 10) => new MUnique.OpenMU.Persistence.BasicModel.Item
    {
        Id = Guid.NewGuid(),
        ItemSlot = slot,
        Durability = durability,
        Definition = new MUnique.OpenMU.Persistence.BasicModel.ItemDefinition { Group = 8, Number = 1, Durability = 10 },
    };

    private float Value(AttributeDefinition attribute) => this._attributes.GetValueOfAttribute(attribute);

    private IItemPowerUpFactory Factory()
    {
        var inner = new Mock<IItemPowerUpFactory>();
        inner.Setup(f => f.GetPowerUps(It.IsAny<Item>(), It.IsAny<AttributeSystem>())).Returns([]);
        return new StarSmithItemPowerUpFactory(inner.Object, () => this._config?.Balance, () => this._config is null ? null : StarSmithEffectTable.From(this._config));
    }

    private void Book(Item item, params StarSmithLayer[] layers)
    {
        var id = ((MUnique.OpenMU.Persistence.IIdentifiable)item).Id;
        this._booked.Add(id);
        StarSmithLayerBook.Set(id, layers);
    }

    private List<PowerUpWrapper> Wear(params StarSmithLayer[] layers)
    {
        var item = Item(InventoryConstants.ArmorSlot);
        this.Book(item, layers);
        return this.Factory().GetPowerUps(item, this._attributes).ToList();
    }
}
