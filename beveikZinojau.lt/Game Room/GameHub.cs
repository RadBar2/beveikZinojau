using beveikZinojau.lt.Data;
using beveikZinojau.lt.Data.DBClasses;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;
using beveikZinojau.lt.Models;
using beveikZinojau.lt.Models.Records;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using beveikZinojau.lt.Services.Mathematics.MathGameModels;
using beveikZinojau.lt.Services.History;
using beveikZinojau.lt.Services.History.HistoryGameModels;
using beveikZinojau.lt.Services.Accentuation;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameModels;
using Microsoft.AspNetCore.SignalR;
using beveikZinojau.lt.Monitoring;
using Microsoft.Extensions.Caching.Memory;

namespace beveikZinojau.lt.GameRoom;

public class GameHub : Hub
{
    private readonly GameRoomManager _roomManager;
    private readonly ILogger<GameHub> _logger;
    private readonly IMemoryCache? _cache;
    private readonly IServiceScopeFactory? _scopeFactory;
    private readonly GameMetrics? _metrics;

    public GameHub(GameRoomManager roomManager, ILogger<GameHub> logger, IMemoryCache? cache = null,
        IServiceScopeFactory? scopeFactory = null, GameMetrics? metrics = null)
    {
        _roomManager = roomManager;
        _logger = logger;
        _cache = cache;
        _scopeFactory = scopeFactory;
        _metrics = metrics;
    }

    public async Task<string> CreateRoom(string username, string category)
    {
        username = ResolveUsername(username);
        if (category is not ("Geografija" or "Matematika" or "Istorija" or "Lietuvių kalba"))
            throw new HubException("Unknown category.");
        var room = _roomManager.CreateRoom(category);
        if (!room.TryJoin(Context.ConnectionId, username, Context.User?.FindFirstValue(ClaimTypes.NameIdentifier)))
            throw new HubException("Could not create room.");
        await Groups.AddToGroupAsync(Context.ConnectionId, room.Code);
        await Clients.Group(room.Code).SendAsync("PlayerJoined", username);
        _metrics?.RoomCreated(category);
        _logger.LogInformation("Room created: {RoomCode}", room.Code);
        return room.Code;
    }

    public async Task<object?> JoinRoom(string roomCode, string username)
    {
        username = ResolveUsername(username);
        roomCode = roomCode.ToUpperInvariant();
        var room = _roomManager.GetRoom(roomCode);
        if (room is null || !room.TryJoin(Context.ConnectionId, username, Context.User?.FindFirstValue(ClaimTypes.NameIdentifier)))
            return null;
        await Groups.AddToGroupAsync(Context.ConnectionId, roomCode);
        await Clients.Group(roomCode).SendAsync("PlayerJoined", username);
        return new { room.Code, room.Category, Players = room.GetCurrentPlayers() };
    }

    public async Task StartGame(string roomCode, int questionCount, List<string> questionTypes, List<int> levels)
    {
        roomCode = roomCode.ToUpperInvariant();
        var room = _roomManager.GetRoom(roomCode);
        int seed = Random.Shared.Next();
        var match = room?.StartMatch(Context.ConnectionId, seed, questionCount);
        if (match is null)
            throw new HubException("Only the host can start a new match with 1–100 questions.");
        _metrics?.MatchStarted(room!.Category);
        await Clients.Group(roomCode).SendAsync("GameStarted", questionCount, questionTypes, levels, seed);
        await PublishScoreboard(roomCode, match);
    }

    public async Task<object> PrepareRound(string roomCode, int seed, int number,
        Guid sessionId, Guid playerId, Guid questionId)
    {
        var room = _roomManager.GetRoom(roomCode.ToUpperInvariant());
        var match = room?.GetMatch(Context.ConnectionId, seed);
        if (room is null || match is null)
            throw new HubException("Match not found.");
        try
        {
            var (question, answered, readStats) = ResolveQuestion(room.Category, match.QuestionCount, sessionId, playerId, questionId);
            DateTime startedAt = await match.Prepare(Context.ConnectionId, number, question, playerId, answered, readStats)
                .WaitAsync(TimeSpan.FromSeconds(90), Context.ConnectionAborted);
            return new
            {
                StartsAtUnixMs = new DateTimeOffset(startedAt).ToUnixTimeMilliseconds(),
                ServerNowUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
            };
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or OperationCanceledException)
        {
            if (Context.ConnectionAborted.IsCancellationRequested)
                await Leave(room, null);
            else if (ex is TimeoutException && match.HasParticipant(Context.ConnectionId))
            {
                match.Cancel();
                await Clients.Group(room.Code).SendAsync("GameCancelled", "Raundas nutrauktas: nepavyko sulaukti visų žaidėjų.", seed);
            }
            throw new HubException("Could not synchronize the round.");
        }
    }

    public async Task CompleteRound(string roomCode, int seed, int number)
    {
        var room = _roomManager.GetRoom(roomCode.ToUpperInvariant());
        var match = room?.GetMatch(Context.ConnectionId, seed);
        if (room is null || match is null)
            throw new HubException("Match not found.");
        try
        {
            var completion = match.Complete(Context.ConnectionId, number);
            await PublishScoreboard(room.Code, match);
            await completion.WaitAsync(TimeSpan.FromSeconds(90), Context.ConnectionAborted);
        }
        catch (Exception ex) when (ex is InvalidOperationException or TimeoutException or OperationCanceledException)
        {
            if (Context.ConnectionAborted.IsCancellationRequested)
                await Leave(room, null);
            else if (ex is TimeoutException && match.HasParticipant(Context.ConnectionId))
            {
                match.Cancel();
                await Clients.Group(room.Code).SendAsync("GameCancelled", "Raundas nutrauktas: nepavyko sulaukti visų atsakymų.", seed);
            }
            throw new HubException("Could not complete the round.");
        }
    }

    private (MultiplayerTimedQuestion Question, Func<int?> AnsweredCount, Func<PlayerStats?> ReadStats) ResolveQuestion(
        string category, int count, Guid sessionId, Guid playerId, Guid questionId)
    {
        return category switch
        {
            "Geografija" => Resolve<GeoQuestionKey, GameSession<GeoQuestionKey, string>, StoredGeoQuestion>("geo", count, sessionId, playerId, questionId),
            "Matematika" => Resolve<GeoQuestionKey, GameSession<GeoQuestionKey, string>, StoredMathQuestion>("math", count, sessionId, playerId, questionId),
            "Istorija" => Resolve<string, HistorySession, StoredHistoryQuestion>("history", count, sessionId, playerId, questionId),
            "Lietuvių kalba" => Resolve<string, AccentuationSession, StoredAccentuationQuestion>("acc", count, sessionId, playerId, questionId),
            _ => throw new InvalidOperationException("Unknown category.")
        };
    }

    private (MultiplayerTimedQuestion Question, Func<int?> AnsweredCount, Func<PlayerStats?> ReadStats) Resolve<TKey, TSession, TQuestion>(
        string prefix, int count, Guid sessionId, Guid playerId, Guid questionId)
        where TKey : notnull, IEquatable<TKey>
        where TSession : GameSession<TKey>
        where TQuestion : MultiplayerTimedQuestion
    {
        if (_cache is null || !_cache.TryGetValue($"{prefix}-session:{sessionId}", out TSession? session) ||
            session is null || session.IsMultiplayer != true || session.QuestionCount != count || !session.HasPlayer(playerId) ||
            !_cache.TryGetValue($"{prefix}-question:{questionId}", out TQuestion? question) ||
            question is null || question.SessionId != sessionId)
            throw new InvalidOperationException("Invalid multiplayer session or question.");
        // Account-backed sessions must match the authenticated hub user.
        if (session.UserId != Context.User?.FindFirstValue(ClaimTypes.NameIdentifier))
            throw new InvalidOperationException("Session belongs to another user.");
        return (question, () => session.GetPlayerStats(playerId)?.Answered, () => session.GetPlayerStats(playerId));
    }

    public async Task LeaveRoom(string roomCode, string username)
    {
        var room = _roomManager.GetRoom(roomCode.ToUpperInvariant());
        if (room is not null)
            await Leave(room, username);
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        foreach (var room in _roomManager.GetRooms())
            await Leave(room, null);
        await base.OnDisconnectedAsync(exception);
    }

    private async Task Leave(GameRoom room, string? expectedName)
    {
        var (name, newHost, empty, match) = room.LeaveConnection(Context.ConnectionId, expectedName);
        if (name is null) return;
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, room.Code);
        await Clients.Group(room.Code).SendAsync("PlayerLeft", name);
        if (empty)
        {
            _roomManager.CloseRoom(room.Code);
            return;
        }
        if (newHost is not null)
            await Clients.Group(room.Code).SendAsync("HostChanged", newHost);
        if (match is not null)
            await PublishScoreboard(room.Code, match);
    }

    private string ResolveUsername(string supplied)
    {
        string name = (Context.User?.Identity?.IsAuthenticated == true
            ? Context.User.Identity.Name ?? supplied : supplied).Trim();
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100)
            throw new HubException("Invalid username.");
        return name;
    }

    public async Task<MultiplayerScoreboard> GetScoreboard(string roomCode, int seed)
    {
        var room = _roomManager.GetRoom(roomCode.ToUpperInvariant());
        var match = room?.GetMatch(Context.ConnectionId, seed);
        if (match is null)
            throw new HubException("Match not found.");
        await PersistOutcomes(match);
        return match.GetScoreboard();
    }

    private async Task PublishScoreboard(string roomCode, MultiplayerMatch match)
    {
        await PersistOutcomes(match);
        await Clients.Group(roomCode).SendAsync("ScoreboardUpdated", match.GetScoreboard());
    }

    private async Task PersistOutcomes(MultiplayerMatch match)
    {
        if (_scopeFactory is null || !match.GetScoreboard().Finished) return;
        try
        {
            await match.SaveOutcomesAsync(async outcomes =>
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var existing = await db.MultiplayerOutcomes
                    .Where(o => o.MatchId == match.MatchId)
                    .Select(o => o.UserId).ToListAsync();
                foreach (var outcome in outcomes.Where(o => !existing.Contains(o.UserId)))
                    db.MultiplayerOutcomes.Add(new AppMultiplayerOutcome
                    {
                        MatchId = outcome.MatchId,
                        UserId = outcome.UserId,
                        Won = outcome.Won,
                        Left = outcome.Left
                    });
                await db.SaveChangesAsync();
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not save multiplayer outcomes for {MatchId}", match.MatchId);
            // Game results are still shown. The next scoreboard request can retry.
        }
    }
}
