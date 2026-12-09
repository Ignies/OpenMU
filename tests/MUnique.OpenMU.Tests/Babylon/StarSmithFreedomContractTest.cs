// <copyright file="StarSmithFreedomContractTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.Babylon;

using MUnique.OpenMU.GameLogic.StarSmithing;
using MUnique.OpenMU.Network.Packets.Babylon;

/// <summary>
/// The shape of PR 7c (StarSmithing/Readme.md "PR 7c contract"): the record's flag, the kinds and categories, the
/// switches, the defaults and the wire size.
/// </summary>
[TestFixture]
public class StarSmithFreedomContractTest
{
    /// <summary>
    /// The customisation record carries the flag and its time.
    /// </summary>
    [Test]
    public void TheRecordCarriesTheFlag()
    {
        var type = typeof(DataModel.Entities.ItemCustomization);
        Assert.Multiple(() =>
        {
            Assert.That(type.GetProperty("Freed")?.PropertyType, Is.EqualTo(typeof(bool)));
            Assert.That(type.GetProperty("FreedAt")?.PropertyType, Is.EqualTo(typeof(DateTime?)));
        });
    }

    /// <summary>
    /// Kinds 23 to 27 are known, Freedom in its own category (10, off by default), the binding kinds in theirs (11, on).
    /// </summary>
    [Test]
    public void TheKindsAndSwitches()
    {
        var kinds = Enumerable.Range(23, 5).Select(k => (StarSmithEffectKind)k).ToList();
        Assert.That(kinds.All(StarSmithEffects.IsKnown), Is.True, "kinds 23-27 known");
        Assert.Multiple(() =>
        {
            Assert.That(kinds.Select(k => (int)StarSmithEffects.Definition(k).Category), Is.EqualTo(new[] { 10, 11, 11, 11, 11 }));
            Assert.That(kinds.Select(k => StarSmithEffects.Definition(k).Value), Is.EqualTo(new double[] { 1, 30, 60, 1, 25 }));
            Assert.That(kinds.Select(k => StarSmithEffects.Definition(k).Flat), Is.EqualTo(new[] { true, false, false, true, false }));
            var switches = new StarSmithEffectSwitches();
            Assert.That(switches.IsOn((StarSmithEffectCategory)10), Is.False, "freedom off by default");
            Assert.That(switches.IsOn((StarSmithEffectCategory)11), Is.True, "binding on by default");
            var json = StarSmithConfigJson.Write(new StarSmithingConfiguration()).ToJsonString();
            Assert.That(json, Does.Contain("\"freedom\":false").And.Contain("\"binding\":true"));
        });
    }

    /// <summary>
    /// The defaults gain 223-227 with the catalogue's values, and stay valid.
    /// </summary>
    [Test]
    public void TheDefaults()
    {
        var recipes = StarSmithingConfiguration.DefaultRecipes();
        var numbers = new short[] { 223, 224, 225, 226, 227 };
        Assert.That(recipes.Select(r => r.Number), Is.SupersetOf(numbers));
        Assert.Multiple(() =>
        {
            Assert.That(numbers.Select(n => recipes.Single(r => r.Number == n).Name), Is.EqualTo(new[] { "Freedom", "Lightness", "Endurance", "Steadfast", "Kinship" }));
            Assert.That(numbers.Select(n => (int)recipes.Single(r => r.Number == n).Effect!.Kind), Is.EqualTo(new[] { 23, 24, 25, 26, 27 }));
            Assert.That(recipes, Has.Count.EqualTo(132));
            Assert.That(StarSmithConfigValidator.Validate(new StarSmithingConfiguration { Recipes = recipes }, (_, _) => true), Is.Empty);
        });
    }

    /// <summary>
    /// EE 36 grows to 641 bytes: byte 640 is the Freedom flags.
    /// </summary>
    [Test]
    public void TheDetailGrows()
    {
        Assert.That(ItemCustomizationDetailRef.Length, Is.EqualTo(641));
    }
}
