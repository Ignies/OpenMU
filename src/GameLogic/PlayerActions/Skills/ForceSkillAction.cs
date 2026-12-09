// <copyright file="ForceSkillAction.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlayerActions.Skills;

using System.Runtime.InteropServices;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// The Force skill action.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.ForceSkillAction_Name), Description = nameof(PlugInResources.ForceSkillAction_Description), ResourceType = typeof(PlugInResources))]
[Guid("552e4e3d-8215-44f4-bee3-b006da049eb2")]
public class ForceSkillAction : TargetedSkillDefaultPlugin
{
    /// <summary>
    /// The skill id of the force wave skill.
    /// </summary>
    protected const ushort ForceWaveSkillId = 66;
    private const ushort ForceWaveStrengSkillId = 509;

    /// <inheritdoc/>
    public override short Key => 60;

    /// <inheritdoc/>
    public override async ValueTask PerformSkillAsync(Player player, IAttackable target, ushort skillId)
    {
        // Special handling of force (wave) skill. The client might send skill id 60 (force),
        // even though it's performing force wave.
        if (skillId != ForceWaveStrengSkillId && player.SkillList?.ContainsSkill(ForceWaveSkillId) is true)
        {
            await base.PerformSkillAsync(player, target, ForceWaveSkillId).ConfigureAwait(false);
        }
        else
        {
            await base.PerformSkillAsync(player, target, skillId).ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Force Wave always hits, even if an outdated configuration defines it as an area skill.
    /// </remarks>
    protected override bool IsDirectHitSkill(Skill skill)
    {
        return base.IsDirectHitSkill(skill)
               || skill.Number == ForceWaveSkillId
               || skill.Number == ForceWaveStrengSkillId;
    }

    /// <inheritdoc/>
    protected override IEnumerable<IAttackable> DetermineTargets(Player player, IAttackable targetedTarget, Skill skill)
    {
        if (skill.Number != ForceWaveSkillId && skill.Number != ForceWaveStrengSkillId)
        {
            return targetedTarget.GetAsEnumerable();
        }

        // A worn Star Smith Expanse grows the cone (AreaSkillTargetSelector.GetLaneFilter).
        var filter = skill.AreaSkillSettings is { UseFrustumFilter: true } areaSkillSettings
            ? AreaSkillTargetSelector.GetLaneFilter(areaSkillSettings, player)
            : null;
        var queryRange = Math.Max(skill.Range + 4, filter is null ? 0 : (int)Math.Ceiling(filter.Distance));
        var targetsInRange = player.CurrentMap is { } map
            ? AreaSkillTargetSelector.WhereAttackableByDefault(map.GetAttackablesInRange(player.Position, queryRange), player, skill).ToList()
            : [];

        if (filter is not null)
        {
            var rotationToTarget = AreaSkillTargetSelector.ConvertAngleToRotation((float)player.Position.GetAngleDegreeTo(targetedTarget.Position));
            targetsInRange = targetsInRange.Where(a => filter.IsTargetWithinBounds(player, a, rotationToTarget)).ToList();
        }
        else
        {
            targetsInRange = [];
        }

        if (!targetsInRange.Contains(targetedTarget))
        {
            targetsInRange.Add(targetedTarget);
        }

        return targetsInRange;
    }
}
