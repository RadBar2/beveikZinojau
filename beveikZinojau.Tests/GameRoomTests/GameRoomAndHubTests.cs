using System.Security.Claims;
using beveikZinojau.lt.Data;
using beveikZinojau.lt.Data.DBClasses;
using beveikZinojau.lt.GameRoom;
using beveikZinojau.lt.Models;
using beveikZinojau.lt.Models.Enums;
using beveikZinojau.lt.Services.Accentuation;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameModels;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using beveikZinojau.lt.Services.History;
using beveikZinojau.lt.Services.History.HistoryGameModels;
using beveikZinojau.lt.Services.Mathematics.MathGameModels;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;

namespace beveikZinojau.Tests.GameRoomTests;

public class GameRoomAndHubTests
{
    // GameRoom and GameRoomManager

    [Fact]
    public void GameRoom_AddRemoveAndSnapshot_WorksSafely()
    {
        var room = new GameRoom { Code = "ABC123", Category = "Geografija" };

        Assert.True(room.TryAddPlayer("Greta"));
        Assert.False(room.TryAddPlayer("Greta")); // duplicate rejected
        Assert.True(room.TryAddPlayer("Rokas"));

        var snapshot = room.GetCurrentPlayers();
        Assert.Equal(["Greta", "Rokas"], snapshot);

        Assert.True(room.RemovePlayer("Greta"));
        Assert.False(room.RemovePlayer("Greta"));
        Assert.Equal(["Rokas"], room.GetCurrentPlayers());
        // Earlier snapshot is unaffected (proves it's a copy)
        Assert.Equal(2, snapshot.Count);
    }

    [Fact]
    public void GameRoomManager_CreateJoinRemoveAndMissingRoom_Works()
    {
        var manager = new GameRoomManager();

        var room = manager.CreateRoom("Istorija");
        Assert.Equal(6, room.Code.Length);
        Assert.Equal("Istorija", room.Category);
        Assert.Same(room, manager.GetRoom(room.Code));

        Assert.True(manager.AddPlayer(room.Code, "Greta"));
        Assert.False(manager.AddPlayer(room.Code, "Greta"));
        Assert.True(manager.RemovePlayer(room.Code, "Greta"));

        Assert.Null(manager.GetRoom("NOPE00"));
        Assert.False(manager.AddPlayer("NOPE00", "Greta"));
        Assert.False(manager.RemovePlayer("NOPE00", "Greta"));
    }

    [Fact]
    public void GameRoomManager_ConcurrentOperations_AreThreadSafe()
    {
        var manager = new GameRoomManager();
        var room = manager.CreateRoom("Matematika");

        Parallel.For(0, 50, i =>
        {
            manager.CreateRoom("Geografija");
            manager.AddPlayer(room.Code, $"Player{i}");
            _ = room.GetCurrentPlayers();
        });

        Assert.Equal(50, room.GetCurrentPlayers().Count);
    }

    // GameHub (with Moq SignalR mocks)

    private static (
        GameHub Hub,
        GameRoomManager Manager,
        Mock<IGroupManager> GroupsMock,
        Mock<IClientProxy> GroupProxyMock)
        CreateHub(
            string connectionId = "conn-1",
            GameRoomManager? manager = null,
            IMemoryCache? cache = null,
            IServiceScopeFactory? scopeFactory = null,
            ClaimsPrincipal? user = null,
            Mock<IGroupManager>? groupsMock = null,
            Mock<IClientProxy>? groupProxyMock = null)
    {
        manager ??= new GameRoomManager();
        var loggerMock = new Mock<ILogger<GameHub>>();
        groupsMock ??= new Mock<IGroupManager>();
        var clientsMock = new Mock<IHubCallerClients>();
        bool isNewProxy = groupProxyMock is null;
        groupProxyMock ??= new Mock<IClientProxy>();
        var contextMock = new Mock<HubCallerContext>();

        contextMock.SetupGet(c => c.ConnectionId).Returns(connectionId);
        contextMock.SetupGet(c => c.ConnectionAborted).Returns(CancellationToken.None);
        contextMock.SetupGet(c => c.User).Returns(user);

        clientsMock.Setup(c => c.Group(It.IsAny<string>())).Returns(groupProxyMock.Object);
        if (isNewProxy)
        {
            groupProxyMock
                .Setup(p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
        }

        var hub = new GameHub(manager, loggerMock.Object, cache, scopeFactory)
        {
            Groups = groupsMock.Object,
            Clients = clientsMock.Object,
            Context = contextMock.Object
        };

        return (hub, manager, groupsMock, groupProxyMock);
    }

    private static ClaimsPrincipal CreateUser(string userId, string username)
    {
        var identity = new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, userId),
            new Claim(ClaimTypes.Name, username)
        ], "TestAuth");
        return new ClaimsPrincipal(identity);
    }

    [Fact]
    public async Task GameHub_CreateJoinStartLeaveRoom_BroadcastsExpectedEvents()
    {
        var (hub, manager, groupsMock, groupProxyMock) = CreateHub("conn-1");

        // CreateRoom
        string code = await hub.CreateRoom("Greta", "Geografija");
        Assert.NotNull(manager.GetRoom(code));
        groupsMock.Verify(g => g.AddToGroupAsync("conn-1", code, default), Times.Once);
        groupProxyMock.Verify(p => p.SendCoreAsync(
            "PlayerJoined",
            It.Is<object?[]>(a => a.Length == 1 && (string?)a[0] == "Greta"),
            default), Times.Once);

        // JoinRoom - missing room returns null
        Assert.Null(await hub.JoinRoom("ZZZZZZ", "Rokas"));

        // JoinRoom - duplicate player returns null
        Assert.Null(await hub.JoinRoom(code.ToLower(), "Greta"));

        // A second browser has its own SignalR connection.
        var hostContext = hub.Context;
        var guestContext = new Mock<HubCallerContext>();
        guestContext.SetupGet(c => c.ConnectionId).Returns("conn-2");
        hub.Context = guestContext.Object;

        // JoinRoom - valid player succeeds
        var joined = await hub.JoinRoom(code.ToLower(), "Rokas");
        Assert.NotNull(joined);

        // Only the host can start the match.
        await Assert.ThrowsAsync<HubException>(() => hub.StartGame(code, 5, ["capital"], [1]));
        hub.Context = hostContext;

        // StartGame
        await hub.StartGame(code, 5, ["capital"], [1]);
        groupProxyMock.Verify(p => p.SendCoreAsync(
            "GameStarted",
            It.Is<object?[]>(a => a.Length == 4 && (int)a[0]! == 5),
            default), Times.Once);

        hub.Context = guestContext.Object;
        // LeaveRoom - unknown player does nothing
        await hub.LeaveRoom(code, "Ghost");
        groupsMock.Verify(g => g.RemoveFromGroupAsync(It.IsAny<string>(), It.IsAny<string>(), default), Times.Never);

        // LeaveRoom - valid player leaves and broadcasts
        await hub.LeaveRoom(code.ToLower(), "Rokas");
        groupsMock.Verify(g => g.RemoveFromGroupAsync("conn-2", code, default), Times.Once);
        groupProxyMock.Verify(p => p.SendCoreAsync(
            "PlayerLeft",
            It.Is<object?[]>(a => a.Length == 1 && (string?)a[0] == "Rokas"),
            default), Times.Once);
    }

    [Fact]
    public async Task GameHub_CreateRoom_InvalidInputsAndAuthenticatedUser_BehaveAsExpected()
    {
        var (hub, _, _, _) = CreateHub("conn-1");

        // Invalid category and invalid usernames throw HubException
        await Assert.ThrowsAsync<HubException>(() => hub.CreateRoom("Greta", "Biologija"));
        await Assert.ThrowsAsync<HubException>(() => hub.CreateRoom("   ", "Geografija"));
        await Assert.ThrowsAsync<HubException>(() => hub.CreateRoom(new string('a', 101), "Geografija"));

        // Authenticated user uses identity name instead of supplied username
        var (authHub, _, _, authProxy) = CreateHub("conn-auth", user: CreateUser("u1", "AuthGreta"));
        string code = await authHub.CreateRoom("IgnoredName", "Matematika");
        Assert.Equal(6, code.Length);
        authProxy.Verify(p => p.SendCoreAsync(
            "PlayerJoined",
            It.Is<object?[]>(a => a.Length == 1 && (string?)a[0] == "AuthGreta"),
            default), Times.Once);
    }

    [Fact]
    public async Task GameHub_OnDisconnectedAsync_TransfersHostAndClosesEmptyRoom()
    {
        var manager = new GameRoomManager();
        var (hostHub, _, _, groupProxyMock) = CreateHub("conn-1", manager);
        var (guestHub, _, _, _) = CreateHub("conn-2", manager, groupProxyMock: groupProxyMock);

        string code = await hostHub.CreateRoom("Host", "Istorija");
        Assert.NotNull(await guestHub.JoinRoom(code, "Guest"));

        // Host disconnects -> guest becomes the new host
        await hostHub.OnDisconnectedAsync(null);
        groupProxyMock.Verify(p => p.SendCoreAsync(
            "PlayerLeft",
            It.Is<object?[]>(a => a.Length == 1 && (string?)a[0] == "Host"),
            default), Times.Once);
        groupProxyMock.Verify(p => p.SendCoreAsync(
            "HostChanged",
            It.Is<object?[]>(a => a.Length == 1 && (string?)a[0] == "Guest"),
            default), Times.Once);
        Assert.NotNull(manager.GetRoom(code));

        // Last player disconnects -> room is closed
        await guestHub.OnDisconnectedAsync(null);
        Assert.Null(manager.GetRoom(code));
    }

    [Fact]
    public async Task GameHub_PrepareCompleteAndScoreboard_MissingOrInvalidState_ThrowsHubException()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var groupProxyMock = new Mock<IClientProxy>();
        int seed = 0;
        groupProxyMock
            .Setup(p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
            .Callback<string, object?[], CancellationToken>((method, args, _) =>
            {
                if (method == "GameStarted")
                    seed = (int)args[3]!;
            })
            .Returns(Task.CompletedTask);

        var (hub, _, _, _) = CreateHub("conn-1", cache: cache, groupProxyMock: groupProxyMock);

        // Unknown room throws Match not found
        await Assert.ThrowsAsync<HubException>(() =>
            hub.PrepareRound("NOPE00", 1, 1, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));
        await Assert.ThrowsAsync<HubException>(() => hub.CompleteRound("NOPE00", 1, 1));
        await Assert.ThrowsAsync<HubException>(() => hub.GetScoreboard("NOPE00", 1));

        string code = await hub.CreateRoom("Greta", "Geografija");
        await hub.StartGame(code, 1, ["capital"], []);

        // Missing cache entry -> Could not synchronize
        await Assert.ThrowsAsync<HubException>(() =>
            hub.PrepareRound(code, seed, 1, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid()));

        // Session belongs to a different user -> Could not synchronize
        var otherSession = new GameSession<GeoQuestionKey, string>(1, ["capital"], userId: "other-user", isMultiplayer: true);
        Guid otherPlayerId = otherSession.AddPlayer();
        Guid otherSessionId = Guid.NewGuid();
        Guid otherQuestionId = Guid.NewGuid();
        cache.Set($"geo-session:{otherSessionId}", otherSession);
        cache.Set($"geo-question:{otherQuestionId}", new StoredGeoQuestion { SessionId = otherSessionId, RoundNumber = 1 });

        await Assert.ThrowsAsync<HubException>(() =>
            hub.PrepareRound(code, seed, 1, otherSessionId, otherPlayerId, otherQuestionId));

        // CompleteRound before PrepareRound -> Could not complete
        await Assert.ThrowsAsync<HubException>(() => hub.CompleteRound(code, seed, 1));
    }

    [Theory]
    [InlineData("Geografija")]
    [InlineData("Matematika")]
    [InlineData("Istorija")]
    [InlineData("Lietuvių kalba")]
    public async Task GameHub_PrepareCompleteAndGetScoreboard_WorksForAllCategories(string category)
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var groupProxyMock = new Mock<IClientProxy>();
        int seed = 0;
        groupProxyMock
            .Setup(p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
            .Callback<string, object?[], CancellationToken>((method, args, _) =>
            {
                if (method == "GameStarted")
                    seed = (int)args[3]!;
            })
            .Returns(Task.CompletedTask);

        var (hub, _, _, _) = CreateHub("conn-1", cache: cache, groupProxyMock: groupProxyMock);
        string code = await hub.CreateRoom("Greta", category);
        await hub.StartGame(code, 1, ["add"], [1]);

        Guid sessionId = Guid.NewGuid();
        Guid questionId = Guid.NewGuid();
        Guid playerId;
        Action recordAnswer;

        switch (category)
        {
            case "Geografija":
                var geoSession = new GameSession<GeoQuestionKey, string>(1, ["capital"], null, isMultiplayer: true);
                playerId = geoSession.AddPlayer();
                cache.Set($"geo-session:{sessionId}", geoSession);
                cache.Set($"geo-question:{questionId}", new StoredGeoQuestion { SessionId = sessionId, RoundNumber = 1 });
                recordAnswer = () => geoSession.RecordAnswer(playerId, true, 100, 2.0);
                break;
            case "Matematika":
                var mathSession = new GameSession<GeoQuestionKey, string>(1, ["add"], null, isMultiplayer: true);
                playerId = mathSession.AddPlayer();
                cache.Set($"math-session:{sessionId}", mathSession);
                cache.Set($"math-question:{questionId}", new StoredMathQuestion { SessionId = sessionId, RoundNumber = 1 });
                recordAnswer = () => mathSession.RecordAnswer(playerId, true, 100, 2.0);
                break;
            case "Istorija":
                var historySession = new HistorySession(1, "world", "all", DifficultyLevel.Easy, null, isMultiplayer: true);
                playerId = historySession.AddPlayer();
                cache.Set($"history-session:{sessionId}", historySession);
                cache.Set($"history-question:{questionId}", new StoredHistoryQuestion { SessionId = sessionId, RoundNumber = 1 });
                recordAnswer = () => historySession.RecordAnswer(playerId, true, 100, 2.0);
                break;
            default:
                var accSession = new AccentuationSession(1, [1], null, seed: 1, isMultiplayer: true);
                playerId = accSession.AddPlayer();
                cache.Set($"acc-session:{sessionId}", accSession);
                cache.Set($"acc-question:{questionId}", new StoredAccentuationQuestion { SessionId = sessionId, RoundNumber = 1 });
                recordAnswer = () => accSession.RecordAnswer(playerId, true, 100, 2.0);
                break;
        }

        object timing = await hub.PrepareRound(code, seed, 1, sessionId, playerId, questionId);
        Assert.NotNull(timing);

        recordAnswer();
        await hub.CompleteRound(code, seed, 1);

        var scoreboard = await hub.GetScoreboard(code, seed);
        Assert.True(scoreboard.Finished);
        Assert.Single(scoreboard.Players);
        Assert.Equal(100, scoreboard.Players[0].Points);
    }

    [Fact]
    public async Task GameHub_PersistOutcomes_SavesAndHandlesDbErrorsGracefully()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        db.Users.AddRange(
            new AppUser { Id = "u1", UserName = "Jonas" },
            new AppUser { Id = "u2", UserName = "Ona" });
        await db.SaveChangesAsync();

        var scopeFactoryMock = new Mock<IServiceScopeFactory>();
        var failingScopeFactoryMock = new Mock<IServiceScopeFactory>();
        failingScopeFactoryMock.Setup(f => f.CreateScope()).Throws(new InvalidOperationException("DB down"));

        var serviceProviderMock = new Mock<IServiceProvider>();
        serviceProviderMock.Setup(sp => sp.GetService(typeof(AppDbContext))).Returns(db);
        var scopeMock = new Mock<IServiceScope>();
        scopeMock.SetupGet(s => s.ServiceProvider).Returns(serviceProviderMock.Object);
        scopeFactoryMock.Setup(f => f.CreateScope()).Returns(scopeMock.Object);

        using var cache = new MemoryCache(new MemoryCacheOptions());
        var manager = new GameRoomManager();
        var groupProxyMock = new Mock<IClientProxy>();
        int seed = 0;
        groupProxyMock
            .Setup(p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
            .Callback<string, object?[], CancellationToken>((method, args, _) =>
            {
                if (method == "GameStarted")
                    seed = (int)args[3]!;
            })
            .Returns(Task.CompletedTask);

        // First hub uses failing scope factory -> match finishes, error is caught and logged
        var (hub1, _, _, _) = CreateHub("c1", manager, cache, failingScopeFactoryMock.Object, CreateUser("u1", "Jonas"), groupProxyMock: groupProxyMock);
        var (hub2, _, _, _) = CreateHub("c2", manager, cache, scopeFactoryMock.Object, CreateUser("u2", "Ona"), groupProxyMock: groupProxyMock);

        string code = await hub1.CreateRoom("Jonas", "Lietuvių kalba");
        Assert.NotNull(await hub2.JoinRoom(code, "Ona"));
        await hub1.StartGame(code, 1, [], [1]);

        var s1 = new AccentuationSession(1, [1], "u1", seed: 1, isMultiplayer: true);
        var s2 = new AccentuationSession(1, [1], "u2", seed: 1, isMultiplayer: true);
        Guid p1 = s1.AddPlayer();
        Guid p2 = s2.AddPlayer();
        Guid sid1 = Guid.NewGuid(), sid2 = Guid.NewGuid();
        Guid qid1 = Guid.NewGuid(), qid2 = Guid.NewGuid();
        cache.Set($"acc-session:{sid1}", s1);
        cache.Set($"acc-session:{sid2}", s2);
        cache.Set($"acc-question:{qid1}", new StoredAccentuationQuestion { SessionId = sid1, RoundNumber = 1 });
        cache.Set($"acc-question:{qid2}", new StoredAccentuationQuestion { SessionId = sid2, RoundNumber = 1 });

        await Task.WhenAll(
            hub1.PrepareRound(code, seed, 1, sid1, p1, qid1),
            hub2.PrepareRound(code, seed, 1, sid2, p2, qid2));

        s1.RecordAnswer(p1, true, 120, 2.0);
        s2.RecordAnswer(p2, false, 0, 5.0);

        await Task.WhenAll(
            hub1.CompleteRound(code, seed, 1),
            hub2.CompleteRound(code, seed, 1));

        // hub1 caught the DB exception without crashing; hub2 saves outcomes cleanly
        var board = await hub2.GetScoreboard(code, seed);
        Assert.True(board.Finished);
        Assert.True(board.OutcomesSaved);

        var savedOutcomes = await db.MultiplayerOutcomes.ToListAsync();
        Assert.Equal(2, savedOutcomes.Count);
        Assert.True(savedOutcomes.Single(o => o.UserId == "u1").Won);
        Assert.False(savedOutcomes.Single(o => o.UserId == "u2").Won);
    }
}