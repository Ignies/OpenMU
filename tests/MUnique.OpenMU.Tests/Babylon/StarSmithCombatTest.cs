// <copyright file="StarSmithCombatTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.Babylon;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Configuration.Items;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.StarSmithing;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// The effects on a hit or an event (Readme.md "PR 7b-2 contract"): the hooks read the wearer's worn values; the dice
/// and the clock are the test's.
/// </summary>
[TestFixture]
public class StarSmithCombatTest
{
    private const string PlugIn = "MUnique.OpenMU.GameServer.RemoteView.StarSmithing.StarSmithingBabylonPlugIn, MUnique.OpenMU.GameServer";

    private readonly Queue<double> _rolls = new();

    private readonly List<StarSmithProc> _procs = [];

    private readonly List<Point> _moves = [];

    private List<IAttackable> _nearby = [];

    private long _now = 1_000_000;

    private StarSmithCombat _combat = null!;

    /// <summary>
    /// A fresh engine with the test's dice, clock, neighbours and proc log.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._rolls.Clear();
        this._procs.Clear();
        this._moves.Clear();
        this._nearby = [];
        this._combat = new StarSmithCombat
        {
            Roll = () => this._rolls.Count > 0 ? this._rolls.Dequeue() : 0.999,
            Clock = () => this._now,
            Nearby = (_, _) => this._nearby,
            Send = p =>
            {
                this._procs.Add(p);
                return ValueTask.CompletedTask;
            },
            MoveTo = (p, to) =>
            {
                this._moves.Add(to);
                p.Position = to;
                return ValueTask.CompletedTask;
            },
            CanStand = (_, _) => true,
        };
    }

    /// <summary>
    /// The 38 event constellations are default recipes 200 + their catalogue number with the catalogue's shape, and the
    /// recipe limit leaves room for 7b-3 and 7c.
    /// </summary>
    [Test]
    public void TheDefaultsHoldTheEventConstellations()
    {
        var defaults = StarSmithingConfiguration.DefaultRecipes();
        int[] numbers = [245, 246, 247, 248, 249, 250, 251, 252, 253, 254, 257, 258, 259, 260, 261, 262, 263, 264, 265, 266, 267, 272, 274, 276, 277, 279, 281, 282, 283, 284, 285, 286, 287, 288, 289, 290, 313, 314];
        Assert.Multiple(() =>
        {
            Assert.That(defaults.Where(r => r.Effect is not null).Select(r => (int)r.Number), Is.SupersetOf(numbers));
            Assert.That(defaults, Has.Count.EqualTo(132));
            Assert.That(StarSmithConfigValidator.MaximumRecipes, Is.EqualTo(160));
            var ember = defaults.Single(r => r.Number == 245).Geometry!;
            Assert.That((ember.Nodes, ember.Turns, ember.Lengths), Is.EqualTo((5, new List<double> { 60, -30, 60 }, new List<double> { 1, 0.5, 0.5, 0.5 })));
            var lucky = defaults.Single(r => r.Number == 314).Geometry!;
            Assert.That((lucky.Nodes, lucky.Turns, lucky.Lengths), Is.EqualTo((6, new List<double> { 150, 30, 90, 90 }, new List<double> { 1, 1, 1.5, 2, 0.5 })));
            Assert.That(StarSmithConfigValidator.Validate(new StarSmithingConfiguration(), (_, _) => true), Is.Empty, "no two shapes match one drawing");
        });
    }

    /// <summary>
    /// A worn event layer feeds its worn value through 7b-1's pools: tier scaled, half against players for a split kind,
    /// 0 while its category is off (triggers are off by default), and Renewal multiplies the HP regeneration.
    /// </summary>
    [Test]
    public void WornValuesComeFromTheLayers()
    {
        var config = new StarSmithingConfiguration();
        var attributes = new AttributeSystem([], [], []);
        attributes.AddElement(new ConstantElement(0.02f), Stats.HealthRecoveryMultiplier);
        var item = new MUnique.OpenMU.Persistence.BasicModel.Item
        {
            Id = Guid.NewGuid(),
            ItemSlot = InventoryConstants.ArmorSlot,
            Durability = 10,
            Definition = new MUnique.OpenMU.Persistence.BasicModel.ItemDefinition { Group = 8, Number = 1, Durability = 10 },
        };
        StarSmithLayerBook.Set(item.Id, [Layer(245, StarSmithSignTier.Virulent), Layer(279, StarSmithSignTier.Virulent), Layer(260, StarSmithSignTier.Faint)]);
        try
        {
            var inner = new Mock<IItemPowerUpFactory>();
            inner.Setup(f => f.GetPowerUps(It.IsAny<Item>(), It.IsAny<AttributeSystem>())).Returns([]);
            var factory = new StarSmithItemPowerUpFactory(inner.Object, () => config.Balance, () => StarSmithEffectTable.From(config));
            var powerUps = factory.GetPowerUps(item, attributes).ToList();
            Assert.Multiple(() =>
            {
                Assert.That(attributes[StarSmithEffects.Worn(StarSmithEffectKind.EmberBite, false)], Is.EqualTo(0.08f).Within(0.0001f));
                Assert.That(attributes[StarSmithEffects.Worn(StarSmithEffectKind.EmberBite, true)], Is.EqualTo(0.04f).Within(0.0001f));
                Assert.That(attributes[StarSmithEffects.Worn(StarSmithEffectKind.Blink, false)], Is.Zero, "triggers are off by default");
                Assert.That(attributes[Stats.HealthRecoveryMultiplier], Is.EqualTo(0.02f * 1.1f).Within(0.0001f), "Renewal at Faint: +10%");
            });

            config.EffectSwitches.Triggers = true;
            var onAgain = factory.GetPowerUps(item, attributes).ToList();
            Assert.That(attributes[StarSmithEffects.Worn(StarSmithEffectKind.Blink, false)], Is.EqualTo(6f).Within(0.0001f), "flat: tiles, from the next recount");
            Assert.That(onAgain, Is.Not.Empty);
            Assert.That(StarSmithCombat.Worn(new Mock<IAttacker>().Object, StarSmithEffectKind.Blink, false), Is.Zero);
            Assert.That(powerUps, Is.Not.Empty);
        }
        finally
        {
            StarSmithLayerBook.Forget(item.Id);
        }
    }

    /// <summary>
    /// Ember Bite burns for x% of the hit over 3 s, Venom Bite poisons for x% over 5 s and stacks up to 3, Frostbite slows,
    /// Sundering lowers the defence; each shows a proc.
    /// </summary>
    [Test]
    public async Task OnHitDebuffsAsync()
    {
        await using var attacker = await PlayerAsync().ConfigureAwait(false);
        var (target, _, _) = Monster();
        Wear(attacker, StarSmithEffectKind.EmberBite, 0.08f);
        Wear(attacker, StarSmithEffectKind.VenomBite, 0.1f);
        Wear(attacker, StarSmithEffectKind.Frostbite, 0.2f);
        Wear(attacker, StarSmithEffectKind.Sundering, 0.1f);

        for (var i = 0; i < 4; i++)
        {
            await this._combat.AfterHitAsync(attacker, target.Object, null, Hit(500)).ConfigureAwait(false);
        }

        var effects = target.Object.MagicEffectList;
        Assert.Multiple(() =>
        {
            Assert.That(effects.ContainsEffect(0x4B), Is.True, "burn");
            Assert.That(effects.ContainsEffect(0x37), Is.True, "venom");
            Assert.That(effects.ContainsEffect(0x38), Is.True, "slow");
            Assert.That(effects.ContainsEffect(0x4D), Is.True, "sunder");
            Assert.That(target.Object.Attributes[Stats.InnovationDefDecrement], Is.EqualTo(0.1f).Within(0.0001f));
            var burn = this._procs.Last(p => p.Kind == StarSmithEffectKind.EmberBite);
            Assert.That((burn.Value, burn.DurationMs, burn.Target), Is.EqualTo((40, 3000, (IIdentifiable)target.Object)));
            var venom = this._procs.Where(p => p.Kind == StarSmithEffectKind.VenomBite).Select(p => (p.Count, p.Value));
            Assert.That(venom, Is.EqualTo(new[] { ((byte)1, 10), ((byte)2, 20), ((byte)3, 30), ((byte)3, 30) }), "10 a second a bite, 3 stacks");
            Assert.That(this._procs.Last(p => p.Kind == StarSmithEffectKind.Frostbite).Value, Is.EqualTo(2000));
        });
    }

    /// <summary>
    /// Bleed rolls its chance and opens a wound of 2% of the target's maximum HP a second; a monster immune to debuffs
    /// takes none.
    /// </summary>
    [Test]
    public async Task BleedRollsAndBossesAreImmuneAsync()
    {
        await using var attacker = await PlayerAsync().ConfigureAwait(false);
        var (target, _, _) = Monster(max: 5000);
        Wear(attacker, StarSmithEffectKind.Bleed, 0.1f);
        this._rolls.Enqueue(0.5);
        await this._combat.AfterHitAsync(attacker, target.Object, null, Hit(500)).ConfigureAwait(false);
        Assert.That(target.Object.MagicEffectList.ContainsEffect(0x4A), Is.False, "missed the roll");

        this._rolls.Enqueue(0.05);
        await this._combat.AfterHitAsync(attacker, target.Object, null, Hit(500)).ConfigureAwait(false);
        Assert.That(target.Object.MagicEffectList.ContainsEffect(0x4A), Is.True);
        Assert.That(this._procs.Single(p => p.Kind == StarSmithEffectKind.Bleed).Value, Is.EqualTo(100));

        var (boss, _, _) = Monster(immune: true);
        Wear(attacker, StarSmithEffectKind.EmberBite, 0.08f);
        this._rolls.Enqueue(0.05);
        await this._combat.AfterHitAsync(attacker, boss.Object, null, Hit(500)).ConfigureAwait(false);
        Assert.That(boss.Object.MagicEffectList.GetActiveEffectsSnapshot(), Is.Empty);
        Assert.That(StarSmithCombat.IsBossOrElite(boss.Object), Is.True);
        Assert.That(StarSmithCombat.IsBossOrElite(target.Object), Is.False);
    }

    /// <summary>
    /// A wound never bleeds harder a second than the hit that opened it: 2% of a huge monster's HP would be uncapped.
    /// </summary>
    [Test]
    public async Task BleedIsCappedByTheOpeningHitAsync()
    {
        await using var attacker = await PlayerAsync().ConfigureAwait(false);
        var (target, _, _) = Monster(max: 10_000_000);
        Wear(attacker, StarSmithEffectKind.Bleed, 0.1f);
        this._rolls.Enqueue(0.05);
        await this._combat.AfterHitAsync(attacker, target.Object, null, Hit(500)).ConfigureAwait(false);
        Assert.That(this._procs.Single(p => p.Kind == StarSmithEffectKind.Bleed).Value, Is.EqualTo(500));
    }

    /// <summary>
    /// Vampire heals and Mana Thief restores a share of the damage; against a player the PvP value (half) counts.
    /// </summary>
    [Test]
    public async Task LifeAndManaStealAsync()
    {
        await using var attacker = await PlayerAsync().ConfigureAwait(false);
        await using var victim = await PlayerAsync(attacker.GameContext).ConfigureAwait(false);
        var (monster, _, _) = Monster();
        Wear(attacker, StarSmithEffectKind.Vampire, 0.03f);
        Wear(attacker, StarSmithEffectKind.Vampire, 0.015f, pvp: true);
        Wear(attacker, StarSmithEffectKind.ManaThief, 0.03f);
        attacker.Attributes![Stats.CurrentHealth] = 10;
        attacker.Attributes[Stats.CurrentMana] = 0;

        await this._combat.AfterHitAsync(attacker, monster.Object, null, Hit(1000)).ConfigureAwait(false);
        Assert.That((attacker.Attributes[Stats.CurrentHealth], attacker.Attributes[Stats.CurrentMana]), Is.EqualTo((40f, 30f)));

        await this._combat.AfterHitAsync(attacker, victim, null, Hit(1000)).ConfigureAwait(false);
        Assert.That(attacker.Attributes[Stats.CurrentHealth], Is.EqualTo(55f), "15 in PvP");
        Assert.That(this._procs.Count(p => p.Kind == StarSmithEffectKind.Vampire && p.WearerOnly), Is.EqualTo(2));
    }

    /// <summary>
    /// Thunderclap chains to the 2 nearest other monsters for half the hit; Meteor falls on a critical hit for 150%; Echo
    /// lands a skill hit again; Splinter splashes a single-target skill hit to the monsters beside the target.
    /// </summary>
    [Test]
    public async Task ProcDamageAsync()
    {
        await using var attacker = await PlayerAsync().ConfigureAwait(false);
        var (target, _, targetDamage) = Monster(at: new Point(100, 100));
        var (near, _, nearDamage) = Monster(at: new Point(101, 100));
        var (second, _, secondDamage) = Monster(at: new Point(102, 101));
        var (far, _, farDamage) = Monster(at: new Point(103, 103));
        this._nearby = [target.Object, far.Object, second.Object, near.Object, attacker];
        Wear(attacker, StarSmithEffectKind.Thunderclap, 0.08f);
        this._rolls.Enqueue(0.01);
        await this._combat.AfterHitAsync(attacker, target.Object, null, Hit(400)).ConfigureAwait(false);
        Assert.That((nearDamage.Sum(), secondDamage.Sum(), farDamage.Sum(), targetDamage.Sum()), Is.EqualTo((200L, 200L, 0L, 0L)));
        Assert.That(this._procs.Count(p => p.Kind == StarSmithEffectKind.Thunderclap), Is.EqualTo(2));

        Wear(attacker, StarSmithEffectKind.Thunderclap, -0.08f);
        Wear(attacker, StarSmithEffectKind.Meteor, 0.06f);
        this._rolls.Enqueue(0.01);
        await this._combat.AfterHitAsync(attacker, target.Object, null, Hit(400)).ConfigureAwait(false);
        Assert.That(targetDamage.Sum(), Is.Zero, "no critical hit, no meteor");
        this._rolls.Enqueue(0.01);
        await this._combat.AfterHitAsync(attacker, target.Object, null, Hit(400, DamageAttributes.Critical)).ConfigureAwait(false);
        Assert.That(targetDamage.Sum(), Is.EqualTo(600L));

        Wear(attacker, StarSmithEffectKind.Meteor, -0.06f);
        Wear(attacker, StarSmithEffectKind.Echo, 0.05f);
        Wear(attacker, StarSmithEffectKind.Splinter, 0.2f);
        var single = new SkillEntry { Skill = new Skill { Number = 1, Target = SkillTarget.Explicit } };
        this._rolls.Enqueue(0.01);
        await this._combat.AfterHitAsync(attacker, target.Object, single, Hit(400)).ConfigureAwait(false);
        Assert.That(targetDamage.Sum(), Is.EqualTo(1000L), "echo: 400 again");
        Assert.That(nearDamage.Sum(), Is.EqualTo(280L), "splinter: 20% to the one beside");
        Assert.That(secondDamage.Sum(), Is.EqualTo(200L), "not beside");
    }

    /// <summary>
    /// Executioner raises a hit on a target under 30% HP, Giantslayer one on a boss or elite, Momentum each hit within 2 s.
    /// </summary>
    [Test]
    public async Task DamageBonusesAsync()
    {
        await using var attacker = await PlayerAsync().ConfigureAwait(false);
        var (weak, weakAttributes, _) = Monster(health: 200, max: 1000);
        var (elite, _, _) = Monster(immune: true);
        Wear(attacker, StarSmithEffectKind.Executioner, 0.15f);
        Wear(attacker, StarSmithEffectKind.Giantslayer, 0.1f);

        Assert.That((await this._combat.BeforeHitAsync(attacker, weak.Object, null, Hit(1000)).ConfigureAwait(false)).HealthDamage, Is.EqualTo(1150u));
        Assert.That((await this._combat.BeforeHitAsync(attacker, elite.Object, null, Hit(1000)).ConfigureAwait(false)).HealthDamage, Is.EqualTo(1100u));
        weakAttributes[Stats.CurrentHealth] = 900;
        Assert.That((await this._combat.BeforeHitAsync(attacker, weak.Object, null, Hit(1000)).ConfigureAwait(false)).HealthDamage, Is.EqualTo(1000u));

        Wear(attacker, StarSmithEffectKind.Momentum, 0.02f);
        var damages = new List<uint>();
        for (var i = 0; i < 7; i++)
        {
            this._now += 1000;
            damages.Add((await this._combat.BeforeHitAsync(attacker, weak.Object, null, Hit(1000)).ConfigureAwait(false)).HealthDamage);
        }

        this._now += 2500;
        damages.Add((await this._combat.BeforeHitAsync(attacker, weak.Object, null, Hit(1000)).ConfigureAwait(false)).HealthDamage);
        Assert.That(damages, Is.EqualTo(new uint[] { 1000, 1020, 1040, 1060, 1080, 1100, 1100, 1000 }));
    }

    /// <summary>
    /// Ward blocks and Evasion dodges a hit (Ward rolls first); Thorns hits the attacker back with a share of the defence;
    /// Stoneskin lowers damage after 2 s without moving.
    /// </summary>
    [Test]
    public async Task DefenceAsync()
    {
        await using var defender = await PlayerAsync().ConfigureAwait(false);
        var (monster, _, back) = Monster();
        Wear(defender, StarSmithEffectKind.Ward, 0.05f);
        Wear(defender, StarSmithEffectKind.Evasion, 0.04f);
        this._rolls.Enqueue(0.01);
        var blocked = await this._combat.BeforeHitAsync(Attacker(monster), defender, null, Hit(300)).ConfigureAwait(false);
        this._rolls.Enqueue(0.5);
        this._rolls.Enqueue(0.01);
        var dodged = await this._combat.BeforeHitAsync(Attacker(monster), defender, null, Hit(300)).ConfigureAwait(false);
        Assert.That((blocked.TotalDamage, dodged.TotalDamage), Is.EqualTo((0u, 0u)));
        Assert.That(this._procs.Select(p => (p.Kind, p.Value)), Is.EqualTo(new[] { (StarSmithEffectKind.Ward, 300), (StarSmithEffectKind.Evasion, 300) }));

        Wear(defender, StarSmithEffectKind.Thorns, 0.2f);
        defender.Attributes!.AddElement(new ConstantElement(500), Stats.DefenseFinal);
        await this._combat.AfterHitAsync(Attacker(monster), defender, null, Hit(300)).ConfigureAwait(false);
        Assert.That(back, Is.EqualTo(new[] { 100L }), "20% of a defence of 500");

        Wear(defender, StarSmithEffectKind.Stoneskin, 0.1f);
        this._combat.Moved(defender);
        this._now += 1000;
        Assert.That((await this._combat.BeforeHitAsync(Attacker(monster), defender, null, Hit(300)).ConfigureAwait(false)).HealthDamage, Is.EqualTo(300u), "moved 1 s ago");
        this._now += 1500;
        Assert.That((await this._combat.BeforeHitAsync(Attacker(monster), defender, null, Hit(300)).ConfigureAwait(false)).HealthDamage, Is.EqualTo(270u));
    }

    /// <summary>
    /// Last Stand opens 6 s of lower damage when a hit leaves the wearer under 20% HP, once a minute; Phoenix keeps the
    /// wearer alive at x% HP once per 10 minutes.
    /// </summary>
    [Test]
    public async Task StayingAliveAsync()
    {
        await using var defender = await PlayerAsync().ConfigureAwait(false);
        var (monster, _, _) = Monster();
        Wear(defender, StarSmithEffectKind.LastStand, 0.3f);
        Wear(defender, StarSmithEffectKind.Phoenix, 0.2f);
        defender.Attributes![Stats.CurrentHealth] = 150;
        await this._combat.AfterHitAsync(Attacker(monster), defender, null, Hit(100)).ConfigureAwait(false);
        Assert.That((await this._combat.BeforeHitAsync(Attacker(monster), defender, null, Hit(100)).ConfigureAwait(false)).HealthDamage, Is.EqualTo(70u));
        this._now += 6001;
        Assert.That((await this._combat.BeforeHitAsync(Attacker(monster), defender, null, Hit(100)).ConfigureAwait(false)).HealthDamage, Is.EqualTo(100u), "6 s are over");
        await this._combat.AfterHitAsync(Attacker(monster), defender, null, Hit(100)).ConfigureAwait(false);
        Assert.That((await this._combat.BeforeHitAsync(Attacker(monster), defender, null, Hit(100)).ConfigureAwait(false)).HealthDamage, Is.EqualTo(100u), "once a minute");

        defender.Attributes[Stats.CurrentHealth] = 0;
        Assert.That(await this._combat.TrySaveFromDeathAsync(defender, Attacker(monster)).ConfigureAwait(false), Is.True);
        Assert.That(defender.Attributes[Stats.CurrentHealth], Is.EqualTo(200f), "20% of 1000");
        defender.Attributes[Stats.CurrentHealth] = 0;
        this._now += 599_000;
        Assert.That(await this._combat.TrySaveFromDeathAsync(defender, Attacker(monster)).ConfigureAwait(false), Is.False, "once per 10 minutes");
        this._now += 1000;
        Assert.That(await this._combat.TrySaveFromDeathAsync(defender, Attacker(monster)).ConfigureAwait(false), Is.True);
        Assert.That(this._procs.Count(p => p.Kind == StarSmithEffectKind.Phoenix), Is.EqualTo(2));
    }

    /// <summary>
    /// Cleanse ends a debuff at once by its chance; Unshaken shortens a stun or a slow; Retribution hits the last attacker
    /// when a stun lands.
    /// </summary>
    [Test]
    public async Task EffectsPutOnTheWearerAsync()
    {
        await using var wearer = await PlayerAsync().ConfigureAwait(false);
        var (monster, _, back) = Monster();
        Wear(wearer, StarSmithEffectKind.Cleanse, 0.25f);
        this._rolls.Enqueue(0.1);
        Assert.That(await this._combat.OnEffectAddingAsync(wearer, Effect(0x37, 5000, Stats.IsPoisoned)).ConfigureAwait(false), Is.False, "cleansed");
        Assert.That(await this._combat.OnEffectAddingAsync(wearer, Effect(1, 5000, Stats.DefenseBase)).ConfigureAwait(false), Is.True, "a buff is no debuff");
        Assert.That(this._procs.Single().Value, Is.EqualTo(0x37));

        Wear(wearer, StarSmithEffectKind.Cleanse, -0.25f);
        Wear(wearer, StarSmithEffectKind.Unshaken, 0.4f);
        Wear(wearer, StarSmithEffectKind.Retribution, 0.1f);
        await this._combat.AfterHitAsync(Attacker(monster), wearer, null, Hit(10)).ConfigureAwait(false);
        var stun = Effect(0x3D, 5000, Stats.IsStunned);
        Assert.That(await this._combat.OnEffectAddingAsync(wearer, stun).ConfigureAwait(false), Is.True);
        Assert.That(stun.Duration, Is.EqualTo(TimeSpan.FromMilliseconds(3000)));
        Assert.That(back, Is.EqualTo(new[] { 100L }), "10% of 1000 HP");
    }

    /// <summary>
    /// Overcharge raises the first cast after 5 s without one; Overflow arms on a full-mana cast and raises the next one;
    /// Time Slip shows the skill whose cooldown resets.
    /// </summary>
    [Test]
    public async Task SkillCastsAsync()
    {
        await using var caster = await PlayerAsync().ConfigureAwait(false);
        var (monster, _, _) = Monster();
        var skill = new Skill { Number = 9 };
        var entry = new SkillEntry { Skill = skill };
        Wear(caster, StarSmithEffectKind.Overcharge, 0.25f);
        Wear(caster, StarSmithEffectKind.Overflow, 0.2f);
        Wear(caster, StarSmithEffectKind.TimeSlip, 0.04f);

        this._rolls.Enqueue(0.5);
        await this._combat.OnSkillCastAsync(caster, skill, manaWasFull: true).ConfigureAwait(false);
        Assert.That((await this._combat.BeforeHitAsync(caster, monster.Object, entry, Hit(1000)).ConfigureAwait(false)).HealthDamage, Is.EqualTo(1250u), "idle before");

        this._now += 1500;
        this._rolls.Enqueue(0.01);
        await this._combat.OnSkillCastAsync(caster, skill, manaWasFull: false).ConfigureAwait(false);
        Assert.That((await this._combat.BeforeHitAsync(caster, monster.Object, entry, Hit(1000)).ConfigureAwait(false)).HealthDamage, Is.EqualTo(1200u), "overflow released");

        this._now += 1500;
        this._rolls.Enqueue(0.5);
        await this._combat.OnSkillCastAsync(caster, skill, manaWasFull: false).ConfigureAwait(false);
        Assert.That((await this._combat.BeforeHitAsync(caster, monster.Object, entry, Hit(1000)).ConfigureAwait(false)).HealthDamage, Is.EqualTo(1000u));
        Assert.That(this._procs.Single(p => p.Kind == StarSmithEffectKind.TimeSlip).Value, Is.EqualTo(9));
        Assert.That(this._procs.Where(p => p.Kind == StarSmithEffectKind.Overflow).Select(p => p.Count), Is.EqualTo(new byte[] { 0, 1 }));
    }

    /// <summary>
    /// Blink moves the wearer away from the attacker of a critical hit, once a minute; Nova freezes the monsters around
    /// when a hit leaves the wearer under 40% HP; Veil hides the wearer from monsters under 25% HP.
    /// </summary>
    [Test]
    public async Task DefensiveTriggersAsync()
    {
        await using var wearer = await PlayerAsync().ConfigureAwait(false);
        wearer.Position = new Point(100, 100);
        var (monster, _, _) = Monster(at: new Point(98, 100));
        var (other, _, _) = Monster(at: new Point(101, 101));
        this._nearby = [monster.Object, other.Object, wearer];
        Wear(wearer, StarSmithEffectKind.Blink, 6);
        Wear(wearer, StarSmithEffectKind.Nova, 2);
        Wear(wearer, StarSmithEffectKind.Veil, 3);

        await this._combat.AfterHitAsync(Attacker(monster), wearer, null, Hit(10, DamageAttributes.Critical)).ConfigureAwait(false);
        Assert.That(this._moves, Is.EqualTo(new[] { new Point(106, 100) }));
        await this._combat.AfterHitAsync(Attacker(monster), wearer, null, Hit(10, DamageAttributes.Critical)).ConfigureAwait(false);
        Assert.That(this._moves, Has.Count.EqualTo(1), "cooldown");
        wearer.Position = new Point(100, 100);

        wearer.Attributes![Stats.CurrentHealth] = 200;
        await this._combat.AfterHitAsync(Attacker(monster), wearer, null, Hit(10)).ConfigureAwait(false);
        Assert.Multiple(() =>
        {
            Assert.That(monster.Object.Attributes[Stats.IsFrozen], Is.EqualTo(1f));
            Assert.That(other.Object.Attributes[Stats.IsFrozen], Is.EqualTo(1f));
            Assert.That(wearer.Attributes[Stats.IsHiddenFromMonsters], Is.EqualTo(1f));
            Assert.That(this._procs.Single(p => p.Kind == StarSmithEffectKind.Nova).Count, Is.EqualTo(2));
            Assert.That(this._procs.Single(p => p.Kind == StarSmithEffectKind.Veil).DurationMs, Is.EqualTo(3000));
        });
    }

    /// <summary>
    /// A kill: Lightning Call strikes the nearest monsters for the killing hit, Haste raises the speeds, Second Wind
    /// heals; a kill by proc damage starts nothing.
    /// </summary>
    [Test]
    public async Task KillsAsync()
    {
        await using var killer = await PlayerAsync().ConfigureAwait(false);
        var (killed, _, _) = Monster(at: new Point(100, 100));
        killed.Setup(m => m.LastDeath).Returns(new DeathInformation(killer.Id, "killer", Hit(700), 0));
        var (near, _, nearDamage) = Monster(at: new Point(101, 100));
        this._nearby = [killed.Object, near.Object];
        Wear(killer, StarSmithEffectKind.LightningCall, 3);
        Wear(killer, StarSmithEffectKind.Haste, 0.2f);
        Wear(killer, StarSmithEffectKind.SecondWind, 0.03f);
        killer.Attributes![Stats.CurrentHealth] = 100;
        killer.Attributes.AddElement(new ConstantElement(1), Stats.MovementSpeedFactor);
        var speed = killer.Attributes[Stats.MovementSpeedFactor];

        await this._combat.OnKilledAsync(killed.Object, killer).ConfigureAwait(false);
        Assert.Multiple(() =>
        {
            Assert.That(nearDamage, Is.EqualTo(new[] { 700L }));
            Assert.That(killer.Attributes[Stats.CurrentHealth], Is.EqualTo(130f));
            Assert.That(killer.Attributes[Stats.MovementSpeedFactor], Is.EqualTo(speed * 1.2f).Within(0.0001f));
            Assert.That(this._procs.Select(p => p.Kind), Is.EquivalentTo(new[] { StarSmithEffectKind.LightningCall, StarSmithEffectKind.Haste, StarSmithEffectKind.SecondWind }));
        });
    }

    /// <summary>
    /// Rally: a party member dying near the wearer gives the party there +x% damage for 10 s.
    /// </summary>
    [Test]
    public async Task RallyAsync()
    {
        await using var wearer = await PlayerAsync().ConfigureAwait(false);
        await using var friend = await PlayerAsync(wearer.GameContext).ConfigureAwait(false);
        await using var fallen = await PlayerAsync(wearer.GameContext).ConfigureAwait(false);
        var party = new Party(new PartyManager(5, new NullLogger<Party>()), 5, new NullLogger<Party>());
        await party.AddAsync(wearer).ConfigureAwait(false);
        await party.AddAsync(friend).ConfigureAwait(false);
        await party.AddAsync(fallen).ConfigureAwait(false);
        wearer.Party = party;
        friend.Party = party;
        fallen.Party = party;
        Wear(wearer, StarSmithEffectKind.Rally, 0.1f);
        var (monster, _, _) = Monster();

        await this._combat.OnKilledAsync(fallen, Attacker(monster)).ConfigureAwait(false);
        Assert.That((await this._combat.BeforeHitAsync(friend, monster.Object, null, Hit(1000)).ConfigureAwait(false)).HealthDamage, Is.EqualTo(1100u));
        this._now += 10_001;
        Assert.That((await this._combat.BeforeHitAsync(friend, monster.Object, null, Hit(1000)).ConfigureAwait(false)).HealthDamage, Is.EqualTo(1000u));
        Assert.That(this._procs.Count(p => p.Kind == StarSmithEffectKind.Rally), Is.EqualTo(2));
    }

    /// <summary>
    /// Lucky Strike rolls its chance; a jewel is a jewel of the usual mixes; Ruud raises the Ruud found.
    /// </summary>
    [Test]
    public async Task FortuneAsync()
    {
        await using var player = await PlayerAsync().ConfigureAwait(false);
        Wear(player, StarSmithEffectKind.LuckyStrike, 0.01f);
        Wear(player, StarSmithEffectKind.Ruud, 0.1f);
        this._rolls.Enqueue(0.5);
        this._rolls.Enqueue(0.005);
        Assert.That((this._combat.RollsLuckyStrike(player), this._combat.RollsLuckyStrike(player)), Is.EqualTo((false, true)));
        Assert.That(StarSmithCombat.IsJewel(ItemOf(14, 13)), Is.True, "bless");
        Assert.That(StarSmithCombat.IsJewel(ItemOf(12, 15)), Is.True, "chaos");
        Assert.That(StarSmithCombat.IsJewel(ItemOf(0, 1)), Is.False);
        Assert.That(StarSmithCombat.RuudFound(player, 1000), Is.EqualTo(1100));
    }

    /// <summary>
    /// The hooks are wired: with Star Smithing on, a skill cast goes through the engine (Time Slip shows its proc).
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task ACastGoesThroughTheEngineAsync()
    {
        await using var caster = await PlayerAsync().ConfigureAwait(false);
        caster.GameContext.FeaturePlugIns.AddPlugIn(new StarSmithingFeaturePlugIn { Configuration = new StarSmithingConfiguration(), Combat = this._combat }, true);
        var skill = new Mock<Skill>();
        skill.SetupAllProperties();
        skill.Setup(x => x.Requirements).Returns(new List<AttributeRequirement>());
        skill.Setup(x => x.ConsumeRequirements).Returns(new List<AttributeRequirement>());
        skill.Object.Number = 12;
        Wear(caster, StarSmithEffectKind.TimeSlip, 1);
        this._rolls.Enqueue(0);

        Assert.That(await caster.TryConsumeForSkillAsync(new SkillEntry { Skill = skill.Object }).ConfigureAwait(false), Is.True);
        Assert.That(this._procs.Single().Value, Is.EqualTo(12));
    }

    /// <summary>
    /// EE AB: kind, count, source and target ids, value, point, duration.
    /// </summary>
    [Test]
    public async Task TheProcPacketAsync()
    {
        var (player, output) = CastleSiegeRemoteViewTestHelper.CreatePlayer(GameServer.BabylonClient.Version);
        var id = player.GetId(player);
        var type = Type.GetType(PlugIn)!;
        var view = (MUnique.OpenMU.GameLogic.Views.StarSmithing.IStarSmithingViewPlugIn)Activator.CreateInstance(type, player)!;
        await view.SendEffectProcAsync(new StarSmithProc(StarSmithEffectKind.Blink, player, null, 6, 0, new Point(106, 100), 0)).ConfigureAwait(false);
        Assert.That(output.ToArray(), Is.EqualTo(new byte[] { 0xC1, 18, 0xEE, 0xAB, 79, 0, (byte)id, (byte)(id >> 8), 0xFF, 0xFF, 6, 0, 0, 0, 106, 100, 0, 0 }));
    }

    private static IAttacker Attacker(Mock<IAttackable> monster) => (IAttacker)monster.Object;

    private static StarSmithLayer Layer(short number, StarSmithSignTier tier)
        => new(number, tier, 0, [new(0, 0), new(100, 0), new(0, 100)]);

    private static Item ItemOf(byte group, short number) => new MUnique.OpenMU.Persistence.BasicModel.Item
    {
        Definition = new MUnique.OpenMU.Persistence.BasicModel.ItemDefinition { Group = group, Number = number },
    };

    private static HitInfo Hit(uint damage, DamageAttributes attributes = DamageAttributes.Undefined) => new(damage, 0, attributes);

    private static MagicEffect Effect(short number, int ms, AttributeDefinition target)
        => new(TimeSpan.FromMilliseconds(ms), new MagicEffectDefinition { Number = number }, new MagicEffect.ElementWithTarget(new ConstantElement(1), target));

    private static void Wear(IAttackable wearer, StarSmithEffectKind kind, float value, bool pvp = false)
        => wearer.Attributes.AddElement(new ConstantElement(value), StarSmithEffects.Worn(kind, pvp));

    private static async ValueTask<Player> PlayerAsync(IGameContext? context = null)
    {
        var player = context is null ? await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false) : await PlayerTestHelper.CreatePlayerAsync(context).ConfigureAwait(false);
        player.Attributes!.AddElement(new ConstantElement(1000 - player.Attributes[Stats.MaximumHealth]), Stats.MaximumHealth);
        player.Attributes.AddElement(new ConstantElement(1000 - player.Attributes[Stats.MaximumMana]), Stats.MaximumMana);
        player.Attributes[Stats.CurrentHealth] = 1000;
        player.IsAlive = true;
        return player;
    }

    private static (Mock<IAttackable> Mock, IAttributeSystem Attributes, List<long> Damage) Monster(float health = 1000, float max = 1000, bool immune = false, Point at = default)
    {
        var attributes = new AttributeSystem([new MUnique.OpenMU.AttributeSystem.StatAttribute(Stats.CurrentHealth, health)], [], []);
        attributes.AddElement(new ConstantElement(max), Stats.MaximumHealth);
        if (immune)
        {
            attributes.AddElement(new ConstantElement(1), Stats.IsImmuneToDebuffs);
        }

        var damage = new List<long>();
        var mock = new Mock<IAttackable>();
        mock.As<IAttacker>().Setup(a => a.Attributes).Returns(attributes);
        var effects = new MagicEffectsList(mock.Object);
        mock.Setup(m => m.Attributes).Returns(attributes);
        mock.Setup(m => m.MagicEffectList).Returns(effects);
        mock.Setup(m => m.IsAlive).Returns(true);
        mock.Setup(m => m.Position).Returns(at);
        mock.Setup(m => m.ApplyBleedingDamageAsync(It.IsAny<IAttacker>(), It.IsAny<uint>())).Callback<IAttacker, uint>((_, d) => damage.Add(d)).Returns(ValueTask.CompletedTask);
        mock.Setup(m => m.ReflectDamageAsync(It.IsAny<IAttacker>(), It.IsAny<uint>())).Callback<IAttacker, uint>((_, d) => damage.Add(d)).Returns(ValueTask.CompletedTask);
        return (mock, attributes, damage);
    }
}
