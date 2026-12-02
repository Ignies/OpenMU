// <copyright file="StarSmithCombat.Control.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

using MUnique.OpenMU.AttributeSystem;
using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.NPC;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// The control effects of PR 7b-3 (Readme.md "PR 7b-3 contract", "Control"): Dominion, Dread, Snare, Lull, Taunt and
/// Confusion. Never on a boss; on a player only where the world allows it, for a third of the duration.
/// </summary>
public sealed partial class StarSmithCombat
{
    /// <summary>The effect of a root (Snare).</summary>
    public const short RootEffect = 502;

    /// <summary>The effect of a flight (Dread).</summary>
    public const short FleeEffect = 503;

    /// <summary>The effect of a confusion.</summary>
    public const short ConfusionEffect = 504;

    /// <summary>The effect of a charm (Dominion).</summary>
    public const short CharmEffect = 505;

    /// <summary>The sleep effect the client knows.</summary>
    private const short SleepEffect = 0x48;

    private const int CharmMs = 8000;

    /// <summary>The control effects that take a hit's one roll, in their order, with their duration.</summary>
    private static readonly (StarSmithEffectKind Kind, int Ms)[] HitControls =
    [
        (StarSmithEffectKind.Dread, 3000), (StarSmithEffectKind.Snare, 1500), (StarSmithEffectKind.Lull, 4000), (StarSmithEffectKind.Confusion, 1500),
    ];

    /// <summary>Gets or sets whether control acts on players on this world.</summary>
    internal Func<bool> ControlPvp { get; set; } = () => false;

    /// <summary>Gets or sets how an object is moved by an effect (Pull, Dread, Confusion): walking, or at once.</summary>
    internal Func<IAttackable, Point, bool, ValueTask> Shove { get; set; } = ShoveAsync;

    /// <summary>Gets or sets a random point within a radius (tiles) of an object (Confusion).</summary>
    internal Func<IAttackable, int, Point> RandomNear { get; set; } = (who, radius) => who.CurrentMap?.Terrain.GetRandomCoordinate(who.Position, (byte)radius) ?? who.Position;

    /// <summary>Gets or sets how a monster is made to target an object; false when it can't be.</summary>
    internal Func<IAttackable, IAttackable, bool> Taunt { get; set; } = (monster, target) => monster is Monster { Intelligence: BasicMonsterIntelligence intelligence } && intelligence.Taunt(target);

    /// <summary>
    /// Whether a monster is a boss: immune to debuffs, or so named. Control never acts on one.
    /// </summary>
    /// <param name="target">The target.</param>
    /// <returns>True for a boss.</returns>
    public static bool IsBoss(IAttackable target)
        => target is not Player
           && (target.Attributes[Stats.IsImmuneToDebuffs] > 0
               || (target is NonPlayerCharacter { Definition.Designation.ValueInNeutralLanguage: { } name } && name.Contains("Boss", StringComparison.OrdinalIgnoreCase)));

    private static async ValueTask ShoveAsync(IAttackable who, Point to, bool walk)
    {
        switch (who)
        {
            case Monster monster when walk:
                await monster.WalkToAsync(to).ConfigureAwait(false);
                break;
            case Monster monster:
                await monster.MoveAsync(to).ConfigureAwait(false);
                break;
            case Player player:
                await player.MoveAsync(to).ConfigureAwait(false);
                break;
            default:
                break;
        }
    }

    private static MagicEffect Timed(Player smith, short number, int ms, AttributeDefinition flag)
        => new(TimeSpan.FromMilliseconds(ms), Definition(smith, number), new MagicEffect.ElementWithTarget(new ConstantElement(1), flag));

    /// <summary>
    /// The control of a hit: one of Dominion, Dread, Snare, Lull and Confusion by their chances, and Taunt apart.
    /// </summary>
    private async ValueTask ControlAsync(Player smith, IAttackable target)
    {
        if (!target.IsAlive || ReferenceEquals(smith, target))
        {
            return;
        }

        var pvp = target is Player;
        if (pvp ? !this.ControlPvp() : target.MagicEffectList.IsImmune || IsBoss(target))
        {
            return;
        }

        var controlled = !pvp && await this.DominionAsync(smith, target).ConfigureAwait(false);
        foreach (var (kind, ms) in HitControls)
        {
            if (controlled)
            {
                break;
            }

            if (Worn(smith, kind, pvp) is > 0 and var chance && this.Roll() < chance)
            {
                controlled = true;
                await this.ApplyControlAsync(smith, target, kind, pvp ? ms / 3 : ms).ConfigureAwait(false);
            }
        }

        if (!pvp && Worn(smith, StarSmithEffectKind.Taunt, false) is > 0 and var taunt && this.Roll() < taunt && this.Taunt(target, smith))
        {
            await this.Send(new StarSmithProc(StarSmithEffectKind.Taunt, smith, target, 0, 0, target.Position, 0)).ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Dominion: charms a monster for 8 s, one at a time a wearer.
    /// </summary>
    private async ValueTask<bool> DominionAsync(Player smith, IAttackable target)
    {
        var chance = Worn(smith, StarSmithEffectKind.Dominion, false);
        if (chance <= 0 || this.Roll() >= chance)
        {
            return false;
        }

        var state = this.StateOf(smith);
        if (state.Charmed is { } charmed && charmed.TryGetTarget(out var current) && current.IsAlive && current.Attributes[Stats.IsCharmed] > 0)
        {
            return false;
        }

        state.Charmed = new WeakReference<IAttackable>(target);
        await AddEffectAsync(target, Timed(smith, CharmEffect, CharmMs, Stats.IsCharmed)).ConfigureAwait(false);
        await this.Send(new StarSmithProc(StarSmithEffectKind.Dominion, smith, target, 0, 0, target.Position, CharmMs)).ConfigureAwait(false);
        this.After(CharmMs, async () =>
        {
            if (state.Charmed is { } ending && ending.TryGetTarget(out var was) && ReferenceEquals(was, target))
            {
                state.Charmed = null;
                await this.Send(new StarSmithProc(StarSmithEffectKind.Dominion, smith, target, 0, 1, target.Position, 0)).ConfigureAwait(false);
            }
        });
        return true;
    }

    private async ValueTask ApplyControlAsync(Player smith, IAttackable target, StarSmithEffectKind kind, int ms)
    {
        var walk = target is not Player;
        var at = target.Position;
        switch (kind)
        {
            case StarSmithEffectKind.Dread:
                await AddEffectAsync(target, Timed(smith, FleeEffect, ms, Stats.IsStunned)).ConfigureAwait(false);
                if (this.BlinkTarget(target, smith.Position, 3) is { } away)
                {
                    at = away;
                    await this.Shove(target, away, walk).ConfigureAwait(false);
                }

                break;
            case StarSmithEffectKind.Snare:
                await AddEffectAsync(target, Timed(smith, RootEffect, ms, Stats.IsFrozen)).ConfigureAwait(false);
                break;
            case StarSmithEffectKind.Lull:
                await AddEffectAsync(target, Timed(smith, SleepEffect, ms, Stats.IsAsleep)).ConfigureAwait(false);
                break;
            default:
                await AddEffectAsync(target, Timed(smith, ConfusionEffect, ms, Stats.IsStunned)).ConfigureAwait(false);
                at = this.RandomNear(target, 2);
                if (at != target.Position)
                {
                    await this.Shove(target, at, walk).ConfigureAwait(false);
                }

                break;
        }

        await this.Send(new StarSmithProc(kind, smith, target, 0, 0, at, ms)).ConfigureAwait(false);
    }
}
