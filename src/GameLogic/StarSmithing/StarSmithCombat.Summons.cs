// <copyright file="StarSmithCombat.Summons.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;

/// <summary>
/// The summons of PR 7b-3 (Readme.md "PR 7b-3 contract", "Summons"): OpenMU's one player summon, bound to the wearer.
/// Companions (Wolf Spirit, Ember Imp, Wisp, Raven) while worn; event summons (Mirror Image, Stone Guardian, Swarm,
/// Wraith) for their time.
/// </summary>
public sealed partial class StarSmithCombat
{
    /// <summary>The effect that keeps a decoy still.</summary>
    public const short DecoyEffect = 506;

    /// <summary>The share of the wearer's damage a swarm's bite deals.</summary>
    private const double SwarmShare = 0.1;

    /// <summary>The companions, the first worn one is the one.</summary>
    private static readonly StarSmithEffectKind[] Companions = [StarSmithEffectKind.WolfSpirit, StarSmithEffectKind.EmberImp, StarSmithEffectKind.Wisp, StarSmithEffectKind.Raven];

    /// <summary>Gets or sets the monster definition of a number in the wearer's world.</summary>
    internal Func<Player, short, MonsterDefinition?> Body { get; set; } = (owner, number) => owner.GameContext.Configuration.Monsters.FirstOrDefault(m => m.Number == number);

    /// <summary>Gets or sets how a Star Smith summon is called: its owner, body, kind and whether it is passive.</summary>
    internal Func<Player, MonsterDefinition, StarSmithEffectKind, bool, ValueTask<IAttackable?>> Summon { get; set; } = SummonAsync;

    /// <summary>Gets or sets how the summon of a player is removed.</summary>
    internal Func<Player, ValueTask> Unsummon { get; set; } = owner => owner.RemoveSummonAsync();

    /// <summary>Gets or sets the summon of a player and its Star Smith kind (None: a summon of a skill).</summary>
    internal Func<Player, (IAttackable? Body, StarSmithEffectKind Kind)> SummonOf { get; set; } = owner => owner.Summon is { } summon ? (summon.Item1, owner.StarSmithSummonKind) : (null, StarSmithEffectKind.None);

    /// <summary>Gets or sets the player a summoned attacker belongs to.</summary>
    internal Func<IAttacker, Player?> OwnerOf { get; set; } = attacker => attacker is Monster { SummonedBy: { } owner } ? owner : null;

    /// <summary>Gets or sets the definition of a killed monster (Wraith).</summary>
    internal Func<IAttackable, MonsterDefinition?> DefinitionOf { get; set; } = killed => (killed as NonPlayerCharacter)?.Definition;

    /// <summary>Gets or sets how an action runs later (ms): summons vanishing, the wisp's heals, a charm's end.</summary>
    internal Action<int, Func<ValueTask>> After { get; set; } = Later;

    /// <summary>
    /// The body of a summon kind, by monster number (Readme.md "PR 7b-3 contract"); 0 for none of its own.
    /// </summary>
    /// <param name="kind">The kind.</param>
    /// <returns>The monster number.</returns>
    public static short BodyOf(StarSmithEffectKind kind) => kind switch
    {
        StarSmithEffectKind.MirrorImage => 151,
        StarSmithEffectKind.WolfSpirit => 60,
        StarSmithEffectKind.EmberImp => 37,
        StarSmithEffectKind.StoneGuardian => 32,
        StarSmithEffectKind.Wisp => 11,
        StarSmithEffectKind.Raven => 69,
        StarSmithEffectKind.Swarm => 419,
        _ => 0,
    };

    private static bool IsPassive(StarSmithEffectKind kind) => kind is StarSmithEffectKind.Wisp or StarSmithEffectKind.Raven or StarSmithEffectKind.MirrorImage;

    private static async ValueTask<IAttackable?> SummonAsync(Player owner, MonsterDefinition definition, StarSmithEffectKind kind, bool passive)
    {
        if (owner.CurrentMap is null)
        {
            return null;
        }

        await owner.CreateStarSmithSummonAsync(definition, kind, passive).ConfigureAwait(false);
        return owner.Summon?.Item1;
    }

    private static void Later(int ms, Func<ValueTask> action)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(ms).ConfigureAwait(false);
                await action().ConfigureAwait(false);
            }
            catch (Exception)
            {
                // A summon or its owner may be gone; nothing to do.
            }
        });
    }

    /// <summary>
    /// The wearer's damage: the mean of the base damage of its highest damage type.
    /// </summary>
    private static double OwnerDamage(Player owner)
    {
        if (owner.Attributes is not { } a)
        {
            return 0;
        }

        return Math.Max(
            (a[Stats.MinimumPhysBaseDmg] + a[Stats.MaximumPhysBaseDmg]) / 2.0,
            Math.Max((a[Stats.MinimumWizBaseDmg] + a[Stats.MaximumWizBaseDmg]) / 2.0, (a[Stats.MinimumCurseBaseDmg] + a[Stats.MaximumCurseBaseDmg]) / 2.0));
    }

    /// <summary>
    /// A Wolf's, an Imp's or a Swarm's hit: the wearer's damage times its share; null for any other attacker.
    /// </summary>
    private HitInfo? SummonHit(IAttacker attacker, HitInfo hit)
    {
        if (attacker is Player || this.OwnerOf(attacker) is not { } owner || this.SummonOf(owner) is not { Body: { } body } summon || !ReferenceEquals(body, attacker))
        {
            return null;
        }

        double? share = summon.Kind switch
        {
            StarSmithEffectKind.WolfSpirit or StarSmithEffectKind.EmberImp => Worn(owner, summon.Kind, false),
            StarSmithEffectKind.Swarm => SwarmShare,
            _ => null,
        };
        if (share is not { } value)
        {
            return null;
        }

        var damage = (uint)Math.Max(0, Math.Round(OwnerDamage(owner) * value, MidpointRounding.AwayFromZero));
        return hit with { HealthDamage = damage, ShieldDamage = 0 };
    }

    /// <summary>
    /// Raven: the wearer's raven marks the nearest boss or elite within 10 tiles; the share against the mark.
    /// </summary>
    private async ValueTask<double> RavenBonusAsync(Player smith, IAttackable defender)
    {
        var raven = Worn(smith, StarSmithEffectKind.Raven, false);
        if (raven <= 0 || defender is Player || this.SummonOf(smith) is not { Body: not null, Kind: StarSmithEffectKind.Raven })
        {
            return 0;
        }

        var state = this.StateOf(smith);
        IAttackable? mark = state.RavenMark is { } marked && marked.TryGetTarget(out var was) && was.IsAlive && was.GetDistanceTo(smith.Position) <= 10 ? was : null;
        if (mark is null)
        {
            mark = this.Nearby(smith, 10)
                .Where(f => f is not Player && f.IsAlive && IsBossOrElite(f) && f.GetDistanceTo(smith.Position) <= 10)
                .OrderBy(f => f.GetDistanceTo(smith.Position))
                .FirstOrDefault();
            if (mark is not null)
            {
                state.RavenMark = new WeakReference<IAttackable>(mark);
                await this.Send(new StarSmithProc(StarSmithEffectKind.Raven, smith, mark, Percent(raven), 2, mark.Position, 0)).ConfigureAwait(false);
            }
        }

        return ReferenceEquals(mark, defender) ? raven : 0;
    }

    /// <summary>
    /// Keeps the wearer's companion: the first worn of Wolf Spirit, Ember Imp, Wisp and Raven; never displaces a skill
    /// summon or a living event summon; one that died comes back 10 s later.
    /// </summary>
    private async ValueTask EnsureCompanionAsync(Player wearer)
    {
        var (body, kind) = this.SummonOf(wearer);
        if (body is not null && (kind == StarSmithEffectKind.None || !Companions.Contains(kind)))
        {
            return;
        }

        var state = this.StateOf(wearer);
        var now = this.Clock();
        var wanted = Companions.FirstOrDefault(k => Worn(wearer, k, false) > 0);
        if (body is not null)
        {
            if (kind == wanted && body.IsAlive)
            {
                return;
            }

            if (!body.IsAlive)
            {
                state.CompanionReadyAt = now + 10_000;
            }

            await this.VanishAsync(wearer, body, kind).ConfigureAwait(false);
        }
        else if (state.Companion != StarSmithEffectKind.None)
        {
            // It died (or a map change took it): back 10 s later.
            state.Companion = StarSmithEffectKind.None;
            state.CompanionReadyAt = now + 10_000;
        }

        if (wanted == StarSmithEffectKind.None || now < state.CompanionReadyAt || this.Body(wearer, BodyOf(wanted)) is not { } definition)
        {
            return;
        }

        if (await this.AppearAsync(wearer, wanted, definition, 0).ConfigureAwait(false) is not null)
        {
            state.Companion = wanted;
        }
    }

    /// <summary>
    /// Mirror Image on a critical or excellent hit, Stone Guardian under 30% HP.
    /// </summary>
    private async ValueTask SummonDefenceAsync(Player wearer, HitInfo hit)
    {
        var state = this.StateOf(wearer);
        var now = this.Clock();
        if ((hit.Attributes & (DamageAttributes.Critical | DamageAttributes.Excellent)) != 0
            && Tiles(wearer, StarSmithEffectKind.MirrorImage) is > 0 and var mirror && now >= state.MirrorReadyAt
            && await this.EventSummonAsync(wearer, StarSmithEffectKind.MirrorImage, null, mirror * 1000).ConfigureAwait(false) is { } decoy)
        {
            state.MirrorReadyAt = now + 90_000;
            await AddEffectAsync(decoy, new MagicEffect(TimeSpan.FromSeconds(mirror), Definition(wearer, DecoyEffect), new MagicEffect.ElementWithTarget(new ConstantElement(1), Stats.IsStunned))).ConfigureAwait(false);
            this.TauntAround(wearer, decoy);
        }

        if (HealthShare(wearer) < 0.3 && Tiles(wearer, StarSmithEffectKind.StoneGuardian) is > 0 and var guard && now >= state.GuardianReadyAt
            && await this.EventSummonAsync(wearer, StarSmithEffectKind.StoneGuardian, null, guard * 1000).ConfigureAwait(false) is { } golem)
        {
            state.GuardianReadyAt = now + 120_000;
            this.TauntAround(wearer, golem);
        }
    }

    /// <summary>
    /// Swarm and Wraith on a kill.
    /// </summary>
    private async ValueTask KillSummonsAsync(Player smith, IAttackable killed)
    {
        if (Worn(smith, StarSmithEffectKind.Swarm, false) > 0)
        {
            await this.EventSummonAsync(smith, StarSmithEffectKind.Swarm, null, 3000).ConfigureAwait(false);
        }

        if (Tiles(smith, StarSmithEffectKind.Wraith) is > 0 and var seconds && killed is not Player && !IsBossOrElite(killed)
            && this.DefinitionOf(killed) is { } definition)
        {
            await this.EventSummonAsync(smith, StarSmithEffectKind.Wraith, definition, seconds * 1000).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// A swarm's bite reaches up to round(x) monsters in all within 2 tiles of its target.
    /// </summary>
    private async ValueTask SwarmSplashAsync(IAttacker attacker, IAttackable target, HitInfo hit)
    {
        if (this.OwnerOf(attacker) is not { } owner || this.SummonOf(owner) is not { Kind: StarSmithEffectKind.Swarm, Body: { } body } || !ReferenceEquals(body, attacker))
        {
            return;
        }

        var more = Tiles(owner, StarSmithEffectKind.Swarm) - 1;
        if (more <= 0)
        {
            return;
        }

        var foes = this.Nearby(target, 2)
            .Where(f => f is not Player && f.IsAlive && !ReferenceEquals(f, target) && !ReferenceEquals(f, body)
                        && (f is not IAttacker other || this.OwnerOf(other) is null) && f.GetDistanceTo(target.Position) <= 2)
            .OrderBy(f => f.GetDistanceTo(target.Position))
            .Take(more)
            .ToList();
        foreach (var foe in foes)
        {
            await this.DealAsync(attacker, foe, hit.TotalDamage).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// An event summon: replaces the wearer's own summon (never a skill summon) for its life.
    /// </summary>
    private async ValueTask<IAttackable?> EventSummonAsync(Player owner, StarSmithEffectKind kind, MonsterDefinition? definition, int lifeMs)
    {
        if ((definition ?? this.Body(owner, BodyOf(kind))) is not { } body)
        {
            return null;
        }

        var (current, currentKind) = this.SummonOf(owner);
        if (current is not null)
        {
            if (currentKind == StarSmithEffectKind.None)
            {
                return null;
            }

            await this.VanishAsync(owner, current, currentKind).ConfigureAwait(false);
        }

        return await this.AppearAsync(owner, kind, body, lifeMs).ConfigureAwait(false);
    }

    private async ValueTask<IAttackable?> AppearAsync(Player owner, StarSmithEffectKind kind, MonsterDefinition definition, int lifeMs)
    {
        if (await this.Summon(owner, definition, kind, IsPassive(kind)).ConfigureAwait(false) is not { } body)
        {
            return null;
        }

        var value = kind == StarSmithEffectKind.Wraith ? definition.Number : 0;
        await this.Send(new StarSmithProc(kind, owner, body, value, 0, body.Position, lifeMs)).ConfigureAwait(false);
        if (lifeMs > 0)
        {
            this.After(lifeMs, async () =>
            {
                if (ReferenceEquals(this.SummonOf(owner).Body, body))
                {
                    await this.VanishAsync(owner, body, kind).ConfigureAwait(false);
                }
            });
        }

        if (kind == StarSmithEffectKind.Wisp)
        {
            this.WispLater(owner, body);
        }

        return body;
    }

    private async ValueTask VanishAsync(Player owner, IAttackable body, StarSmithEffectKind kind)
    {
        await this.Unsummon(owner).ConfigureAwait(false);
        if (Companions.Contains(kind))
        {
            this.StateOf(owner).Companion = StarSmithEffectKind.None;
        }

        await this.Send(new StarSmithProc(kind, owner, body, 0, 1, body.Position, 0)).ConfigureAwait(false);
    }

    /// <summary>
    /// The wisp heals its owner every 5 s while it is the owner's summon.
    /// </summary>
    private void WispLater(Player owner, IAttackable wisp)
    {
        this.After(5000, async () =>
        {
            if (!ReferenceEquals(this.SummonOf(owner).Body, wisp) || !wisp.IsAlive)
            {
                return;
            }

            if (owner.IsAlive && owner.Attributes is { } attributes && Worn(owner, StarSmithEffectKind.Wisp, false) is > 0 and var share)
            {
                var healed = Heal(attributes, Stats.CurrentHealth, Stats.MaximumHealth, attributes[Stats.MaximumHealth] * share);
                await this.Send(new StarSmithProc(StarSmithEffectKind.Wisp, owner, wisp, healed, 2, owner.Position, 0)).ConfigureAwait(false);
            }

            this.WispLater(owner, wisp);
        });
    }

    /// <summary>
    /// The monsters within 5 tiles of a decoy or a golem target it.
    /// </summary>
    private void TauntAround(Player owner, IAttackable summon)
    {
        foreach (var foe in this.Nearby(summon, 5))
        {
            if (foe is not Player && foe.IsAlive && !ReferenceEquals(foe, summon) && !IsBoss(foe)
                && (foe is not IAttacker other || this.OwnerOf(other) is null) && foe.GetDistanceTo(summon.Position) <= 5)
            {
                this.Taunt(foe, summon);
            }
        }
    }
}
