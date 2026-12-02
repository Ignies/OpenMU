// <copyright file="CastleSiegeMapHostTests.cs" company="MUnique">
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
// </copyright>

namespace MUnique.OpenMU.Tests;

using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using MUnique.OpenMU.DataModel.Configuration;
using MUnique.OpenMU.GameLogic;
using MUnique.OpenMU.GameServer;
using MUnique.OpenMU.Interfaces;
using MUnique.OpenMU.Persistence;
using MUnique.OpenMU.Persistence.InMemory;
using MUnique.OpenMU.PlugIns;
using GameServerInstance = MUnique.OpenMU.GameServer.GameServer;

/// <summary>
/// Tests that the castle siege map is hosted by one game server of a process only: the one with the lowest id of
/// those which list it, as the original's castle server. Otherwise each game server ran its own copy of the map,
/// and only the players of the one which happened to run the siege saw its gates, statues and machines.
/// </summary>
[TestFixture]
public class CastleSiegeMapHostTests
{
    private const short HomeMapNumber = 0;

    private const short SiegeMapNumber = 30;

    private readonly Dictionary<int, IGameServer> _gameServers = new();

    private readonly List<GameServerInstance> _created = new();

    private IContext _context = null!;

    private InMemoryPersistenceContextProvider _persistence = null!;

    private GameConfiguration _gameConfiguration = null!;

    private GameMapDefinition _homeMap = null!;

    private GameMapDefinition _siegeMap = null!;

    private InProcessMapHostLocator _locator = null!;

    /// <summary>
    /// Sets up a game configuration with a home map and the castle siege map.
    /// </summary>
    [SetUp]
    public void SetUp()
    {
        this._persistence = new InMemoryPersistenceContextProvider();
        this._context = this._persistence.CreateNewContext();
        this._gameConfiguration = this._context.CreateNew<GameConfiguration>();
        this._gameConfiguration.RecoveryInterval = int.MaxValue;
        this._gameConfiguration.MaximumPartySize = 5;
        this._gameConfiguration.ItemDropDuration = TimeSpan.FromMinutes(1);
        this._homeMap = CreateMap(this._context, this._gameConfiguration, HomeMapNumber);
        this._siegeMap = CreateMap(this._context, this._gameConfiguration, SiegeMapNumber);
        this._siegeMap.SafezoneMap = this._homeMap;
        var siege = this._context.CreateNew<CastleSiegeConfiguration>();
        siege.Enabled = true;
        siege.CastleSiegeMapDefinition = this._siegeMap;
        this._gameConfiguration.CastleSiegeConfiguration = siege;

        this._gameServers.Clear();
        this._created.Clear();
        this._locator = new InProcessMapHostLocator(this._gameServers);
    }

    /// <summary>
    /// Disposes the game servers.
    /// </summary>
    [TearDown]
    public async ValueTask TearDownAsync()
    {
        foreach (var server in this._created)
        {
            await server.DisposeAsync().ConfigureAwait(false);
        }
    }

    /// <summary>
    /// Tests that of two game servers listing the castle siege map, the one with the lowest id hosts it, and a player
    /// of the other enters that instance.
    /// </summary>
    [Test]
    public async ValueTask LowestServerHostsTheSiegeMapAsync()
    {
        var second = this.CreateGameServer(2, this._homeMap, this._siegeMap);
        var first = this.CreateGameServer(1, this._homeMap, this._siegeMap);
        var player = await this.CreatePlayerAsync(second).ConfigureAwait(false);

        await this.WarpAsync(player, this._siegeMap).ConfigureAwait(false);

        var hosted = await first.Context.GetMapAsync((ushort)SiegeMapNumber).ConfigureAwait(false);
        Assert.That(hosted, Is.Not.Null);
        Assert.That(player.CurrentMap, Is.SameAs(hosted));
        Assert.That(await second.Context.GetMapAsync((ushort)SiegeMapNumber).ConfigureAwait(false), Is.Null);
    }

    /// <summary>
    /// Tests that the other maps both game servers list stay hosted by each of them.
    /// </summary>
    [Test]
    public async ValueTask OtherMapsStayOnEachServerAsync()
    {
        var second = this.CreateGameServer(2, this._homeMap, this._siegeMap);
        var first = this.CreateGameServer(1, this._homeMap, this._siegeMap);

        var own = await second.Context.GetMapAsync((ushort)HomeMapNumber).ConfigureAwait(false);
        Assert.That(own, Is.Not.Null.And.Not.SameAs(await first.Context.GetMapAsync((ushort)HomeMapNumber).ConfigureAwait(false)));
    }

    /// <summary>
    /// Tests that a world with a single game server hosts the castle siege map as before.
    /// </summary>
    [Test]
    public async ValueTask SingleServerHostsTheSiegeMapAsync()
    {
        var only = this.CreateGameServer(3, this._homeMap, this._siegeMap);
        var player = await this.CreatePlayerAsync(only).ConfigureAwait(false);

        await this.WarpAsync(player, this._siegeMap).ConfigureAwait(false);

        Assert.That(player.CurrentMap, Is.Not.Null.And.SameAs(await only.Context.GetMapAsync((ushort)SiegeMapNumber).ConfigureAwait(false)));
    }

    /// <summary>
    /// Tests that with the castle siege switched off, every game server hosts the map as it lists it.
    /// </summary>
    [Test]
    public async ValueTask DisabledSiegeLeavesTheMapOnEachServerAsync()
    {
        this._gameConfiguration.CastleSiegeConfiguration!.Enabled = false;
        var second = this.CreateGameServer(2, this._homeMap, this._siegeMap);
        this.CreateGameServer(1, this._homeMap, this._siegeMap);

        Assert.That(await second.Context.GetMapAsync((ushort)SiegeMapNumber).ConfigureAwait(false), Is.Not.Null);
    }

    private static GameMapDefinition CreateMap(IContext context, GameConfiguration gameConfiguration, short number)
    {
        var map = context.CreateNew<GameMapDefinition>();
        map.Number = number;
        map.TerrainData = new byte[ushort.MaxValue + 3];
        var spawnGate = context.CreateNew<ExitGate>();
        spawnGate.Map = map;
        spawnGate.X1 = 10;
        spawnGate.Y1 = 10;
        spawnGate.X2 = 13;
        spawnGate.Y2 = 13;
        spawnGate.IsSpawnGate = true;
        map.ExitGates.Add(spawnGate);
        gameConfiguration.Maps.Add(map);
        return map;
    }

    private GameServerInstance CreateGameServer(byte serverId, params GameMapDefinition[] hostedMaps)
    {
        var serverConfiguration = this._context.CreateNew<GameServerConfiguration>();
        foreach (var map in hostedMaps)
        {
            serverConfiguration.Maps.Add(map);
        }

        var serverDefinition = this._context.CreateNew<GameServerDefinition>();
        serverDefinition.ServerID = serverId;
        serverDefinition.ExperienceRate = 1;
        serverDefinition.GameConfiguration = this._gameConfiguration;
        serverDefinition.ServerConfiguration = serverConfiguration;

        var gameServer = new GameServerInstance(
            serverDefinition,
            new Mock<IGuildServer>().Object,
            new Mock<IEventPublisher>().Object,
            new Mock<ILoginServer>().Object,
            this._persistence,
            new Mock<IFriendServer>().Object,
            new NullLoggerFactory(),
            new PlugInManager(null, new NullLoggerFactory(), null, null),
            new ConfigurationChangeMediator(),
            mapHostLocator: this._locator)
        {
            ServerState = ServerState.Started,
        };

        this._gameServers.Add(serverId, gameServer);
        this._created.Add(gameServer);
        return gameServer;
    }

    private async ValueTask<Player> CreatePlayerAsync(GameServerInstance gameServer)
    {
        var player = await PlayerTestHelper.CreatePlayerAsync(gameServer.Context).ConfigureAwait(false);
        Mock.Get(player.SelectedCharacter!.CharacterClass!).Setup(c => c.HomeMap).Returns(this._homeMap);
        return player;
    }

    private async ValueTask WarpAsync(Player player, GameMapDefinition targetMap)
    {
        await player.WarpToAsync(targetMap.ExitGates.First()).ConfigureAwait(false);

        // The test player has no game client which acknowledges the map change, so we do it here.
        await player.ClientReadyAfterMapChangeAsync().ConfigureAwait(false);
    }
}
