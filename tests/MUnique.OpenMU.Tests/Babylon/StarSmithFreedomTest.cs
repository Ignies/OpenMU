// <copyright file="StarSmithFreedomTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.Babylon;

using Microsoft.Extensions.Logging.Abstractions;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.ItemCustomization;
using MUnique.OpenMU.GameLogic.StarSmithing;
using MUnique.OpenMU.GameLogic.Views.ItemCustomization;
using MUnique.OpenMU.GameServer.RemoteView.ItemCustomization;
using MUnique.OpenMU.Network.Packets.Babylon;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// Freedom and binding (Readme.md "PR 7c contract"): the class unlock at Lustre or better behind its own switch, the
/// equip rule, the wire, and the rules of the item itself (Lightness, Endurance, Steadfast, Kinship).
/// </summary>
[TestFixture]
public class StarSmithFreedomTest
{
    private readonly List<Guid> _booked = [];

    /// <summary>
    /// Forgets what the test booked.
    /// </summary>
    [TearDown]
    public void TearDown()
    {
        foreach (var id in this._booked)
        {
            StarSmithLayerBook.Forget(id);
            StarSmithBoostBook.Forget(id);
            StarSmithFreedom.Set(id, false);
        }

        this._booked.Clear();
    }

    /// <summary>
    /// Freedom frees at Lustre or better with its switch on; Hue gives the look only; off, nothing frees.
    /// </summary>
    [Test]
    public void FreesAtLustreOrBetter()
    {
        var on = Table(freedom: true);
        Assert.Multiple(() =>
        {
            Assert.That(StarSmithFreedom.Frees(on, [Layer(223, StarSmithSignTier.Lustre)]), Is.True);
            Assert.That(StarSmithFreedom.Frees(on, [Layer(101, StarSmithSignTier.Chroma), Layer(223, StarSmithSignTier.Chroma)]), Is.True);
            Assert.That(StarSmithFreedom.Frees(on, [Layer(223, StarSmithSignTier.Hue)]), Is.False, "a weak seal is the look only");
            Assert.That(StarSmithFreedom.Frees(on, [Layer(228, StarSmithSignTier.Chroma)]), Is.False);
            Assert.That(StarSmithFreedom.Frees(Table(freedom: false), [Layer(223, StarSmithSignTier.Chroma)]), Is.False, "off, it does not exist");
        });
    }

    /// <summary>
    /// After a seal an item is freed when it was, or when the seal frees a class-locked item; nothing a smith does
    /// clears it.
    /// </summary>
    [Test]
    public void ASealNeverUndoesAnUnlock()
    {
        var on = Table(freedom: true);
        Assert.Multiple(() =>
        {
            Assert.That(StarSmithFreedom.FreedAfterSeal(false, on, [Layer(223, StarSmithSignTier.Lustre)], classLocked: true), Is.True);
            Assert.That(StarSmithFreedom.FreedAfterSeal(false, on, [Layer(223, StarSmithSignTier.Lustre)], classLocked: false), Is.False, "every class wears it already");
            Assert.That(StarSmithFreedom.FreedAfterSeal(true, on, [Layer(223, StarSmithSignTier.Faint)], classLocked: true), Is.True, "a weaker reseal keeps it");
            Assert.That(StarSmithFreedom.FreedAfterSeal(true, on, [], classLocked: true), Is.True, "a downgrade keeps it");
        });
    }

    /// <summary>
    /// An item is class-locked when some class of the configuration is missing from its list.
    /// </summary>
    [Test]
    public void ClassLocked()
    {
        var (elf, knight) = (new Persistence.BasicModel.CharacterClass { Id = Guid.NewGuid(), Number = 8 }, new Persistence.BasicModel.CharacterClass { Id = Guid.NewGuid(), Number = 4 });
        var wings = new Persistence.BasicModel.ItemDefinition();
        wings.QualifiedCharacters.Add(elf);
        var shared = new Persistence.BasicModel.ItemDefinition();
        shared.QualifiedCharacters.Add(elf);
        shared.QualifiedCharacters.Add(knight);
        Assert.That((StarSmithFreedom.IsClassLocked(wings, [elf, knight]), StarSmithFreedom.IsClassLocked(shared, [elf, knight])), Is.EqualTo((true, false)));
    }

    /// <summary>
    /// With Freedom off on a world the constellation does not exist: it is no candidate and the Guidebook does not count it.
    /// </summary>
    [Test]
    public void OffTheConstellationDoesNotExist()
    {
        var recipes = StarSmithingConfiguration.DefaultRecipes();
        Assert.Multiple(() =>
        {
            Assert.That(StarSmithFreedom.Existing(recipes, new StarSmithEffectSwitches()).Select(r => (int)r.Number), Does.Not.Contain(223));
            Assert.That(StarSmithFreedom.Existing(recipes, new StarSmithEffectSwitches()), Has.Count.EqualTo(recipes.Count - 1));
            Assert.That(StarSmithFreedom.Existing(recipes, new StarSmithEffectSwitches { Freedom = true }), Has.Count.EqualTo(recipes.Count));
        });
    }

    /// <summary>
    /// A freed item may be equipped by a class it does not list where Freedom is in effect; its level and stat
    /// requirements stay; off, or not freed, the lock holds.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task TheEquipRuleReadsTheFlagAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var plugIn = Activate(player, freedom: true);
        var item = this.LockedItem(player, strength: 0);
        Assert.That(player.CompliesRequirements(item), Is.False, "not freed");

        StarSmithFreedom.Set(item.Id, true);
        Assert.That(player.CompliesRequirements(item), Is.True, "freed");

        plugIn.Configuration!.EffectSwitches.Freedom = false;
        plugIn.Configuration = Copy(plugIn.Configuration);
        Assert.That(player.CompliesRequirements(item), Is.False, "freedom off: the lock holds");

        plugIn.Configuration.EffectSwitches.Freedom = true;
        plugIn.Configuration = Copy(plugIn.Configuration);
        var heavy = this.LockedItem(player, strength: 500);
        StarSmithFreedom.Set(heavy.Id, true);
        Assert.That(player.CompliesRequirements(heavy), Is.False, "the stat requirement stays");
    }

    /// <summary>
    /// A changed record is forgotten, so the next equip reads the flag again.
    /// </summary>
    [Test]
    public void AForgottenItemIsReadAgain()
    {
        var id = Guid.NewGuid();
        this._booked.Add(id);
        StarSmithFreedom.Set(id, true);
        Assert.That(StarSmithFreedom.IsFreed(id), Is.True);
        ItemCustomizationCache.Forget(id);
        Assert.That((StarSmithFreedom.IsFreed(id), StarSmithFreedom.IsKnown(id)), Is.EqualTo((false, false)));
    }

    /// <summary>
    /// The wire: EE 34 flag 128 for an item freed and in effect, EE 36 byte 640 the Freedom flags.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task TheWireTellsAFreedItemAsync()
    {
        Assert.That((StarSmithFreedom.Flags(false, true), StarSmithFreedom.Flags(true, false), StarSmithFreedom.Flags(true, true)), Is.EqualTo(((byte)0, (byte)1, (byte)3)));

        var record = new DataModel.Entities.ItemCustomization { Version = 2, Freed = true };
        var (player, output) = CastleSiegeRemoteViewTestHelper.CreatePlayer(GameServer.BabylonClient.Version);
        var view = new ItemCustomizationBabylonPlugIn(player);
        await view.SendCustomizationsAsync(
        [
            new ItemCustomizationEntryData(ItemCustomizationStorage.Inventory, 0, 12, record) { Freedom = 3 },
            new ItemCustomizationEntryData(ItemCustomizationStorage.Inventory, 0, 13, record) { Freedom = 1 },
        ]).ConfigureAwait(false);
        var packet = new ItemCustomizationsRef(output.ToArray());
        Assert.That((packet[0].Flags & 128, packet[1].Flags & 128), Is.EqualTo((128, 0)));

        var (detailPlayer, detailOutput) = CastleSiegeRemoteViewTestHelper.CreatePlayer(GameServer.BabylonClient.Version);
        await new ItemCustomizationBabylonPlugIn(detailPlayer).SendDetailAsync(new ItemCustomizationEntryData(ItemCustomizationStorage.Inventory, 0, 12, record) { Freedom = 3 }).ConfigureAwait(false);
        var bytes = detailOutput.ToArray();
        Assert.That((bytes.Length, new ItemCustomizationDetailRef(bytes).Freedom), Is.EqualTo((641, (byte)3)));
    }

    /// <summary>
    /// Lightness lowers the item's own strength and agility requirements by its share, rounded up, at most 90%.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task LightnessLowersTheItemsRequirementsAsync()
    {
        Assert.That((StarSmithBinding.Lightened(40, 0.3), StarSmithBinding.Lightened(41, 0.3), StarSmithBinding.Lightened(40, 2)), Is.EqualTo((28, 29, 4)));

        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        Activate(player, freedom: false);
        var item = this.OwnItem(player, strength: 40);
        Assert.That(player.CompliesRequirements(item), Is.False, "28 strength, 40 asked");
        Book(item, Layer(224, StarSmithSignTier.Virulent));
        Assert.That(player.CompliesRequirements(item), Is.True, "-30%: 28 asked");
        Book(item, Layer(224, StarSmithSignTier.Faint));
        Assert.That(player.CompliesRequirements(item), Is.False, "-6%: 38 asked");
    }

    /// <summary>
    /// Endurance: the item loses durability (1 - x) times as fast; with binding off as before.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task EnduranceSlowsTheWearAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var plugIn = Activate(player, freedom: false);
        var item = this.OwnItem(player, strength: 0);
        item.Durability = 100;
        Book(item, Layer(225, StarSmithSignTier.Virulent));
        await player.DecreaseItemDurabilityAsync(item, 10).ConfigureAwait(false);
        Assert.That(item.Durability, Is.EqualTo(96).Within(0.0001), "60% slower");

        plugIn.Configuration!.EffectSwitches.Binding = false;
        plugIn.Configuration = Copy(plugIn.Configuration);
        await player.DecreaseItemDurabilityAsync(item, 10).ConfigureAwait(false);
        Assert.That(item.Durability, Is.EqualTo(86).Within(0.0001), "binding off");
    }

    /// <summary>
    /// Steadfast keeps the item on death at any tier; binding off, or without the layer, it does not.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task SteadfastKeepsTheItemAsync()
    {
        var player = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        var plugIn = Activate(player, freedom: false);
        var item = this.OwnItem(player, strength: 0);
        Assert.That(StarSmithBinding.KeepsOnDeath(player.GameContext, item), Is.False);
        Book(item, Layer(226, StarSmithSignTier.Faint));
        Assert.That(StarSmithBinding.KeepsOnDeath(player.GameContext, item), Is.True);
        plugIn.Configuration!.EffectSwitches.Binding = false;
        plugIn.Configuration = Copy(plugIn.Configuration);
        Assert.That(StarSmithBinding.KeepsOnDeath(player.GameContext, item), Is.False);
    }

    /// <summary>
    /// Kinship: the party member nearest the wearer gets x of the wearer's boosts into its own pools; out of range,
    /// it loses them; the share is never shared again.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task KinshipSharesWithTheNearestAsync()
    {
        var giver = await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false);
        Activate(giver, freedom: false);
        var near = await PlayerTestHelper.CreatePlayerAsync(giver.GameContext).ConfigureAwait(false);
        var far = await PlayerTestHelper.CreatePlayerAsync(giver.GameContext).ConfigureAwait(false);
        var party = new Party(new PartyManager(5, new NullLogger<Party>()), 5, new NullLogger<Party>());
        foreach (var member in new[] { giver, near, far })
        {
            await party.AddAsync(member).ConfigureAwait(false);
            member.Party = party;
            member.IsAlive = true;
        }

        giver.Position = new Point(100, 100);
        near.Position = new Point(102, 100);
        far.Position = new Point(106, 100);
        var armor = new Persistence.BasicModel.Item
        {
            Id = Guid.NewGuid(),
            Durability = 10,
            Definition = new Persistence.BasicModel.ItemDefinition { Group = 8, Number = 1, Durability = 10 },
        };
        this._booked.Add(armor.Id);
        StarSmithBoostBook.Set(armor.Id, [new StarSmithBoost(StarSmithBoostStat.MaxHealth, 20000)]);
        await giver.Inventory!.AddItemAsync(InventoryConstants.ArmorSlot, armor).ConfigureAwait(false);
        giver.Attributes!.AddElement(new ConstantElement(0.25f), StarSmithEffects.Worn(StarSmithEffectKind.Kinship, false));
        var nearBefore = near.Attributes![Stats.MaximumHealth];
        var farBefore = far.Attributes![Stats.MaximumHealth];

        StarSmithKinship.Refresh(giver);
        Assert.Multiple(() =>
        {
            Assert.That(near.Attributes[Stats.MaximumHealth] - nearBefore, Is.EqualTo(50).Within(0.01), "25% of 200");
            Assert.That(far.Attributes[Stats.MaximumHealth], Is.EqualTo(farBefore).Within(0.01));
            Assert.That(StarSmithKinship.ReceiverOf(giver), Is.SameAs(near));
        });

        near.Position = new Point(120, 100);
        StarSmithKinship.Refresh(giver);
        Assert.Multiple(() =>
        {
            Assert.That(near.Attributes[Stats.MaximumHealth], Is.EqualTo(nearBefore).Within(0.01), "out of range");
            Assert.That(far.Attributes[Stats.MaximumHealth] - farBefore, Is.EqualTo(50).Within(0.01), "the nearest now");
        });

        var giverBefore = giver.Attributes[Stats.MaximumHealth];
        StarSmithKinship.Refresh(far);
        Assert.That(giver.Attributes[Stats.MaximumHealth], Is.EqualTo(giverBefore).Within(0.01), "far has no Kinship: nothing comes back");
        giver.IsAlive = false;
        StarSmithKinship.Refresh(giver);
        Assert.That(far.Attributes[Stats.MaximumHealth], Is.EqualTo(farBefore).Within(0.01), "a dead giver shares nothing");
    }

    private static StarSmithEffectTable Table(bool freedom)
        => StarSmithEffectTable.From(new StarSmithingConfiguration { EffectSwitches = new StarSmithEffectSwitches { Freedom = freedom } });

    private static StarSmithLayer Layer(short number, StarSmithSignTier tier) => new(number, tier, 0, [new StarSmithPoint(0, 0), new StarSmithPoint(10, 0), new StarSmithPoint(0, 10)]);

    private static StarSmithingConfiguration Copy(StarSmithingConfiguration config) => new()
    {
        Recipes = config.Recipes,
        Balance = config.Balance,
        EffectSwitches = new StarSmithEffectSwitches { Freedom = config.EffectSwitches.Freedom, Binding = config.EffectSwitches.Binding },
    };

    private static StarSmithingFeaturePlugIn Activate(Player player, bool freedom)
    {
        var plugIn = new StarSmithingFeaturePlugIn { Configuration = new StarSmithingConfiguration { EffectSwitches = new StarSmithEffectSwitches { Freedom = freedom } } };
        player.GameContext.FeaturePlugIns.AddPlugIn(plugIn, true);
        return plugIn;
    }

    private Persistence.BasicModel.Item LockedItem(Player player, int strength)
    {
        var own = new Persistence.BasicModel.CharacterClass { Id = Guid.NewGuid(), Number = 1 };
        var other = new Persistence.BasicModel.CharacterClass { Id = Guid.NewGuid(), Number = 2 };
        player.SelectedCharacter!.CharacterClass = own;
        player.GameContext.Configuration.CharacterClasses.Add(own);
        player.GameContext.Configuration.CharacterClasses.Add(other);
        var definition = new Persistence.BasicModel.ItemDefinition { Group = 12, Number = 5 };
        definition.QualifiedCharacters.Add(other);
        definition.Requirements.Add(new Persistence.BasicModel.AttributeRequirement { Attribute = Stats.TotalStrengthRequirementValue, MinimumValue = strength });
        var item = new Persistence.BasicModel.Item { Id = Guid.NewGuid(), Definition = definition, Durability = 100 };
        this._booked.Add(item.Id);
        return item;
    }

    private Persistence.BasicModel.Item OwnItem(Player player, int strength)
    {
        var own = new Persistence.BasicModel.CharacterClass { Number = 1 };
        player.SelectedCharacter!.CharacterClass = own;
        var definition = new Persistence.BasicModel.ItemDefinition { Group = 8, Number = 5, Durability = 100 };
        definition.QualifiedCharacters.Add(own);
        definition.Requirements.Add(new Persistence.BasicModel.AttributeRequirement { Attribute = Stats.TotalStrengthRequirementValue, MinimumValue = strength });
        var item = new Persistence.BasicModel.Item { Id = Guid.NewGuid(), Definition = definition, Durability = 100 };
        this._booked.Add(item.Id);
        return item;
    }

    private static void Book(Persistence.BasicModel.Item item, StarSmithLayer layer) => StarSmithLayerBook.Set(item.Id, [layer]);
}
