// <copyright file="ChatRelayPlugIn.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameLogic.PlugIns;

using System.Runtime.InteropServices;
using MUnique.OpenMU.GameLogic.Views;
using MUnique.OpenMU.PlugIns;

/// <summary>
/// Hands a delivered normal chat line to a relay a server add-on sets (the Hidden client's ghost feed shows it to the
/// players who see the speaker over a map seam). Only a normal line, which everyone near hears anyway: a whisper and a
/// party, guild, alliance or gens line are private and never handed on. An add-on built against plain OpenMU sets the
/// relay by reflection, so it needs no type of this fork.
/// </summary>
[PlugIn]
[Display(Name = nameof(PlugInResources.ChatRelayPlugIn_Name), Description = nameof(PlugInResources.ChatRelayPlugIn_Description), ResourceType = typeof(PlugInResources))]
[Guid("5E0C7A93-2B41-4C6F-9D18-A47F3B62E0D5")]
public class ChatRelayPlugIn : IChatMessageSentPlugIn
{
    /// <summary>
    /// Gets or sets the relay: the speaker and the line, for each normal line delivered to the speaker's observers.
    /// </summary>
    public static Func<Player, string, ValueTask>? Relay { get; set; }

    /// <inheritdoc />
    public ValueTask ChatMessageSentAsync(Player sender, string message, ChatMessageType messageType, Player? receiver)
        => messageType == ChatMessageType.Normal && Relay is { } relay ? relay(sender, message) : ValueTask.CompletedTask;
}
