// <copyright file="ChatRelayPlugInTest.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameLogic.PlugIns;
using MUnique.OpenMU.GameLogic.Views;

/// <summary>
/// Tests for the <see cref="ChatRelayPlugIn"/>: a delivered normal line goes to the relay a server add-on sets, and a
/// private one (whisper, party, guild, alliance, gens) never does.
/// </summary>
[TestFixture]
public class ChatRelayPlugInTest
{
    /// <summary>Clears the relay after each test.</summary>
    [TearDown]
    public void ClearRelay() => ChatRelayPlugIn.Relay = null;

    /// <summary>Tests that only a normal line reaches the relay.</summary>
    [Test]
    public async Task OnlyANormalLineIsRelayedAsync()
    {
        var relayed = new List<string>();
        ChatRelayPlugIn.Relay = (_, message) =>
        {
            relayed.Add(message);
            return ValueTask.CompletedTask;
        };
        var plugIn = new ChatRelayPlugIn();
        foreach (var type in Enum.GetValues<ChatMessageType>())
        {
            await plugIn.ChatMessageSentAsync(null!, type.ToString(), type, null).ConfigureAwait(false);
        }

        Assert.That(relayed, Is.EqualTo(new[] { nameof(ChatMessageType.Normal) }));
    }

    /// <summary>Tests that nothing happens while no add-on set a relay.</summary>
    [Test]
    public async Task NothingWithoutARelayAsync()
    {
        await new ChatRelayPlugIn().ChatMessageSentAsync(null!, "Hello", ChatMessageType.Normal, null).ConfigureAwait(false);
        Assert.That(ChatRelayPlugIn.Relay, Is.Null);
    }
}
