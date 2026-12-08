// <copyright file="StarSmithSystemsTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.Babylon;

using Moq;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.DataModel.Entities;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.EnhanceTree;
using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.GameLogic.StarSmithing;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// The effects that need new systems (Readme.md "PR 7b-3 contract"): skill shape, control, summons, movement and the
/// cosmetics. The dice, the clock, moves, summons and timers are the test's.
/// </summary>
[TestFixture]
public class StarSmithSystemsTest
{
    private readonly Queue<double> _rolls = new();

    private readonly List<StarSmithProc> _procs = [];

    private readonly List<(IAttackable Who, Point To, bool Walk)> _shoves = [];

    private readonly List<(IAttackable Monster, IAttackable Target)> _taunts = [];

    private readonly List<(int Ms, Func<ValueTask> Action)> _later = [];

    private readonly List<Player> _recalls = [];

    private readonly Dictionary<Player, (IAttackable? Body, StarSmithEffectKind Kind)> _summons = [];

    private readonly List<(short Number, StarSmithEffectKind Kind, bool Passive)> _summoned = [];

    private readonly Dictionary<IAttacker, Player> _owners = [];

    private readonly Dictionary<IAttackable, MonsterDefinition> _definitions = [];

    private List<IAttackable> _nearby = [];

    private bool _controlPvp;

    private long _now = 1_000_000;

    private StarSmithCombat _combat = null!;

    /// <summary>
    /// A fresh engine with the test's dice, clock, neighbours, moves, summons and timers.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._rolls.Clear();
        this._procs.Clear();
        this._shoves.Clear();
        this._taunts.Clear();
        this._later.Clear();
        this._recalls.Clear();
        this._summons.Clear();
        this._summoned.Clear();
        this._owners.Clear();
        this._definitions.Clear();
        this._nearby = [];
        this._controlPvp = false;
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
                p.Position = to;
                return ValueTask.CompletedTask;
            },
            CanStand = (_, _) => true,
            ControlPvp = () => this._controlPvp,
            Shove = (who, to, walk) =>
            {
                this._shoves.Add((who, to, walk));
                return ValueTask.CompletedTask;
            },
            RandomNear = (who, _) => new Point((byte)(who.Position.X + 1), (byte)(who.Position.Y + 1)),
            Taunt = (monster, target) =>
            {
                this._taunts.Add((monster, target));
                return true;
            },
            Body = (_, number) => number == 999 ? null : new MonsterDefinition { Number = number },
            Summon = (owner, definition, kind, passive) =>
            {
                var (body, _, _) = Monster(at: owner.Position);
                this._summons[owner] = (body.Object, kind);
                this._summoned.Add((definition.Number, kind, passive));
                this._owners[(IAttacker)body.Object] = owner;
                return ValueTask.FromResult<IAttackable?>(body.Object);
            },
            Unsummon = owner =>
            {
                this._summons.Remove(owner);
                return ValueTask.CompletedTask;
            },
            SummonOf = owner => this._summons.TryGetValue(owner, out var current) ? current : (null, StarSmithEffectKind.None),
            OwnerOf = attacker => this._owners.GetValueOrDefault(attacker),
            DefinitionOf = killed => this._definitions.GetValueOrDefault(killed),
            After = (ms, action) => this._later.Add((ms, action)),
            Recall = player =>
            {
                this._recalls.Add(player);
                return ValueTask.CompletedTask;
            },
        };
    }

    /// <summary>
    /// The 31 constellations of 7b-3 are default recipes 200 + their catalogue number with the catalogue's shape; the
    /// categories and PvP rules are the contract's, the cosmetics and the new switches on or off as it says.
    /// </summary>
    [Test]
    public void TheDefaultsHoldTheSystemConstellations()
    {
        var defaults = StarSmithingConfiguration.DefaultRecipes();
        int[] numbers = [269, 270, 271, 273, 275, 278, 280, 291, 292, 293, 294, 295, 296, 297, 298, 299, 300, 301, 302, 303, 304, 306, 307, 308, 309, 316, 317, 318, 319, 320, 321];
        Assert.Multiple(() =>
        {
            Assert.That(defaults.Where(r => r.Effect is not null).Select(r => (int)r.Number), Is.SupersetOf(numbers));
            Assert.That(defaults, Has.Count.EqualTo(127));
            Assert.That(StarSmithConfigValidator.MaximumRecipes, Is.EqualTo(160));
            var reach = defaults.Single(r => r.Number == 269);
            Assert.That((reach.Name, reach.Effect!.Kind, reach.Effect.Value), Is.EqualTo(("Reach", StarSmithEffectKind.Reach, 2.0)));
            Assert.That((reach.Geometry!.Nodes, reach.Geometry.Turns, reach.Geometry.Lengths), Is.EqualTo((5, new List<double> { -30, -120, 150 }, new List<double> { 1, 1.5, 1.5, 0.5 })));
            var aurora = defaults.Single(r => r.Number == 321);
            Assert.That((aurora.Name, aurora.Effect!.Value), Is.EqualTo(("Aurora", 1.0)));
            Assert.That((aurora.Geometry!.Nodes, aurora.Geometry.Turns, aurora.Geometry.Lengths), Is.EqualTo((6, new List<double> { -90, 120, -30, 30 }, new List<double> { 1, 0.5, 1, 2, 2 })));
            Assert.That(defaults.Single(r => r.Number == 280).Name, Is.EqualTo("Mirror Image"));
            Assert.That(StarSmithConfigValidator.Validate(new StarSmithingConfiguration(), (_, _) => true), Is.Empty, "no two shapes match one drawing");

            Assert.That(StarSmithEffects.Definition(StarSmithEffectKind.MirrorImage).Category, Is.EqualTo(StarSmithEffectCategory.Summoning));
            Assert.That(StarSmithEffects.Definition(StarSmithEffectKind.Dominion).Category, Is.EqualTo(StarSmithEffectCategory.Control));
            Assert.That(StarSmithEffects.Definition(StarSmithEffectKind.Homeward).Category, Is.EqualTo(StarSmithEffectCategory.Movement));
            Assert.That((byte)StarSmithEffects.Definition(StarSmithEffectKind.Aurora).Category, Is.EqualTo(9));
            Assert.That(StarSmithEffects.Share(StarSmithEffectKind.Dominion, true), Is.Zero, "never on a player");
            Assert.That(StarSmithEffects.Share(StarSmithEffectKind.Snare, true), Is.EqualTo(1), "the same chance, a third of the time");
            Assert.That(StarSmithEffects.Definition(StarSmithEffectKind.Reach).Flat, Is.True);

            var switches = new StarSmithEffectSwitches();
            Assert.That((switches.Skills, switches.Movement, switches.Cosmetic, switches.Control, switches.Summoning, switches.ControlPvp), Is.EqualTo((true, true, true, false, false, false)));
        });
    }

    /// <summary>
    /// The switches JSON carries the cosmetic category and the control PvP flag both ways.
    /// </summary>
    [Test]
    public void TheSwitchesTravelAsJson()
    {
        var config = new StarSmithingConfiguration();
        config.EffectSwitches.ControlPvp = true;
        config.EffectSwitches.Cosmetic = false;
        var json = StarSmithConfigJson.Write(config).ToJsonString();
        Assert.That(json, Does.Contain("\"cosmetic\":false").And.Contain("\"controlPvp\":true"));
        var (_, _, switches, errors) = StarSmithConfigJson.Read("{\"effectSwitches\":{\"cosmetic\":false,\"controlPvp\":true,\"control\":true}}");
        Assert.Multiple(() =>
        {
            Assert.That(errors, Is.Empty);
            Assert.That((switches!.Cosmetic, switches.ControlPvp, switches.Control), Is.EqualTo((false, true, true)));
        });
    }

    /// <summary>
    /// Reach adds tiles to every skill's range, Trailblazer to a skill that moves the caster, Expanse grows an area
    /// skill's radius by a share; Volley adds projectiles; Lingering lengthens a buff the wearer casts.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task SkillShapeAsync()
    {
        await using var player = await PlayerAsync().ConfigureAwait(false);
        var bolt = new Skill { Number = 1, Range = 6, SkillType = SkillType.DirectHit };
        var dash = new Skill { Number = 2, Range = 3, SkillType = SkillType.DirectHit, MovesToTarget = true };
        var nova = new Skill { Number = 3, Range = 5, SkillType = SkillType.AreaSkillAutomaticHits };
        var cone = new Skill { Number = 4, Range = 6, SkillType = SkillType.AreaSkillExplicitHits, AreaSkillSettings = new AreaSkillSettings { EffectRange = 10 } };
        var buff = new Skill { Number = 5, SkillType = SkillType.Buff };
        Assert.That(StarSmithCombat.Shape(player, bolt, default), Is.EqualTo(default(EnhanceTreeReach)), "nothing worn");

        Wear(player, StarSmithEffectKind.Reach, 1.6f);
        Wear(player, StarSmithEffectKind.Trailblazer, 2.4f);
        Wear(player, StarSmithEffectKind.Expanse, 0.2f);
        Wear(player, StarSmithEffectKind.Volley, 1.2f);
        Wear(player, StarSmithEffectKind.Lingering, 0.25f);
        Assert.Multiple(() =>
        {
            Assert.That(StarSmithCombat.Shape(player, bolt, new EnhanceTreeReach(1, 0, 0)), Is.EqualTo(new EnhanceTreeReach(3, 0, 0)), "1.6 rounds to 2");
            Assert.That(StarSmithCombat.Shape(player, dash, default), Is.EqualTo(new EnhanceTreeReach(4, 0, 0)), "reach 2 and trailblazer 2");
            Assert.That(StarSmithCombat.Shape(player, nova, default), Is.EqualTo(new EnhanceTreeReach(2, 1, 0)), "20% of 5 tiles");
            Assert.That(StarSmithCombat.Shape(player, cone, default), Is.EqualTo(new EnhanceTreeReach(2, 2, 0)), "20% of an effect range of 10");
            Assert.That(StarSmithCombat.ExtraProjectiles(player), Is.EqualTo(1));
            Assert.That(StarSmithCombat.LingeringFactor(player, buff), Is.EqualTo(1.25f).Within(0.0001f));
            Assert.That(StarSmithCombat.LingeringFactor(player, bolt), Is.EqualTo(1f), "not a buff");
        });
    }

    /// <summary>
    /// Expanse grows a cone (a frustum skill) as it grows a circle: its distance and its end width each by
    /// round(value times x) tiles, the start width stays; the cone's lane filter and area query follow.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task ExpanseGrowsConesAsync()
    {
        await using var player = await PlayerAsync().ConfigureAwait(false);
        player.Position = new Point(100, 100);
        var settings = new AreaSkillSettings { UseFrustumFilter = true, FrustumStartWidth = 1, FrustumEndWidth = 4.5f, FrustumDistance = 7, ProjectileCount = 1 };
        var cone = new Skill { Number = 24, Range = 4, SkillType = SkillType.AreaSkillAutomaticHits, AreaSkillSettings = settings };
        var (ahead, _, _) = Monster(at: new Point(100, 108));
        var rotation = AreaSkillTargetSelector.ConvertAngleToRotation((float)player.Position.GetAngleDegreeTo(ahead.Object.Position));
        var bare = AreaSkillTargetSelector.GetLaneFilter(settings, player);
        Assert.Multiple(() =>
        {
            Assert.That(StarSmithCombat.ConeGrowth(player, settings), Is.EqualTo((0, 0)), "nothing worn");
            Assert.That((bare.StartWidth, bare.EndWidth, bare.Distance), Is.EqualTo((1f, 4.5f, 7f)));
            Assert.That(bare.IsTargetWithinBounds(player, ahead.Object, rotation), Is.False, "8 tiles ahead, a cone of 7");
        });

        Wear(player, StarSmithEffectKind.Expanse, 0.3f);
        var grown = AreaSkillTargetSelector.GetLaneFilter(settings, player);
        var reach = StarSmithCombat.Shape(player, cone, default);
        Assert.Multiple(() =>
        {
            Assert.That(StarSmithCombat.ConeGrowth(player, settings), Is.EqualTo((1, 2)), "end width 4.5 times 0.3 rounds to 1, distance 7 times 0.3 to 2");
            Assert.That((grown.StartWidth, grown.EndWidth, grown.Distance), Is.EqualTo((1f, 5.5f, 9f)));
            Assert.That(grown.IsTargetWithinBounds(player, ahead.Object, rotation), Is.True, "8 tiles ahead, a cone of 9");
            Assert.That(reach, Is.EqualTo(new EnhanceTreeReach(0, 2, 0)), "a cone's radius grows as its distance: 7 times 0.3 rounds to 2");
            Assert.That(AreaSkillTargetSelector.GetQueryCenterAndRange(player.Position, player.Position, cone, reach).Range, Is.GreaterThanOrEqualTo(9), "the query covers the grown cone");
            Assert.That(AreaSkillTargetSelector.GetLaneFilter(settings, player), Is.SameAs(grown), "cached per growth");
        });
    }

    /// <summary>
    /// Pull draws a monster hit by an area skill toward the wearer, not closer than a tile, once a second; never a boss,
    /// never a single-target hit.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task PullAsync()
    {
        await using var player = await PlayerAsync().ConfigureAwait(false);
        player.Position = new Point(100, 100);
        var (monster, _, _) = Monster(at: new Point(104, 100));
        var (boss, _, _) = Monster(at: new Point(100, 104), immune: true);
        var area = new SkillEntry { Skill = new Skill { Number = 9, SkillType = SkillType.AreaSkillAutomaticHits } };
        var single = new SkillEntry { Skill = new Skill { Number = 1, SkillType = SkillType.DirectHit } };
        Wear(player, StarSmithEffectKind.Pull, 1);

        await this._combat.AfterHitAsync(player, monster.Object, single, Hit(10)).ConfigureAwait(false);
        Assert.That(this._shoves, Is.Empty, "a single-target skill pulls nothing");
        await this._combat.AfterHitAsync(player, monster.Object, area, Hit(10)).ConfigureAwait(false);
        await this._combat.AfterHitAsync(player, monster.Object, area, Hit(10)).ConfigureAwait(false);
        await this._combat.AfterHitAsync(player, boss.Object, area, Hit(10)).ConfigureAwait(false);
        Assert.That(this._shoves.Select(s => (s.Who, s.To)), Is.EqualTo(new[] { ((IAttackable)monster.Object, new Point(103, 100)) }), "once a second, no boss");
        var pull = this._procs.Single(p => p.Kind == StarSmithEffectKind.Pull);
        Assert.That((pull.Value, pull.At), Is.EqualTo((1, new Point(103, 100))));

        var (close, _, _) = Monster(at: new Point(101, 100));
        await this._combat.AfterHitAsync(player, close.Object, area, Hit(10)).ConfigureAwait(false);
        Assert.That(this._shoves, Has.Count.EqualTo(1), "already beside the wearer");
    }

    /// <summary>
    /// Control rolls one effect a hit in the contract's order: Dominion charms (one monster at a time, ended by a timer),
    /// Dread makes the target flee, Snare roots, Lull puts it to sleep, Confusion moves it at random; never on a boss.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task ControlOnMonstersAsync()
    {
        await using var player = await PlayerAsync().ConfigureAwait(false);
        player.Position = new Point(100, 100);
        var (charmed, _, _) = Monster(at: new Point(102, 100));
        var (second, _, _) = Monster(at: new Point(103, 100));
        Wear(player, StarSmithEffectKind.Dominion, 0.03f);
        this._rolls.Enqueue(0.01);
        await this._combat.AfterHitAsync(player, charmed.Object, null, Hit(10)).ConfigureAwait(false);
        Assert.That(charmed.Object.Attributes[Stats.IsCharmed], Is.EqualTo(1f));
        Assert.That(charmed.Object.MagicEffectList.ContainsEffect(StarSmithCombat.CharmEffect), Is.True);
        this._rolls.Enqueue(0.01);
        await this._combat.AfterHitAsync(player, second.Object, null, Hit(10)).ConfigureAwait(false);
        Assert.That(second.Object.Attributes[Stats.IsCharmed], Is.Zero, "one charmed monster at a time");
        Assert.That(this._later.Single().Ms, Is.EqualTo(8000));
        await this._later.Single().Action().ConfigureAwait(false);
        Assert.That(this._procs.Where(p => p.Kind == StarSmithEffectKind.Dominion).Select(p => p.Count), Is.EqualTo(new byte[] { 0, 1 }), "charmed, ended");
        Wear(player, StarSmithEffectKind.Dominion, -0.03f);

        var (target, _, _) = Monster(at: new Point(102, 100));
        Wear(player, StarSmithEffectKind.Dread, 0.05f);
        this._rolls.Enqueue(0.01);
        await this._combat.AfterHitAsync(player, target.Object, null, Hit(10)).ConfigureAwait(false);
        Assert.That(target.Object.Attributes[Stats.IsStunned], Is.EqualTo(1f));
        Assert.That(this._shoves.Single(), Is.EqualTo(((IAttackable)target.Object, new Point(105, 100), true)), "3 tiles away, walking");
        Assert.That(this._procs.Last().DurationMs, Is.EqualTo(3000));
        Wear(player, StarSmithEffectKind.Dread, -0.05f);

        Wear(player, StarSmithEffectKind.Snare, 0.04f);
        Wear(player, StarSmithEffectKind.Lull, 0.04f);
        Wear(player, StarSmithEffectKind.Confusion, 0.03f);
        var (rooted, _, _) = Monster(at: new Point(102, 100));
        this._rolls.Enqueue(0.01);
        await this._combat.AfterHitAsync(player, rooted.Object, null, Hit(10)).ConfigureAwait(false);
        Assert.That((rooted.Object.Attributes[Stats.IsFrozen], rooted.Object.Attributes[Stats.IsAsleep]), Is.EqualTo((1f, 0f)), "one control a hit");

        var (asleep, _, _) = Monster(at: new Point(102, 100));
        this._rolls.Enqueue(0.5);
        this._rolls.Enqueue(0.01);
        await this._combat.AfterHitAsync(player, asleep.Object, null, Hit(10)).ConfigureAwait(false);
        Assert.That(asleep.Object.MagicEffectList.ContainsEffect(0x48), Is.True, "the client's own sleep");

        var (confused, _, _) = Monster(at: new Point(102, 100));
        this._rolls.Enqueue(0.5);
        this._rolls.Enqueue(0.5);
        this._rolls.Enqueue(0.01);
        await this._combat.AfterHitAsync(player, confused.Object, null, Hit(10)).ConfigureAwait(false);
        Assert.That(confused.Object.Attributes[Stats.IsStunned], Is.EqualTo(1f));
        Assert.That(this._shoves.Last(), Is.EqualTo(((IAttackable)confused.Object, new Point(103, 101), true)));
        Assert.That(this._procs.Last().Kind, Is.EqualTo(StarSmithEffectKind.Confusion));

        var (boss, _, _) = Monster(at: new Point(102, 100), immune: true);
        this._rolls.Enqueue(0.01);
        await this._combat.AfterHitAsync(player, boss.Object, null, Hit(10)).ConfigureAwait(false);
        Assert.That(boss.Object.MagicEffectList.GetActiveEffectsSnapshot(), Is.Empty);
    }

    /// <summary>
    /// Control on a player: none while the world keeps it off, a third of the duration where it allows it; Dominion
    /// never. Taunt makes a monster target the wearer.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task ControlOnPlayersAndTauntAsync()
    {
        await using var player = await PlayerAsync().ConfigureAwait(false);
        await using var victim = await PlayerAsync(player.GameContext).ConfigureAwait(false);
        Wear(player, StarSmithEffectKind.Dominion, 1);
        Wear(player, StarSmithEffectKind.Snare, 1);
        await this._combat.AfterHitAsync(player, victim, null, Hit(10)).ConfigureAwait(false);
        Assert.That(victim.Attributes![Stats.IsFrozen], Is.Zero, "the world keeps control off players");

        this._controlPvp = true;
        this._rolls.Enqueue(0.01);
        await this._combat.AfterHitAsync(player, victim, null, Hit(10)).ConfigureAwait(false);
        Assert.Multiple(() =>
        {
            Assert.That(victim.Attributes[Stats.IsCharmed], Is.Zero, "never charmed");
            Assert.That(victim.Attributes[Stats.IsFrozen], Is.EqualTo(1f));
            Assert.That(this._procs.Single().DurationMs, Is.EqualTo(500), "a third of 1.5 s");
        });

        Wear(player, StarSmithEffectKind.Dominion, -1);
        Wear(player, StarSmithEffectKind.Snare, -1);
        Wear(player, StarSmithEffectKind.Taunt, 0.5f);
        var (monster, _, _) = Monster();
        this._rolls.Enqueue(0.4);
        await this._combat.AfterHitAsync(player, monster.Object, null, Hit(10)).ConfigureAwait(false);
        this._rolls.Enqueue(0.6);
        await this._combat.AfterHitAsync(player, monster.Object, null, Hit(10)).ConfigureAwait(false);
        await this._combat.AfterHitAsync(player, victim, null, Hit(10)).ConfigureAwait(false);
        Assert.That(this._taunts, Is.EqualTo(new[] { ((IAttackable)monster.Object, (IAttackable)player) }));
    }

    /// <summary>
    /// A companion appears on the wearer's next hit while worn (passive for a Wisp), vanishes when its kind is no longer
    /// worn, never displaces a skill summon, and a Wolf hits for its share of the wearer's damage.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task CompanionsAsync()
    {
        await using var player = await PlayerAsync().ConfigureAwait(false);
        player.Attributes!.AddElement(new ConstantElement(100), Stats.MinimumPhysBaseDmg);
        player.Attributes.AddElement(new ConstantElement(300), Stats.MaximumPhysBaseDmg);
        var (monster, _, _) = Monster();
        Wear(player, StarSmithEffectKind.WolfSpirit, 0.15f);
        await this._combat.AfterHitAsync(player, monster.Object, null, Hit(10)).ConfigureAwait(false);
        Assert.That(this._summoned, Is.EqualTo(new[] { ((short)1, StarSmithEffectKind.WolfSpirit, false) }));
        var wolf = this._summons[player].Body!;
        Assert.That(this._procs.Single(p => p.Kind == StarSmithEffectKind.WolfSpirit).Target, Is.SameAs(wolf));
        await this._combat.AfterHitAsync(player, monster.Object, null, Hit(10)).ConfigureAwait(false);
        Assert.That(this._summoned, Has.Count.EqualTo(1), "already out");

        var bite = await this._combat.BeforeHitAsync((IAttacker)wolf, monster.Object, null, Hit(9999)).ConfigureAwait(false);
        Assert.That(bite.HealthDamage, Is.EqualTo(30u), "15% of a damage of 200");

        Wear(player, StarSmithEffectKind.WolfSpirit, -0.15f);
        Wear(player, StarSmithEffectKind.Wisp, 0.01f);
        await this._combat.AfterHitAsync(player, monster.Object, null, Hit(10)).ConfigureAwait(false);
        Assert.That(this._summoned.Last(), Is.EqualTo(((short)11, StarSmithEffectKind.Wisp, true)), "the wolf goes, a passive wisp comes");
        Assert.That(this._procs.Count(p => p.Kind == StarSmithEffectKind.WolfSpirit && p.Count == 1), Is.EqualTo(1), "the wolf vanished");

        player.Attributes[Stats.CurrentHealth] = 500;
        var heal = this._later.Last(l => l.Ms == 5000);
        await heal.Action().ConfigureAwait(false);
        Assert.That(player.Attributes[Stats.CurrentHealth], Is.EqualTo(510f), "1% of 1000 every 5 s");
        Assert.That(this._procs.Last().Count, Is.EqualTo(2));
        Assert.That(this._procs.Last().WearerOnly, Is.True);

        var (foreign, _, _) = Monster();
        this._summons[player] = (foreign.Object, StarSmithEffectKind.None);
        Wear(player, StarSmithEffectKind.Wisp, -0.01f);
        Wear(player, StarSmithEffectKind.EmberImp, 0.12f);
        await this._combat.AfterHitAsync(player, monster.Object, null, Hit(10)).ConfigureAwait(false);
        Assert.That(this._summons[player].Body, Is.SameAs(foreign.Object), "a skill summon stays");
    }

    /// <summary>
    /// The raven marks the nearest boss or elite; the wearer's damage to the mark rises.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task RavenMarksAsync()
    {
        await using var player = await PlayerAsync().ConfigureAwait(false);
        player.Position = new Point(100, 100);
        var (weak, _, _) = Monster(at: new Point(101, 100));
        var (far, _, _) = Monster(at: new Point(108, 100), immune: true);
        var (elite, _, _) = Monster(at: new Point(103, 100), immune: true);
        this._nearby = [weak.Object, far.Object, elite.Object];
        Wear(player, StarSmithEffectKind.Raven, 0.06f);
        await this._combat.AfterHitAsync(player, weak.Object, null, Hit(10)).ConfigureAwait(false);
        Assert.That(this._summoned.Single(), Is.EqualTo(((short)69, StarSmithEffectKind.Raven, true)));

        Assert.That((await this._combat.BeforeHitAsync(player, elite.Object, null, Hit(1000)).ConfigureAwait(false)).HealthDamage, Is.EqualTo(1060u));
        Assert.That((await this._combat.BeforeHitAsync(player, far.Object, null, Hit(1000)).ConfigureAwait(false)).HealthDamage, Is.EqualTo(1000u), "not the nearest");
        Assert.That(this._procs.Single(p => p.Kind == StarSmithEffectKind.Raven && p.Count == 2).Target, Is.SameAs(elite.Object));
    }

    /// <summary>
    /// Mirror Image puts a decoy down on a critical hit (90 s cooldown) and the monsters around target it; it vanishes
    /// after its time. Stone Guardian comes under 30% HP; Swarm and Wraith come on a kill.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task EventSummonsAsync()
    {
        await using var player = await PlayerAsync().ConfigureAwait(false);
        player.Attributes!.AddElement(new ConstantElement(100), Stats.MinimumPhysBaseDmg);
        player.Attributes.AddElement(new ConstantElement(300), Stats.MaximumPhysBaseDmg);
        var (monster, _, _) = Monster();
        this._nearby = [monster.Object];
        Wear(player, StarSmithEffectKind.MirrorImage, 4);
        await this._combat.AfterHitAsync(Attacker(monster), player, null, Hit(10, DamageAttributes.Critical)).ConfigureAwait(false);
        await this._combat.AfterHitAsync(Attacker(monster), player, null, Hit(10, DamageAttributes.Critical)).ConfigureAwait(false);
        Assert.That(this._summoned, Is.EqualTo(new[] { ((short)151, StarSmithEffectKind.MirrorImage, true) }), "cooldown 90 s");
        var decoy = this._summons[player].Body!;
        Assert.That(decoy.Attributes[Stats.IsStunned], Is.EqualTo(1f), "the decoy never acts");
        Assert.That(this._taunts.Single(), Is.EqualTo(((IAttackable)monster.Object, decoy)));
        var vanish = this._later.Single(l => l.Ms == 4000);
        await vanish.Action().ConfigureAwait(false);
        Assert.That(this._summons.ContainsKey(player), Is.False);
        Assert.That(this._procs.Where(p => p.Kind == StarSmithEffectKind.MirrorImage).Select(p => p.Count), Is.EqualTo(new byte[] { 0, 1 }));

        Wear(player, StarSmithEffectKind.StoneGuardian, 8);
        player.Attributes[Stats.CurrentHealth] = 250;
        await this._combat.AfterHitAsync(Attacker(monster), player, null, Hit(10)).ConfigureAwait(false);
        Assert.That(this._summoned.Last(), Is.EqualTo(((short)32, StarSmithEffectKind.StoneGuardian, false)));
        Assert.That(this._procs.Last(p => p.Kind == StarSmithEffectKind.StoneGuardian).DurationMs, Is.EqualTo(8000));

        Wear(player, StarSmithEffectKind.Swarm, 3);
        var (killed, _, _) = Monster(at: new Point(10, 10));
        await this._combat.OnKilledAsync(killed.Object, player).ConfigureAwait(false);
        Assert.That(this._summoned.Last(), Is.EqualTo(((short)419, StarSmithEffectKind.Swarm, false)), "replaces the golem");
        var swarm = (IAttacker)this._summons[player].Body!;
        var (bitten, _, _) = Monster(at: new Point(50, 50));
        var (beside, _, besideDamage) = Monster(at: new Point(51, 50));
        var (third, _, thirdDamage) = Monster(at: new Point(50, 51));
        var (away, _, awayDamage) = Monster(at: new Point(55, 50));
        this._nearby = [bitten.Object, beside.Object, third.Object, away.Object];
        var bite = await this._combat.BeforeHitAsync(swarm, bitten.Object, null, Hit(9999)).ConfigureAwait(false);
        Assert.That(bite.HealthDamage, Is.EqualTo(20u), "10% of 200");
        await this._combat.AfterHitAsync(swarm, bitten.Object, null, bite).ConfigureAwait(false);
        Assert.That((besideDamage.Sum(), thirdDamage.Sum(), awayDamage.Sum()), Is.EqualTo((20L, 20L, 0L)), "up to 3 foes in all");

        Wear(player, StarSmithEffectKind.Swarm, -3);
        Wear(player, StarSmithEffectKind.Wraith, 6);
        var (boss, _, _) = Monster(at: new Point(10, 10), immune: true);
        this._definitions[boss.Object] = new MonsterDefinition { Number = 8 };
        await this._combat.OnKilledAsync(boss.Object, player).ConfigureAwait(false);
        Assert.That(this._summoned.Last().Kind, Is.EqualTo(StarSmithEffectKind.Swarm), "a boss never rises");
        var (risen, _, _) = Monster(at: new Point(10, 10));
        this._definitions[risen.Object] = new MonsterDefinition { Number = 7 };
        await this._combat.OnKilledAsync(risen.Object, player).ConfigureAwait(false);
        Assert.That(this._summoned.Last(), Is.EqualTo(((short)7, StarSmithEffectKind.Wraith, false)));
        Assert.That(this._procs.Last(p => p.Kind == StarSmithEffectKind.Wraith).Value, Is.EqualTo(7));
    }

    /// <summary>
    /// Homeward: a killing blow sends the wearer home with 10% HP by its chance, once an hour.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task HomewardAsync()
    {
        await using var player = await PlayerAsync().ConfigureAwait(false);
        var (monster, _, _) = Monster();
        Wear(player, StarSmithEffectKind.Homeward, 0.2f);
        player.Attributes![Stats.CurrentHealth] = 0;
        this._rolls.Enqueue(0.5);
        Assert.That(await this._combat.TrySaveFromDeathAsync(player, Attacker(monster)).ConfigureAwait(false), Is.False, "missed the roll");
        this._rolls.Enqueue(0.1);
        Assert.That(await this._combat.TrySaveFromDeathAsync(player, Attacker(monster)).ConfigureAwait(false), Is.True);
        Assert.That((player.Attributes[Stats.CurrentHealth], this._recalls.Count), Is.EqualTo((100f, 1)));
        player.Attributes[Stats.CurrentHealth] = 0;
        this._now += 3_599_000;
        this._rolls.Enqueue(0.1);
        Assert.That(await this._combat.TrySaveFromDeathAsync(player, Attacker(monster)).ConfigureAwait(false), Is.False, "once an hour");
        this._now += 1000;
        this._rolls.Enqueue(0.1);
        Assert.That(await this._combat.TrySaveFromDeathAsync(player, Attacker(monster)).ConfigureAwait(false), Is.True);
        Assert.That(this._procs.Count(p => p.Kind == StarSmithEffectKind.Homeward), Is.EqualTo(2));
    }

    /// <summary>
    /// Waterstride multiplies the underwater speed; Phantom Steed counts only with a mount; the cosmetics feed nothing
    /// and need no hook; Skystep and Focus are worn values the client reads.
    /// </summary>
    /// <returns>The task.</returns>
    [Test]
    public async Task MovementAndCosmeticsAsync()
    {
        await using var player = await PlayerAsync().ConfigureAwait(false);
        Assert.Multiple(() =>
        {
            Assert.That(StarSmithEffects.TargetsOf(StarSmithEffectKind.Waterstride, false).Single().Target, Is.SameAs(Stats.MovementSpeedUnderwater));
            Assert.That(StarSmithEffects.TargetsOf(StarSmithEffectKind.Aurora, false), Is.Empty);
            Assert.That(StarSmithEffects.IsEventKind(StarSmithEffectKind.Aurora), Is.False);
            Assert.That(StarSmithEffects.IsEventKind(StarSmithEffectKind.Skystep), Is.True);
            Assert.That(StarSmithEffects.IsEventKind(StarSmithEffectKind.Focus), Is.True);
        });

        Wear(player, StarSmithEffectKind.PhantomSteed, 0.1f);
        Assert.That(StarSmithCombat.MountedSpeedFactor(player), Is.EqualTo(1.0), "no mount");
        var uniria = new MUnique.OpenMU.Persistence.BasicModel.Item
        {
            Definition = new MUnique.OpenMU.Persistence.BasicModel.ItemDefinition { Group = 13, Number = 2, Width = 1, Height = 1 },
            Durability = 255,
        };
        await player.Inventory!.AddItemAsync(MUnique.OpenMU.DataModel.InventoryConstants.PetSlot, uniria).ConfigureAwait(false);
        Assert.That(StarSmithCombat.MountedSpeedFactor(player), Is.EqualTo(1.1).Within(0.0001));
    }

    private static IAttacker Attacker(Mock<IAttackable> monster) => (IAttacker)monster.Object;

    private static HitInfo Hit(uint damage, DamageAttributes attributes = DamageAttributes.Undefined) => new(damage, 0, attributes);

    private static void Wear(IAttackable wearer, StarSmithEffectKind kind, float value)
        => wearer.Attributes.AddElement(new ConstantElement(value), StarSmithEffects.Worn(kind, false));

    private static async ValueTask<Player> PlayerAsync(IGameContext? context = null)
    {
        var player = context is null ? await PlayerTestHelper.CreatePlayerAsync().ConfigureAwait(false) : await PlayerTestHelper.CreatePlayerAsync(context).ConfigureAwait(false);
        player.Attributes!.AddElement(new ConstantElement(1000 - player.Attributes[Stats.MaximumHealth]), Stats.MaximumHealth);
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
        return (mock, attributes, damage);
    }
}
