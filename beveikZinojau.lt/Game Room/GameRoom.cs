namespace beveikZinojau.lt.GameRoom;

public class GameRoom
{
    private readonly object _sync = new();
    private readonly List<string> _players = new();

    private readonly Dictionary<string, string> _connections = new();
    private readonly Dictionary<string, string> _userIds = new();
    private string? _hostConnection;
    private MultiplayerMatch? _match;
    private bool _closed;

    public bool TryJoin(string connectionId, string username, string? userId = null)
    {
        lock (_sync)
        {
            if (_closed || _match?.IsActive == true || _connections.ContainsKey(connectionId) ||
                (userId is not null && _userIds.ContainsValue(userId)) || !TryAddPlayer(username))
                return false;
            _connections.Add(connectionId, username);
            if (userId is not null) _userIds.Add(connectionId, userId);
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
            _match = new MultiplayerMatch(seed, count, _connections.Keys, _connections, _userIds);
            return _match;
        }
    }

    public MultiplayerMatch? GetMatch(string connectionId, int seed)
    {
        lock (_sync)
            return _connections.ContainsKey(connectionId) && _match?.Seed == seed ? _match : null;
    }

    public (string? Username, string? NewHost, bool Empty, MultiplayerMatch? Match) LeaveConnection(
        string connectionId, string? expectedName = null)
    {
        lock (_sync)
        {
            if (!_connections.TryGetValue(connectionId, out string? name) ||
                (expectedName != null && name != expectedName))
                return (null, null, false, null);
            _connections.Remove(connectionId);
            _userIds.Remove(connectionId);
            RemovePlayer(name);
            _match?.RemoveParticipant(connectionId);
            string? newHost = null;
            if (_hostConnection == connectionId)
            {
                _hostConnection = _connections.Keys.FirstOrDefault();
                if (_hostConnection is not null) newHost = _connections[_hostConnection];
            }
            bool empty = _connections.Count == 0;
            if (empty) _closed = true;
            return (name, newHost, empty, _match);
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
