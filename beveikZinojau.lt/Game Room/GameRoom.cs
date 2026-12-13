public class GameRoom
{
    private readonly object _sync = new();
    private readonly List<string> _players = new();

    private readonly Dictionary<string, string> _connections = new();
    private string? _hostConnection;
    private MultiplayerMatch? _match;

    public bool TryJoin(string connectionId, string username)
    {
        lock (_sync)
        {
            if (_match?.IsActive == true || _connections.ContainsKey(connectionId) || !TryAddPlayer(username))
                return false;
            _connections.Add(connectionId, username);
            _hostConnection ??= connectionId;
            return true;
        }
    }

    public MultiplayerMatch? StartMatch(string connectionId, int seed, int count)
    {
        lock (_sync)
        {
            if (_hostConnection != connectionId || _match?.IsActive == true || count < 1 || count > 100)
                return null;
            _match = new MultiplayerMatch(seed, count, _connections.Keys);
            return _match;
        }
    }

    public MultiplayerMatch? GetMatch(string connectionId, int seed)
    {
        lock (_sync)
            return _connections.ContainsKey(connectionId) && _match?.Seed == seed ? _match : null;
    }

    public (string? Username, int? CancelledSeed, bool HostLeft) LeaveConnection(string connectionId, string? expectedName = null)
    {
        lock (_sync)
        {
            if (!_connections.TryGetValue(connectionId, out string? name) ||
                (expectedName != null && name != expectedName))
                return (null, null, false);
            _connections.Remove(connectionId);
            RemovePlayer(name);
            int? cancelledSeed = _match?.IsActive == true ? _match.Seed : null;
            if (cancelledSeed.HasValue) _match!.Cancel();
            bool hostLeft = _hostConnection == connectionId;
            // No host promotion in this stage. Remaining clients return to the menu.
            if (hostLeft) _hostConnection = null;
            return (name, cancelledSeed, hostLeft);
        }
    }

    public string Code { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;

    public bool TryAddPlayer(string username)
    {
        lock (_sync)
        {
            if (_players.Contains(username))
                return false;

            _players.Add(username);
            return true;
        }
    }

    public bool RemovePlayer(string username)
    {
        lock (_sync)
        {
            return _players.Remove(username);
        }
    }

    public IReadOnlyList<string> GetCurrentPlayers()
    {
        lock (_sync)
        {
            return _players.ToList();
        }
    }
}