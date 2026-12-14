using beveikZinojau.lt.GameRoom;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Moq;

namespace beveikZinojau.Tests.GameRoomTests;

public class GameRoomAndHubTests
{
    // GameRoom anmd GameRoomManager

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

    private static (GameHub Hub, GameRoomManager Manager, Mock<IGroupManager> GroupsMock, Mock<IClientProxy> GroupProxyMock)
        CreateHub(string connectionId = "conn-1")
    {
        var manager = new GameRoomManager();
        var loggerMock = new Mock<ILogger<GameHub>>();
        var groupsMock = new Mock<IGroupManager>();
        var clientsMock = new Mock<IHubCallerClients>();
        var groupProxyMock = new Mock<IClientProxy>();
        var contextMock = new Mock<HubCallerContext>();

        contextMock.SetupGet(c => c.ConnectionId).Returns(connectionId);
        clientsMock.Setup(c => c.Group(It.IsAny<string>())).Returns(groupProxyMock.Object);
        groupProxyMock
            .Setup(p => p.SendCoreAsync(It.IsAny<string>(), It.IsAny<object?[]>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);

        var hub = new GameHub(manager, loggerMock.Object)
        {
            Groups = groupsMock.Object,
            Clients = clientsMock.Object,
            Context = contextMock.Object
        };

        return (hub, manager, groupsMock, groupProxyMock);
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
}
