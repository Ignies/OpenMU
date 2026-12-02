// <copyright file="GameServerMapInitializer.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.GameServer;

using Microsoft.Extensions.Logging;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;

/// <summary>
/// A game map initializer which takes aspects of the <see cref="GameServer"/> into account.
/// </summary>
internal class GameServerMapInitializer : MapInitializer
{
    private readonly GameServerDefinition _serverDefinition;

    private readonly Func<ushort, bool>? _isHostedByAnother;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameServerMapInitializer" /> class.
    /// </summary>
    /// <param name="serverDefinition">The server definition.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="dropGenerator">The drop generator.</param>
    /// <param name="configurationChangeMediator">The configuration change mediator.</param>
    /// <param name="isHostedByAnother">Determines whether a listed map is left to another game server, which hosts it alone.</param>
    public GameServerMapInitializer(GameServerDefinition serverDefinition, ILogger<GameServerMapInitializer> logger, IDropGenerator dropGenerator, IConfigurationChangeMediator configurationChangeMediator, Func<ushort, bool>? isHostedByAnother = null)
        : base(serverDefinition.GameConfiguration ?? throw new InvalidOperationException("GameServerDefinition requires a GameConfiguration"), logger, dropGenerator, configurationChangeMediator)
    {
        this._serverDefinition = serverDefinition;
        this._isHostedByAnother = isHostedByAnother;
    }

    /// <summary>
    /// Gets the map definition by searching for it at the <see cref="GameServerConfiguration"/>.
    /// </summary>
    /// <param name="mapNumber">The map number.</param>
    /// <returns>The game map definition.</returns>
    protected override GameMapDefinition? GetMapDefinition(ushort mapNumber)
    {
        if (this._isHostedByAnother?.Invoke(mapNumber) is true)
        {
            return null;
        }

        return this._serverDefinition.ServerConfiguration?.Maps.FirstOrDefault(map => map.Number == mapNumber);
    }
}