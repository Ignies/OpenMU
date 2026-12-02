// <copyright file="StarSmithCombat.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

using System.Runtime.CompilerServices;
using System.Threading;
using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.EnhanceTree;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.GameLogic.Views.StarSmithing;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// The effects on a hit or an event (Readme.md "PR 7b-2 contract"), one engine per world. The hooks read the wearer's
/// worn values, which the pools of PR 7b-1 cap and switch; the state of a wearer (cooldowns, stacks, windows) lives
/// here, gone with the object.
/// </summary>
public sealed partial class StarSmithCombat
{
    /// <summary>Star Smithing's own timed effects, past the numbers the client knows (MagicEffectsList keeps them unseen).</summary>
    public const short HasteEffect = 500;

    /// <summary>The effect of Veil.</summary>
    public const short VeilEffect = 501;

    private const short BurnEffect = 0x4B;
    private const short VenomEffect = 0x37;
    private const short SlowEffect = 0x38;
    private const short FreezeEffect = 0x39;
    private const short WoundEffect = 0x4A;
    private const short SunderEffect = 0x4D;

    /// <summary>Set while proc damage is dealt: a kill by it starts no kill effect.</summary>
    private static readonly AsyncLocal<bool> InProc = new();

    /// <summary>The jewels of the usual mixes (group, number): Chaos, Bless, Soul, Life, Creation, Guardian, Harmony.</summary>
    private static readonly (byte Group, short Number)[] Jewels = [(12, 15), (14, 13), (14, 14), (14, 16), (14, 22), (14, 31), (14, 42)];

    /// <summary>The kinds that void a hit, in the order they roll.</summary>
    private static readonly StarSmithEffectKind[] BlockKinds = [StarSmithEffectKind.Ward, StarSmithEffectKind.Evasion];

    private readonly ConditionalWeakTable<IAttackable, State> _states = new();

    /// <summary>Gets or sets the dice: a value in [0, 1).</summary>
    internal Func<double> Roll { get; set; } = Rand.NextDouble;

    /// <summary>Gets or sets the clock, ms.</summary>
    internal Func<long> Clock { get; set; } = () => Environment.TickCount64;

    /// <summary>Gets or sets the attackables within a range (tiles) of an object.</summary>
    internal Func<IAttackable, int, IEnumerable<IAttackable>> Nearby { get; set; } = (center, range) => center.CurrentMap?.GetAttackablesInRange(center.Position, range) ?? [];

    /// <summary>Gets or sets how a proc reaches the clients.</summary>
    internal Func<StarSmithProc, ValueTask> Send { get; set; } = SendToViewsAsync;

    /// <summary>Gets or sets how a player is moved (Blink).</summary>
    internal Func<Player, Point, ValueTask> MoveTo { get; set; } = (player, to) => player.MoveAsync(to);

    /// <summary>Gets or sets whether an object may stand on a point.</summary>
    internal Func<IAttackable, Point, bool> CanStand { get; set; } = (wearer, to) => wearer.CurrentMap?.Terrain is { } terrain && terrain.WalkMap[to.X, to.Y] && !terrain.SafezoneMap[to.X, to.Y];

    /// <summary>
    /// The engine of a world, null while Star Smithing is off.
    /// </summary>
    /// <param name="gameContext">The game context.</param>
    /// <returns>The engine.</returns>
    public static StarSmithCombat? Of(IGameContext gameContext) => gameContext.FeaturePlugIns.GetPlugIn<StarSmithingFeaturePlugIn>()?.Combat;

    /// <summary>
    /// The worn value of an event kind.
    /// </summary>
    /// <param name="wearer">The wearer.</param>
    /// <param name="kind">The kind.</param>
    /// <param name="pvp">Whether the other side is a player.</param>
    /// <returns>The value.</returns>
    public static float Worn(IAttacker? wearer, StarSmithEffectKind kind, bool pvp)
        => wearer?.Attributes is { } attributes ? Math.Max(0, attributes[StarSmithEffects.Worn(kind, pvp)]) : 0;

    /// <summary>
    /// Whether a target is a boss or an elite monster: immune to debuffs, or so named.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <returns>True for a boss or elite.</returns>
    public static bool IsBossOrElite(IAttackable target)
        => target is not Player
           && (target.Attributes[Stats.IsImmuneToDebuffs] > 0
               || (target is NonPlayerCharacter { Definition.Designation.ValueInNeutralLanguage: { } name }
                   && (name.Contains("Elite", StringComparison.OrdinalIgnoreCase) || name.Contains("Boss", StringComparison.OrdinalIgnoreCase))));

    /// <summary>
    /// Whether an item is a jewel (Lucky Strike).
    /// </summary>
    /// <param name="item">The item.</param>
    /// <returns>True for a jewel.</returns>
    public static bool IsJewel(Item item) => item.Definition is { } definition && Jewels.Contains((definition.Group, definition.Number));

    /// <summary>
    /// The Ruud a player finds, raised by Ruud.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="amount">The amount.</param>
    /// <returns>The raised amount.</returns>
    public static int RuudFound(Player player, int amount)
        => amount <= 0 ? amount : (int)Math.Min(int.MaxValue, Math.Floor(amount * (1 + (double)Worn(player, StarSmithEffectKind.Ruud, false)) + 1e-6));

    /// <summary>
    /// Scales or voids a hit before it lands: Ward, Evasion, Last Stand and Stoneskin of a hit player; Executioner,
    /// Giantslayer, Momentum, the cast bonus and Rally of an attacking one.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="defender">The defender.</param>
    /// <param name="skill">The skill, or null.</param>
    /// <param name="hit">The hit.</param>
    /// <returns>The hit to land.</returns>
    public async ValueTask<HitInfo> BeforeHitAsync(IAttacker attacker, IAttackable defender, SkillEntry? skill, HitInfo hit)
    {
        if (hit.TotalDamage == 0)
        {
            return hit;
        }

        if (this.SummonHit(attacker, hit) is { } bite)
        {
            return bite;
        }

        var now = this.Clock();
        var factor = 1.0;
        if (defender is Player wearer && !ReferenceEquals(attacker, wearer))
        {
            var pvp = IsPlayer(attacker);
            foreach (var kind in BlockKinds)
            {
                var chance = Worn(wearer, kind, pvp);
                if (chance > 0 && this.Roll() < chance)
                {
                    await this.Send(new StarSmithProc(kind, wearer, attacker as IIdentifiable, (int)hit.TotalDamage, 0, wearer.Position, 0)).ConfigureAwait(false);
                    return hit with { HealthDamage = 0, ShieldDamage = 0 };
                }
            }

            var state = this.StateOf(wearer);
            if (state.LastStandUntil > now)
            {
                factor *= 1 - Worn(wearer, StarSmithEffectKind.LastStand, pvp);
            }

            var stone = Worn(wearer, StarSmithEffectKind.Stoneskin, pvp);
            if (stone > 0 && now - state.StillSince >= 2000)
            {
                factor *= 1 - stone;
                if (!state.StoneskinShown)
                {
                    state.StoneskinShown = true;
                    await this.Send(new StarSmithProc(StarSmithEffectKind.Stoneskin, wearer, attacker as IIdentifiable, Percent(stone), 0, wearer.Position, 0)).ConfigureAwait(false);
                }
            }
        }

        if (attacker is Player smith && !ReferenceEquals(smith, defender))
        {
            var pvp = defender is Player;
            var state = this.StateOf(smith);
            var bonus = 1.0;
            var executioner = Worn(smith, StarSmithEffectKind.Executioner, pvp);
            if (executioner > 0 && HealthShare(defender) < 0.3)
            {
                bonus *= 1 + executioner;
                await this.Send(new StarSmithProc(StarSmithEffectKind.Executioner, smith, defender, (int)(hit.TotalDamage * executioner), 0, defender.Position, 0)).ConfigureAwait(false);
            }

            var giantslayer = Worn(smith, StarSmithEffectKind.Giantslayer, false);
            if (giantslayer > 0 && IsBossOrElite(defender))
            {
                bonus *= 1 + giantslayer;
                await this.Send(new StarSmithProc(StarSmithEffectKind.Giantslayer, smith, defender, (int)(hit.TotalDamage * giantslayer), 0, defender.Position, 0)).ConfigureAwait(false);
            }

            var momentum = Worn(smith, StarSmithEffectKind.Momentum, pvp);
            if (momentum > 0)
            {
                state.Momentum = now - state.LastHitAt <= 2000 ? Math.Min(5, state.Momentum + 1) : 0;
                state.LastHitAt = now;
                if (state.Momentum > 0)
                {
                    bonus *= 1 + (state.Momentum * momentum);
                    await this.Send(new StarSmithProc(StarSmithEffectKind.Momentum, smith, null, Percent(state.Momentum * momentum), (byte)state.Momentum, smith.Position, 2000)).ConfigureAwait(false);
                }
            }

            if (skill is not null && state.CastBonusUntil >= now)
            {
                bonus *= 1 + (pvp ? state.CastBonusPvp : state.CastBonusPve);
            }

            if (state.RallyUntil >= now)
            {
                bonus *= 1 + (pvp ? state.RallyPvp : state.RallyPve);
            }

            bonus *= 1 + await this.RavenBonusAsync(smith, defender).ConfigureAwait(false);

            factor *= bonus;
        }

        return factor == 1 ? hit : hit with { HealthDamage = Scale(hit.HealthDamage, factor), ShieldDamage = Scale(hit.ShieldDamage, factor) };
    }

    /// <summary>
    /// The events of a hit that landed: the attacking wearer's procs, the hit wearer's defence events.
    /// </summary>
    /// <param name="attacker">The attacker.</param>
    /// <param name="defender">The defender.</param>
    /// <param name="skill">The skill, or null.</param>
    /// <param name="hit">The hit.</param>
    /// <returns>The task.</returns>
    public async ValueTask AfterHitAsync(IAttacker attacker, IAttackable defender, SkillEntry? skill, HitInfo hit)
    {
        if (hit.TotalDamage == 0 || ReferenceEquals(attacker, defender))
        {
            return;
        }

        if (attacker is Player smith)
        {
            await this.OffenceAsync(smith, defender, skill, hit).ConfigureAwait(false);
            await this.PullAsync(smith, defender, skill).ConfigureAwait(false);
            await this.ControlAsync(smith, defender).ConfigureAwait(false);
            await this.EnsureCompanionAsync(smith).ConfigureAwait(false);
        }
        else
        {
            await this.SwarmSplashAsync(attacker, defender, hit).ConfigureAwait(false);
        }

        if (defender is Player wearer)
        {
            await this.DefenceAsync(attacker, wearer, hit).ConfigureAwait(false);
            if (wearer.IsAlive)
            {
                await this.SummonDefenceAsync(wearer, hit).ConfigureAwait(false);
                await this.EnsureCompanionAsync(wearer).ConfigureAwait(false);
            }
        }
    }

    /// <summary>
    /// Phoenix keeps a player alive whose health fell under 1, once per 10 minutes; else Homeward may send the player
    /// home, once an hour.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <param name="attacker">The attacker.</param>
    /// <returns>True when saved.</returns>
    public async ValueTask<bool> TrySaveFromDeathAsync(Player player, IAttacker? attacker)
        => await this.PhoenixAsync(player, attacker).ConfigureAwait(false) || await this.HomewardAsync(player).ConfigureAwait(false);

    /// <summary>
    /// Cleanse, Unshaken and Retribution on an effect put on a player.
    /// </summary>
    /// <param name="owner">The player.</param>
    /// <param name="effect">The effect.</param>
    /// <returns>False when the effect ends at once.</returns>
    public async ValueTask<bool> OnEffectAddingAsync(Player owner, MagicEffect effect)
    {
        if (!IsDebuff(effect))
        {
            return true;
        }

        var state = this.StateOf(owner);
        var now = this.Clock();
        var source = now - state.LastAttackedAt <= 2000 && state.LastAttacker is { } last && last.TryGetTarget(out var target) ? target : null;
        var pvp = source is Player;
        var cleanse = Worn(owner, StarSmithEffectKind.Cleanse, pvp);
        if (cleanse > 0 && this.Roll() < cleanse)
        {
            await this.Send(new StarSmithProc(StarSmithEffectKind.Cleanse, owner, null, effect.Id, 0, owner.Position, 0)).ConfigureAwait(false);
            return false;
        }

        var unshaken = Worn(owner, StarSmithEffectKind.Unshaken, pvp);
        if (unshaken > 0 && IsControl(effect))
        {
            var before = effect.Duration;
            effect.Duration = TimeSpan.FromMilliseconds(Math.Round(before.TotalMilliseconds * (1 - unshaken)));
            effect.ResetTimer();
            await this.Send(new StarSmithProc(StarSmithEffectKind.Unshaken, owner, null, (int)(before - effect.Duration).TotalMilliseconds, 0, owner.Position, (int)effect.Duration.TotalMilliseconds)).ConfigureAwait(false);
        }

        var retribution = Worn(owner, StarSmithEffectKind.Retribution, pvp);
        if (retribution > 0 && source is { IsAlive: true } stunner && effect.PowerUpElements.Any(p => p.Target == Stats.IsStunned) && owner.Attributes is { } attributes)
        {
            var damage = (uint)(attributes[Stats.MaximumHealth] * retribution);
            await this.DealAsync(owner, stunner, damage).ConfigureAwait(false);
            await this.Send(new StarSmithProc(StarSmithEffectKind.Retribution, owner, stunner, (int)damage, 0, stunner.Position, 0)).ConfigureAwait(false);
        }

        return true;
    }

    /// <summary>
    /// Time Slip, Overcharge and Overflow on a skill cast.
    /// </summary>
    /// <param name="caster">The caster.</param>
    /// <param name="skill">The skill.</param>
    /// <param name="manaWasFull">Whether the mana was full before the cost.</param>
    /// <returns>The task.</returns>
    public async ValueTask OnSkillCastAsync(Player caster, Skill skill, bool manaWasFull)
    {
        var state = this.StateOf(caster);
        var now = this.Clock();
        double pve = 0, pvp = 0;
        var overcharge = Worn(caster, StarSmithEffectKind.Overcharge, false);
        if (overcharge > 0 && now - state.LastCastAt >= 5000)
        {
            pve += overcharge;
            pvp += Worn(caster, StarSmithEffectKind.Overcharge, true);
            await this.Send(new StarSmithProc(StarSmithEffectKind.Overcharge, caster, null, Percent(overcharge), 0, caster.Position, 1000)).ConfigureAwait(false);
        }

        if (state.OverflowArmed)
        {
            state.OverflowArmed = false;
            var overflow = Worn(caster, StarSmithEffectKind.Overflow, false);
            if (overflow > 0)
            {
                pve += overflow;
                pvp += Worn(caster, StarSmithEffectKind.Overflow, true);
                await this.Send(new StarSmithProc(StarSmithEffectKind.Overflow, caster, null, Percent(overflow), 1, caster.Position, 1000)).ConfigureAwait(false);
            }
        }
        else if (manaWasFull && Worn(caster, StarSmithEffectKind.Overflow, false) is > 0 and var armed)
        {
            state.OverflowArmed = true;
            await this.Send(new StarSmithProc(StarSmithEffectKind.Overflow, caster, null, Percent(armed), 0, caster.Position, 0)).ConfigureAwait(false);
        }

        state.LastCastAt = now;
        state.CastBonusPve = pve;
        state.CastBonusPvp = pvp;
        state.CastBonusUntil = pve > 0 ? now + 1000 : long.MinValue;

        var timeSlip = Worn(caster, StarSmithEffectKind.TimeSlip, false);
        if (timeSlip > 0 && this.Roll() < timeSlip)
        {
            await this.Send(new StarSmithProc(StarSmithEffectKind.TimeSlip, caster, null, skill.Number, 0, caster.Position, 0)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Lightning Call, Haste and Second Wind of the killer, Rally of a dead player's party.
    /// </summary>
    /// <param name="killed">The killed one.</param>
    /// <param name="killer">The killer.</param>
    /// <returns>The task.</returns>
    public async ValueTask OnKilledAsync(IAttackable killed, IAttacker? killer)
    {
        if (InProc.Value)
        {
            return;
        }

        if (killer is Player smith && !ReferenceEquals(smith, killed) && smith.Attributes is { } attributes)
        {
            var bolts = (int)Math.Round(Worn(smith, StarSmithEffectKind.LightningCall, false), MidpointRounding.AwayFromZero);
            if (bolts > 0 && killed.LastDeath is { } death && death.FinalHit.TotalDamage is > 0 and var damage)
            {
                var foes = this.Foes(smith, killed, 4, bolts, except: killed);
                foreach (var foe in foes)
                {
                    await this.DealAsync(smith, foe, damage).ConfigureAwait(false);
                    await this.Send(new StarSmithProc(StarSmithEffectKind.LightningCall, smith, foe, (int)damage, (byte)foes.Count, foe.Position, 0)).ConfigureAwait(false);
                }
            }

            var haste = Worn(smith, StarSmithEffectKind.Haste, false);
            if (haste > 0)
            {
                var speed = new ConstantElement(1 + haste, AggregateType.Multiplicate);
                await AddEffectAsync(smith, new MagicEffect(TimeSpan.FromSeconds(4), Definition(smith, HasteEffect), new(speed, Stats.MovementSpeedFactor), new(speed, Stats.AttackSpeed), new(speed, Stats.MagicSpeed))).ConfigureAwait(false);
                await this.Send(new StarSmithProc(StarSmithEffectKind.Haste, smith, null, Percent(haste), 0, smith.Position, 4000)).ConfigureAwait(false);
            }

            var secondWind = Worn(smith, StarSmithEffectKind.SecondWind, false);
            if (secondWind > 0)
            {
                var healed = Heal(attributes, Stats.CurrentHealth, Stats.MaximumHealth, attributes[Stats.MaximumHealth] * secondWind);
                await this.Send(new StarSmithProc(StarSmithEffectKind.SecondWind, smith, null, healed, 0, smith.Position, 0)).ConfigureAwait(false);
            }

            await this.KillSummonsAsync(smith, killed).ConfigureAwait(false);
        }

        if (killed is Player { Party: { } party } fallen)
        {
            await this.RallyAsync(fallen, party).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Notes a move of a player (Stoneskin's stillness).
    /// </summary>
    /// <param name="moved">The object.</param>
    public void Moved(IAttackable moved)
    {
        if (moved is Player player)
        {
            var state = this.StateOf(player);
            state.StillSince = this.Clock();
            state.StoneskinShown = false;
        }
    }

    /// <summary>
    /// Rolls Lucky Strike for a kill.
    /// </summary>
    /// <param name="killer">The killer.</param>
    /// <returns>True when the drop rolls again.</returns>
    public bool RollsLuckyStrike(Player killer)
        => Worn(killer, StarSmithEffectKind.LuckyStrike, false) is > 0 and var chance && this.Roll() < chance;

    /// <summary>
    /// Shows a Lucky Strike.
    /// </summary>
    /// <param name="killer">The killer.</param>
    /// <param name="killed">The killed monster.</param>
    /// <param name="jewels">The jewels dropped.</param>
    /// <param name="at">The drop point.</param>
    /// <returns>The task.</returns>
    public ValueTask LuckyStrikeAsync(Player killer, IAttackable killed, int jewels, Point at)
        => this.Send(new StarSmithProc(StarSmithEffectKind.LuckyStrike, killer, killed, jewels, 0, at, 0));

    private static bool IsPlayer(IAttacker? attacker) => attacker is Player or IPlayerSurrogate;

    private static double HealthShare(IAttackable target)
        => target.Attributes[Stats.MaximumHealth] is > 0 and var maximum ? target.Attributes[Stats.CurrentHealth] / maximum : 1;

    private static uint Scale(uint damage, double factor) => (uint)Math.Max(0, Math.Round(damage * factor));

    /// <summary>A factor as a percent x100 (0.2 = 2000), as EE AB carries it.</summary>
    private static int Percent(double factor) => (int)Math.Round(factor * 10_000, MidpointRounding.AwayFromZero);

    private static int Heal(IAttributeSystem attributes, AttributeDefinition current, AttributeDefinition maximum, double amount)
    {
        var before = attributes[current];
        attributes[current] = (float)Math.Min(attributes[maximum], before + Math.Floor(amount));
        return (int)(attributes[current] - before);
    }

    /// <summary>
    /// A debuff: a timed state a foe puts on (stun, freeze, sleep, slow, poison, bleeding, a lowered defence or damage).
    /// </summary>
    private static bool IsDebuff(MagicEffect effect)
        => effect is PoisonMagicEffect or BleedingMagicEffect or EnhanceTreeDebuffEffect or StarSmithDotEffect
           || IsControl(effect)
           || effect.PowerUpElements.Any(p => p.Target == Stats.IsPoisoned || p.Target == Stats.IsBleeding
                                              || p.Target == Stats.InnovationDefDecrement || p.Target == Stats.WeaknessPhysDmgDecrement);

    /// <summary>
    /// A stun, freeze, sleep or slow (Unshaken).
    /// </summary>
    private static bool IsControl(MagicEffect effect)
        => effect.PowerUpElements.Any(p => p.Target == Stats.IsStunned || p.Target == Stats.IsFrozen || p.Target == Stats.IsAsleep || p.Target == Stats.IsIced
                                           || (p.Target == Stats.MovementSpeedFactor && p.Element.AggregateType == AggregateType.Multiplicate && p.Element.Value < 1));

    private static MagicEffectDefinition Definition(Player wearer, short number)
        => wearer.GameContext.Configuration.MagicEffects?.FirstOrDefault(e => e.Number == number) ?? EnhanceTreeDebuffs.GetEffectDefinition(number);

    /// <summary>
    /// Puts a timed effect on an object, replacing its own of the same number.
    /// </summary>
    private static async ValueTask AddEffectAsync(IAttackable target, MagicEffect effect)
    {
        if (target.MagicEffectList.TryGetEffect(effect.Id, out var old))
        {
            await old.DisposeAsync().ConfigureAwait(false);
        }

        await target.MagicEffectList.AddEffectAsync(effect).ConfigureAwait(false);
    }

    private static async ValueTask SendToViewsAsync(StarSmithProc proc)
    {
        if (proc.Source is not Player wearer)
        {
            return;
        }

        if (proc.WearerOnly)
        {
            await wearer.InvokeViewPlugInAsync<IStarSmithingViewPlugIn>(p => p.SendEffectProcAsync(proc)).ConfigureAwait(false);
        }
        else
        {
            await wearer.ForEachWorldObserverAsync<IStarSmithingViewPlugIn>(p => p.SendEffectProcAsync(proc), true).ConfigureAwait(false);
        }
    }

    private State StateOf(IAttackable wearer) => this._states.GetValue(wearer, static _ => new State());

    private async ValueTask<bool> PhoenixAsync(Player player, IAttacker? attacker)
    {
        var share = Worn(player, StarSmithEffectKind.Phoenix, IsPlayer(attacker));
        var state = this.StateOf(player);
        var now = this.Clock();
        if (share <= 0 || now < state.PhoenixReadyAt || player.Attributes is not { } attributes)
        {
            return false;
        }

        state.PhoenixReadyAt = now + 600_000;
        var health = Math.Max(1, (int)(attributes[Stats.MaximumHealth] * share));
        attributes[Stats.CurrentHealth] = health;
        await this.Send(new StarSmithProc(StarSmithEffectKind.Phoenix, player, attacker as IIdentifiable, health, 0, player.Position, 0)).ConfigureAwait(false);
        return true;
    }

    private async ValueTask OffenceAsync(Player smith, IAttackable target, SkillEntry? skill, HitInfo hit)
    {
        var pvp = target is Player;
        var damage = hit.TotalDamage;
        if (smith.Attributes is { } attributes)
        {
            if (Worn(smith, StarSmithEffectKind.Vampire, pvp) is > 0 and var vampire
                && Heal(attributes, Stats.CurrentHealth, Stats.MaximumHealth, damage * vampire) is > 0 and var healed)
            {
                await this.Send(new StarSmithProc(StarSmithEffectKind.Vampire, smith, null, healed, 0, smith.Position, 0)).ConfigureAwait(false);
            }

            if (Worn(smith, StarSmithEffectKind.ManaThief, pvp) is > 0 and var thief
                && Heal(attributes, Stats.CurrentMana, Stats.MaximumMana, damage * thief) is > 0 and var mana)
            {
                await this.Send(new StarSmithProc(StarSmithEffectKind.ManaThief, smith, null, mana, 0, smith.Position, 0)).ConfigureAwait(false);
            }
        }

        if (target.IsAlive && !target.MagicEffectList.IsImmune)
        {
            await this.DebuffAsync(smith, target, pvp, damage).ConfigureAwait(false);
        }

        if (Worn(smith, StarSmithEffectKind.Thunderclap, pvp) is > 0 and var thunder && this.Roll() < thunder)
        {
            var foes = this.Foes(smith, target, 3, 2, except: target);
            foreach (var foe in foes)
            {
                await this.DealAsync(smith, foe, damage / 2).ConfigureAwait(false);
                await this.Send(new StarSmithProc(StarSmithEffectKind.Thunderclap, smith, foe, (int)(damage / 2), (byte)foes.Count, foe.Position, 0)).ConfigureAwait(false);
            }
        }

        if ((hit.Attributes & (DamageAttributes.Critical | DamageAttributes.Excellent)) != 0
            && Worn(smith, StarSmithEffectKind.Meteor, pvp) is > 0 and var meteor && this.Roll() < meteor && target.IsAlive)
        {
            var extra = (uint)(damage * 1.5);
            await this.DealAsync(smith, target, extra).ConfigureAwait(false);
            await this.Send(new StarSmithProc(StarSmithEffectKind.Meteor, smith, target, (int)extra, 0, target.Position, 0)).ConfigureAwait(false);
        }

        if (skill?.Skill is not { } used)
        {
            return;
        }

        if (Worn(smith, StarSmithEffectKind.Echo, pvp) is > 0 and var echo && this.Roll() < echo && target.IsAlive)
        {
            await this.DealAsync(smith, target, damage).ConfigureAwait(false);
            await this.Send(new StarSmithProc(StarSmithEffectKind.Echo, smith, target, (int)damage, 0, target.Position, 0)).ConfigureAwait(false);
        }

        if (used.Target == SkillTarget.Explicit && Worn(smith, StarSmithEffectKind.Splinter, pvp) is > 0 and var splinter)
        {
            var share = (uint)(damage * splinter);
            var foes = this.Foes(smith, target, 1, int.MaxValue, except: target);
            foreach (var foe in foes)
            {
                await this.DealAsync(smith, foe, share).ConfigureAwait(false);
                await this.Send(new StarSmithProc(StarSmithEffectKind.Splinter, smith, foe, (int)share, (byte)Math.Min(foes.Count, byte.MaxValue), foe.Position, 0)).ConfigureAwait(false);
            }
        }
    }

    private async ValueTask DebuffAsync(Player smith, IAttackable target, bool pvp, uint damage)
    {
        if (Worn(smith, StarSmithEffectKind.EmberBite, pvp) is > 0 and var ember && (int)(damage * ember) is > 0 and var burn)
        {
            await AddEffectAsync(target, new StarSmithDotEffect(Definition(smith, BurnEffect), TimeSpan.FromSeconds(3), smith, target, burn / 3f, false, Stats.IsBleeding)).ConfigureAwait(false);
            await this.Send(new StarSmithProc(StarSmithEffectKind.EmberBite, smith, target, burn, 0, target.Position, 3000)).ConfigureAwait(false);
        }

        if (Worn(smith, StarSmithEffectKind.VenomBite, pvp) is > 0 and var venom)
        {
            var state = this.StateOf(target);
            var now = this.Clock();
            state.Venom.RemoveAll(v => v.Until <= now);
            state.Venom.Add((now + 5000, damage * venom / 5));
            if (state.Venom.Count > 3)
            {
                state.Venom.RemoveAt(0);
            }

            var perSecond = (float)state.Venom.Sum(v => v.PerSecond);
            await AddEffectAsync(target, new StarSmithDotEffect(Definition(smith, VenomEffect), TimeSpan.FromSeconds(5), smith, target, perSecond, true, Stats.IsPoisoned)).ConfigureAwait(false);
            await this.Send(new StarSmithProc(StarSmithEffectKind.VenomBite, smith, target, (int)perSecond, (byte)state.Venom.Count, target.Position, 5000)).ConfigureAwait(false);
        }

        if (Worn(smith, StarSmithEffectKind.Frostbite, pvp) is > 0 and var frost)
        {
            var slow = new ConstantElement(Math.Max(0, 1 - frost), AggregateType.Multiplicate);
            await AddEffectAsync(target, new MagicEffect(TimeSpan.FromSeconds(2), Definition(smith, SlowEffect), new MagicEffect.ElementWithTarget(slow, Stats.MovementSpeedFactor))).ConfigureAwait(false);
            await this.Send(new StarSmithProc(StarSmithEffectKind.Frostbite, smith, target, Percent(frost), 0, target.Position, 2000)).ConfigureAwait(false);
        }

        if (Worn(smith, StarSmithEffectKind.Bleed, pvp) is > 0 and var bleed && this.Roll() < bleed)
        {
            // Never harder a second than the hit that opened it: 2% of a huge monster's HP would be uncapped.
            var perSecond = Math.Min(target.Attributes[Stats.MaximumHealth] * 0.02f, damage);
            await AddEffectAsync(target, new StarSmithDotEffect(Definition(smith, WoundEffect), TimeSpan.FromSeconds(4), smith, target, perSecond, false, Stats.IsBleeding)).ConfigureAwait(false);
            await this.Send(new StarSmithProc(StarSmithEffectKind.Bleed, smith, target, (int)perSecond, 0, target.Position, 4000)).ConfigureAwait(false);
        }

        if (Worn(smith, StarSmithEffectKind.Sundering, pvp) is > 0 and var sunder)
        {
            await AddEffectAsync(target, new MagicEffect(TimeSpan.FromSeconds(4), Definition(smith, SunderEffect), new MagicEffect.ElementWithTarget(new ConstantElement(sunder), Stats.InnovationDefDecrement))).ConfigureAwait(false);
            await this.Send(new StarSmithProc(StarSmithEffectKind.Sundering, smith, target, Percent(sunder), 0, target.Position, 4000)).ConfigureAwait(false);
        }
    }

    private async ValueTask DefenceAsync(IAttacker attacker, Player wearer, HitInfo hit)
    {
        var pvp = IsPlayer(attacker);
        var state = this.StateOf(wearer);
        var now = this.Clock();
        var source = attacker is IPlayerSurrogate surrogate ? surrogate.Owner : attacker as IAttackable;
        if (source is not null)
        {
            state.LastAttacker = new WeakReference<IAttackable>(source);
            state.LastAttackedAt = now;
        }

        if (wearer.Attributes is not { } attributes)
        {
            return;
        }

        if (Worn(wearer, StarSmithEffectKind.Thorns, pvp) is > 0 and var thorns && source is { IsAlive: true }
            && (uint)(attributes[Stats.DefenseFinal] * thorns) is > 0 and var back)
        {
            await this.ReflectAsync(wearer, source, back).ConfigureAwait(false);
            await this.Send(new StarSmithProc(StarSmithEffectKind.Thorns, wearer, source, (int)back, 0, source.Position, 0)).ConfigureAwait(false);
        }

        if (!wearer.IsAlive)
        {
            return;
        }

        var health = HealthShare(wearer);
        if (health < 0.2 && Worn(wearer, StarSmithEffectKind.LastStand, pvp) is > 0 and var stand && now >= state.LastStandReadyAt)
        {
            state.LastStandUntil = now + 6000;
            state.LastStandReadyAt = now + 60_000;
            await this.Send(new StarSmithProc(StarSmithEffectKind.LastStand, wearer, null, Percent(stand), 0, wearer.Position, 6000)).ConfigureAwait(false);
        }

        if ((hit.Attributes & (DamageAttributes.Critical | DamageAttributes.Excellent)) != 0
            && (int)Math.Round(Worn(wearer, StarSmithEffectKind.Blink, false), MidpointRounding.AwayFromZero) is > 0 and var tiles
            && now >= state.BlinkReadyAt && source is not null
            && this.BlinkTarget(wearer, source.Position, tiles) is { } to)
        {
            state.BlinkReadyAt = now + 60_000;
            var from = wearer.Position;
            await this.MoveTo(wearer, to).ConfigureAwait(false);
            await this.Send(new StarSmithProc(StarSmithEffectKind.Blink, wearer, source, (int)Math.Round(from.EuclideanDistanceTo(to)), 0, to, 0)).ConfigureAwait(false);
        }

        if (health < 0.4 && Worn(wearer, StarSmithEffectKind.Nova, false) is > 0 and var seconds && now >= state.NovaReadyAt)
        {
            state.NovaReadyAt = now + 45_000;
            var frozen = 0;
            foreach (var foe in this.Foes(wearer, wearer, 3, int.MaxValue, except: null))
            {
                if (foe.MagicEffectList.IsImmune)
                {
                    continue;
                }

                await AddEffectAsync(foe, new MagicEffect(TimeSpan.FromSeconds(seconds), Definition(wearer, FreezeEffect), new MagicEffect.ElementWithTarget(new ConstantElement(1), Stats.IsFrozen))).ConfigureAwait(false);
                frozen++;
            }

            await this.Send(new StarSmithProc(StarSmithEffectKind.Nova, wearer, null, 0, (byte)Math.Min(frozen, byte.MaxValue), wearer.Position, (int)(seconds * 1000))).ConfigureAwait(false);
        }

        if (health < 0.25 && Worn(wearer, StarSmithEffectKind.Veil, false) is > 0 and var veil && now >= state.VeilReadyAt)
        {
            state.VeilReadyAt = now + 120_000;
            await AddEffectAsync(wearer, new MagicEffect(TimeSpan.FromSeconds(veil), Definition(wearer, VeilEffect), new MagicEffect.ElementWithTarget(new ConstantElement(1), Stats.IsHiddenFromMonsters))).ConfigureAwait(false);
            await this.Send(new StarSmithProc(StarSmithEffectKind.Veil, wearer, null, 0, 0, wearer.Position, (int)(veil * 1000))).ConfigureAwait(false);
        }
    }

    private async ValueTask RallyAsync(Player fallen, Party party)
    {
        var near = party.PartyList.OfType<Player>()
            .Where(m => !ReferenceEquals(m, fallen) && m.IsAlive && m.CurrentMap == fallen.CurrentMap && m.GetDistanceTo(fallen) <= 10)
            .ToList();
        var rallier = near.MaxBy(m => Worn(m, StarSmithEffectKind.Rally, false));
        var pve = Worn(rallier, StarSmithEffectKind.Rally, false);
        if (rallier is null || pve <= 0)
        {
            return;
        }

        var pvp = Worn(rallier, StarSmithEffectKind.Rally, true);
        var until = this.Clock() + 10_000;
        foreach (var member in near)
        {
            var state = this.StateOf(member);
            state.RallyUntil = until;
            state.RallyPve = pve;
            state.RallyPvp = pvp;
            await this.Send(new StarSmithProc(StarSmithEffectKind.Rally, rallier, member, Percent(pve), (byte)Math.Min(near.Count, byte.MaxValue), member.Position, 10_000)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// The living monsters within a range of a center, nearest first.
    /// </summary>
    private List<IAttackable> Foes(Player smith, IAttackable center, int range, int count, IAttackable? except)
        => this.Nearby(center, range)
            .Where(f => f is not Player && !ReferenceEquals(f, except) && !ReferenceEquals(f, smith) && f.IsAlive && f.GetDistanceTo(center.Position) <= range)
            .OrderBy(f => f.GetDistanceTo(center.Position))
            .Take(count)
            .ToList();

    /// <summary>
    /// The farthest point up to the tiles away from the attacker, on the line from it through the wearer.
    /// </summary>
    private Point? BlinkTarget(IAttackable wearer, Point attacker, int tiles)
    {
        var from = wearer.Position;
        double dx = from.X - attacker.X, dy = from.Y - attacker.Y;
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        if (length < 0.001)
        {
            (dx, dy, length) = (1, 0, 1);
        }

        for (var step = tiles; step > 0; step--)
        {
            var x = (int)Math.Round(from.X + (dx / length * step));
            var y = (int)Math.Round(from.Y + (dy / length * step));
            if (x is >= 0 and <= byte.MaxValue && y is >= 0 and <= byte.MaxValue && this.CanStand(wearer, new Point((byte)x, (byte)y)))
            {
                return new Point((byte)x, (byte)y);
            }
        }

        return null;
    }

    /// <summary>
    /// Proc damage: direct, a share of the hit that caused it; a kill by it starts no kill effect.
    /// </summary>
    private async ValueTask DealAsync(IAttacker source, IAttackable target, uint damage)
    {
        if (damage == 0 || !target.IsAlive)
        {
            return;
        }

        var outer = InProc.Value;
        InProc.Value = true;
        try
        {
            await target.ApplyBleedingDamageAsync(source, damage).ConfigureAwait(false);
        }
        finally
        {
            InProc.Value = outer;
        }
    }

    private async ValueTask ReflectAsync(IAttacker source, IAttackable target, uint damage)
    {
        var outer = InProc.Value;
        InProc.Value = true;
        try
        {
            await target.ReflectDamageAsync(source, damage).ConfigureAwait(false);
        }
        finally
        {
            InProc.Value = outer;
        }
    }

    /// <summary>
    /// A wearer's (or a target's) state: cooldowns, windows, stacks.
    /// </summary>
    private sealed class State
    {
        public long LastHitAt { get; set; } = long.MinValue / 2;

        public int Momentum { get; set; }

        public long LastCastAt { get; set; } = long.MinValue / 2;

        public long CastBonusUntil { get; set; } = long.MinValue;

        public double CastBonusPve { get; set; }

        public double CastBonusPvp { get; set; }

        public bool OverflowArmed { get; set; }

        public long LastStandUntil { get; set; } = long.MinValue;

        public long LastStandReadyAt { get; set; } = long.MinValue;

        public long PhoenixReadyAt { get; set; } = long.MinValue;

        public long BlinkReadyAt { get; set; } = long.MinValue;

        public long NovaReadyAt { get; set; } = long.MinValue;

        public long VeilReadyAt { get; set; } = long.MinValue;

        public long StillSince { get; set; } = long.MinValue / 2;

        public bool StoneskinShown { get; set; }

        public long RallyUntil { get; set; } = long.MinValue;

        public double RallyPve { get; set; }

        public double RallyPvp { get; set; }

        public WeakReference<IAttackable>? LastAttacker { get; set; }

        public long LastAttackedAt { get; set; } = long.MinValue / 2;

        public List<(long Until, double PerSecond)> Venom { get; } = [];

        public long PulledAt { get; set; } = long.MinValue / 2;

        public WeakReference<IAttackable>? Charmed { get; set; }

        public long MirrorReadyAt { get; set; } = long.MinValue;

        public long GuardianReadyAt { get; set; } = long.MinValue;

        public long HomewardReadyAt { get; set; } = long.MinValue;

        public StarSmithEffectKind Companion { get; set; }

        public long CompanionReadyAt { get; set; } = long.MinValue;

        public WeakReference<IAttackable>? RavenMark { get; set; }
    }
}
