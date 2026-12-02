// <copyright file="StarSmithFocusTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests.Babylon;

using MUnique.OpenMU.GameLogic.PlayerActions.Skills;
using MUnique.OpenMU.GameLogic.StarSmithing;

/// <summary>
/// Focus (Readme.md "PR 7b-3 contract"): Nova is OpenMU's one charged skill and the server times its stages, so a worn
/// Focus shortens the server's stage delay; a client-only bar would show stages the server never grants.
/// </summary>
[TestFixture]
public class StarSmithFocusTest
{
    /// <summary>
    /// The stage delay is 500 ms divided by one plus the worn Focus; none keeps OpenMU's 500 ms.
    /// </summary>
    [Test]
    public void FocusShortensNovaStages()
    {
        Assert.That(NovaSkillStartPlugin.StageDelay(0), Is.EqualTo(TimeSpan.FromMilliseconds(500)));
        Assert.That(NovaSkillStartPlugin.StageDelay(0.25f), Is.EqualTo(TimeSpan.FromMilliseconds(400)));
        Assert.That(NovaSkillStartPlugin.StageDelay(-1), Is.EqualTo(TimeSpan.FromMilliseconds(500)));
    }

    /// <summary>
    /// The Wolf Spirit's body is the Hound (monster 1), drawn as a wolf by every client: monster 60, the Bloody Wolf,
    /// is a giant tusked beast in the Hidden client.
    /// </summary>
    [Test]
    public void TheWolfSpiritIsAHound()
    {
        Assert.That(StarSmithCombat.BodyOf(StarSmithEffectKind.WolfSpirit), Is.EqualTo(1));
    }
}
