using System.Diagnostics.Metrics;
using beveikZinojau.lt.GameRoom;

namespace beveikZinojau.lt.Monitoring;

public sealed class GameMetrics
{
    public const string MeterName = "BeveikZinojau";

    private readonly Counter<long> _roomsCreated;
    private readonly Counter<long> _matchesStarted;

    public GameMetrics(IMeterFactory meterFactory, GameRoomManager rooms)
    {
        Meter meter = meterFactory.Create(MeterName);
        _roomsCreated = meter.CreateCounter<long>("game.rooms.created");
        _matchesStarted = meter.CreateCounter<long>("game.matches.started");
        meter.CreateObservableGauge("game.rooms.active", () => rooms.GetRooms().Count);
    }

    // dont set tags as room codes or usernames.
    public void RoomCreated(string category) =>
    _roomsCreated.Add(1, new KeyValuePair<string, object?>("category", category));

    public void MatchStarted(string category) =>
    _matchesStarted.Add(1, new KeyValuePair<string, object?>("category", category));
}
