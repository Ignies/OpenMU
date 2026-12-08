// <copyright file="StarSmithCombat.Shape.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.StarSmithing;

using MUnique.OpenMU.GameLogic.Attributes;
using MUnique.OpenMU.GameLogic.EnhanceTree;
using MUnique.OpenMU.Pathfinding;

/// <summary>
/// The skill shape and the movement of PR 7b-3 (Readme.md "PR 7b-3 contract"): Reach, Expanse, Volley, Lingering,
/// Pull, Trailblazer, Phantom Steed and Homeward.
/// </summary>
public sealed partial class StarSmithCombat
{
    /// <summary>Gets or sets how a player is sent home (Homeward): the spawn gate of its map, as after a death.</summary>
    internal Func<Player, ValueTask> Recall { get; set; } = RecallAsync;

    /// <summary>
    /// What Reach, Trailblazer and Expanse add to a skill's shape.
    /// </summary>
    /// <param name="player">The caster.</param>
    /// <param name="skill">The skill.</param>
    /// <param name="reach">What the skill already has added.</param>
    /// <returns>The shape with the worn tiles added.</returns>
    public static EnhanceTreeReach Shape(Player player, Skill skill, EnhanceTreeReach reach)
    {
        var range = Tiles(player, StarSmithEffectKind.Reach) + (skill.MovesToTarget ? Tiles(player, StarSmithEffectKind.Trailblazer) : 0);
        var expanse = Worn(player, StarSmithEffectKind.Expanse, false);
        var radius = expanse > 0 ? (int)Math.Round(AreaRadius(skill) * expanse, MidpointRounding.AwayFromZero) : 0;
        return range == 0 && radius == 0 ? reach : reach with { Range = reach.Range + range, Radius = reach.Radius + radius };
    }

    /// <summary>
    /// What Expanse adds to a cone (a frustum skill): its end width and its distance each grow by round(value times x)
    /// tiles, as a circle's radius does; the start width stays.
    /// </summary>
    /// <param name="caster">The caster.</param>
    /// <param name="settings">The cone's area settings.</param>
    /// <returns>The tiles added to the end width and to the distance.</returns>
    public static (int EndWidth, int Distance) ConeGrowth(IAttacker caster, AreaSkillSettings settings)
    {
        var expanse = Worn(caster, StarSmithEffectKind.Expanse, false);
        return expanse > 0 && settings.UseFrustumFilter
            ? ((int)Math.Round(settings.FrustumEndWidth * expanse, MidpointRounding.AwayFromZero),
                (int)Math.Round(settings.FrustumDistance * expanse, MidpointRounding.AwayFromZero))
            : default;
    }

    /// <summary>
    /// The projectiles Volley adds to a multi-projectile skill.
    /// </summary>
    /// <param name="caster">The caster.</param>
    /// <returns>The extra projectiles.</returns>
    public static int ExtraProjectiles(IAttacker caster) => Tiles(caster, StarSmithEffectKind.Volley);

    /// <summary>
    /// The factor by which Lingering lengthens a buff the caster casts.
    /// </summary>
    /// <param name="caster">The caster.</param>
    /// <param name="skill">The skill.</param>
    /// <returns>The factor, 1 for no buff.</returns>
    public static float LingeringFactor(IAttacker caster, Skill skill)
        => skill.SkillType == SkillType.Buff ? 1 + Worn(caster, StarSmithEffectKind.Lingering, false) : 1;

    /// <summary>
    /// The factor by which Phantom Steed raises the movement speed of a player with a mount in the pet slot.
    /// </summary>
    /// <param name="player">The player.</param>
    /// <returns>The factor, 1 without a mount.</returns>
    public static double MountedSpeedFactor(Player player)
        => Worn(player, StarSmithEffectKind.PhantomSteed, false) is > 0 and var steed
           && player.Inventory?.GetItem(InventoryConstants.PetSlot)?.Definition is { Group: 13, Number: 2 or 3 or 4 or 37 }
            ? 1 + steed
            : 1;

    /// <summary>
    /// A worn count, tile number or number of seconds, rounded half away from zero.
    /// </summary>
    private static int Tiles(IAttacker? wearer, StarSmithEffectKind kind)
        => (int)Math.Round(Worn(wearer, kind, false), MidpointRounding.AwayFromZero);

    private static bool IsAreaSkill(Skill skill)
        => skill.SkillType is SkillType.AreaSkillAutomaticHits or SkillType.AreaSkillExplicitHits or SkillType.AreaSkillExplicitTarget;

    /// <summary>
    /// The radius of a skill's area, in tiles: a cone's distance, its effect range, half its target area, its range for
    /// an area around the caster, or its implicit target range.
    /// </summary>
    private static double AreaRadius(Skill skill)
        => skill.AreaSkillSettings switch
        {
            { UseFrustumFilter: true } settings => settings.FrustumDistance,
            { EffectRange: > 0 } settings => settings.EffectRange,
            { UseTargetAreaFilter: true, TargetAreaDiameter: > 0 } settings => settings.TargetAreaDiameter / 2.0,
            _ when IsAreaSkill(skill) => skill.Range,
            _ => skill.ImplicitTargetRange,
        };

    private static async ValueTask RecallAsync(Player player)
        => await player.WarpToAsync(await player.GetSpawnGateOfCurrentMapAsync().ConfigureAwait(false)).ConfigureAwait(false);

    /// <summary>
    /// Pull: an area skill hit draws a monster toward the wearer, once a second a monster.
    /// </summary>
    private async ValueTask PullAsync(Player smith, IAttackable target, SkillEntry? skill)
    {
        var tiles = Tiles(smith, StarSmithEffectKind.Pull);
        if (tiles <= 0 || skill?.Skill is not { } used || !IsAreaSkill(used) || target is Player || !target.IsAlive
            || target.MagicEffectList.IsImmune || IsBoss(target))
        {
            return;
        }

        var state = this.StateOf(target);
        var now = this.Clock();
        if (now - state.PulledAt < 1000)
        {
            return;
        }

        var from = target.Position;
        double dx = smith.Position.X - from.X, dy = smith.Position.Y - from.Y;
        var length = Math.Sqrt((dx * dx) + (dy * dy));
        if (length < 1.5)
        {
            return;
        }

        for (var step = tiles; step > 0; step--)
        {
            var x = (int)Math.Round(from.X + (dx / length * step));
            var y = (int)Math.Round(from.Y + (dy / length * step));
            if (x is < 0 or > byte.MaxValue || y is < 0 or > byte.MaxValue)
            {
                continue;
            }

            var to = new Point((byte)x, (byte)y);
            if (to == from || to.EuclideanDistanceTo(smith.Position) < 1 || !this.CanStand(target, to))
            {
                continue;
            }

            state.PulledAt = now;
            await this.Shove(target, to, false).ConfigureAwait(false);
            await this.Send(new StarSmithProc(StarSmithEffectKind.Pull, smith, target, (int)Math.Round(from.EuclideanDistanceTo(to)), 0, to, 0)).ConfigureAwait(false);
            return;
        }
    }

    /// <summary>
    /// Homeward: a killing blow sends the wearer to the spawn gate of its map with 10% of its HP, once an hour.
    /// </summary>
    private async ValueTask<bool> HomewardAsync(Player player)
    {
        var chance = Worn(player, StarSmithEffectKind.Homeward, false);
        var state = this.StateOf(player);
        var now = this.Clock();
        if (chance <= 0 || now < state.HomewardReadyAt || player.Attributes is not { } attributes || this.Roll() >= chance)
        {
            return false;
        }

        state.HomewardReadyAt = now + 3_600_000;
        var health = Math.Max(1, (int)(attributes[Stats.MaximumHealth] * 0.1));
        attributes[Stats.CurrentHealth] = health;
        await this.Send(new StarSmithProc(StarSmithEffectKind.Homeward, player, null, health, 0, player.Position, 0)).ConfigureAwait(false);
        await this.Recall(player).ConfigureAwait(false);
        return true;
    }
}
