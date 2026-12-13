using beveikZinojau.lt.Models;
using beveikZinojau.lt.Models.Records;

public sealed class MultiplayerMatch
{
    private readonly object _sync = new();
    private readonly HashSet<string> _participants;
    private readonly Dictionary<string, string> _names;
    private readonly Dictionary<string, string> _userIds;
    private readonly SemaphoreSlim _outcomeSaveGate = new(1, 1);
    private bool _outcomesSaved;
    public Guid MatchId { get; } = Guid.NewGuid();
    private readonly Dictionary<string, Func<PlayerStats?>> _readStats = new();
    private readonly Dictionary<string, PlayerStats> _scores = new();
    private readonly HashSet<string> _departed = new();
    private long _revision;
    private readonly Dictionary<string, Guid> _sessions = new();
    private readonly Dictionary<int, Round> _rounds = new();
    private int _currentRound = 1;
    private bool _cancelled;
    public int Seed { get; }
    public int QuestionCount { get; }
    public bool IsActive { get { lock (_sync) return !_cancelled && _currentRound <= QuestionCount; } }

    public MultiplayerMatch(int seed, int questionCount, IEnumerable<string> participants, IReadOnlyDictionary<string, string>? names = null,
        IReadOnlyDictionary<string, string>? userIds = null)
    {
        Seed = seed;
        QuestionCount = questionCount;
        _participants = participants.ToHashSet();
        _names = _participants.ToDictionary(id => id,
            id => names is not null && names.TryGetValue(id, out var name) ? name : id);
        _userIds = userIds is null ? new() : userIds
            .Where(pair => _participants.Contains(pair.Key))
            .ToDictionary(pair => pair.Key, pair => pair.Value);
        if (_participants.Count == 0 || questionCount <= 0)
            throw new ArgumentException("A match requires players and questions.");
    }

    private sealed record PlayerRound(MultiplayerTimedQuestion Question, Guid PlayerId, Func<int?> AnsweredCount);

    private sealed class Round
    {
        public Dictionary<string, PlayerRound> Players { get; } = new();
        public HashSet<string> Finished { get; } = new();
        public TaskCompletionSource<DateTime> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<bool> Completed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public Task<DateTime> Prepare(string connectionId, int number, MultiplayerTimedQuestion question,
        Guid playerId, Func<int?> answeredCount, Func<PlayerStats?>? readStats = null)
    {
        lock (_sync)
        {
            CheckParticipant(connectionId);
            if (number != _currentRound || number > QuestionCount || question.RoundNumber != number)
                throw new InvalidOperationException("Invalid round number.");
            if (_sessions.TryGetValue(connectionId, out Guid existing) && existing != question.SessionId)
                throw new InvalidOperationException("Session changed during the match.");
            if (_sessions.Any(pair => pair.Key != connectionId && pair.Value == question.SessionId))
                throw new InvalidOperationException("Session already belongs to another participant.");
            if (!_rounds.TryGetValue(number, out var round))
            {
                round = new Round();
                _rounds.Add(number, round);
            }
            if (round.Players.TryGetValue(connectionId, out var previous))
            {
                if (!ReferenceEquals(previous.Question, question) || previous.PlayerId != playerId)
                    throw new InvalidOperationException("Question changed during the round.");
                return round.Started.Task;
            }
            if (question.HasSharedStart || answeredCount() != number - 1)
                throw new InvalidOperationException("Invalid question or player progress.");

            _sessions[connectionId] = question.SessionId;
            if (readStats is not null) _readStats[connectionId] = readStats;
            round.Players.Add(connectionId, new PlayerRound(question, playerId, answeredCount));
            TryStart(round);
            return round.Started.Task;
        }
    }

    public Task Complete(string connectionId, int number)
    {
        lock (_sync)
        {
            CheckParticipant(connectionId);
            if (!_rounds.TryGetValue(number, out var round) ||
                !round.Players.TryGetValue(connectionId, out var player) || !round.Started.Task.IsCompletedSuccessfully)
                throw new InvalidOperationException("Round has not started.");
            if (round.Completed.Task.IsCompletedSuccessfully)
                return round.Completed.Task;
            if (number != _currentRound || player.AnsweredCount() != number)
                throw new InvalidOperationException("Submit your answer before completing the round.");
            if (round.Finished.Add(connectionId))
            {
                CaptureScore(connectionId);
                _revision++;
            }
            TryComplete(round);
            return round.Completed.Task;
        }
    }

    // Retain a departing player's last recorded progress, but never wait for them again.
    public void RemoveParticipant(string connectionId)
    {
        lock (_sync)
        {
            if (!_participants.Remove(connectionId)) return;
            // Leaving the lobby after the final barrier must not change the result.
            if (_cancelled || _currentRound > QuestionCount) return;
            CaptureScore(connectionId);
            _readStats.Remove(connectionId);
            _departed.Add(connectionId);
            _revision++;
            if (_participants.Count == 0)
            {
                Cancel();
                return;
            }
            if (_rounds.TryGetValue(_currentRound, out var round))
            {
                TryStart(round);
                TryComplete(round);
            }
        }
    }

    public bool HasParticipant(string connectionId)
    {
        lock (_sync) return _participants.Contains(connectionId);
    }

    private void TryStart(Round round)
    {
        if (round.Started.Task.IsCompleted || _participants.Count == 0 ||
            !_participants.All(round.Players.ContainsKey)) return;
        DateTime start = DateTime.UtcNow;
        foreach (var id in _participants)
            round.Players[id].Question.StartTogether(start);
        round.Started.TrySetResult(start);
    }

    private void TryComplete(Round round)
    {
        if (!round.Started.Task.IsCompletedSuccessfully || round.Completed.Task.IsCompleted ||
            _participants.Count == 0 || !_participants.All(round.Finished.Contains)) return;
        _currentRound++;
        _revision++;
        round.Completed.TrySetResult(true);
    }

    private void CaptureScore(string id)
    {
        if (_readStats.TryGetValue(id, out var read) && read() is PlayerStats stats)
            _scores[id] = stats;
    }

    public MultiplayerScoreboard GetScoreboard()
    {
        lock (_sync)
        {
            bool finished = !_cancelled && _currentRound > QuestionCount;
            var rows = _names.Select(pair =>
            {
                _scores.TryGetValue(pair.Key, out var score);
                return new MultiplayerScoreRow(pair.Value, score.Points, score.Answered,
                    score.Correct, score.BestStreak, _departed.Contains(pair.Key), false);
            }).OrderBy(row => row.Left).ThenByDescending(row => row.Points)
              .ThenBy(row => row.Username, StringComparer.Ordinal).ToArray();
            if (finished && rows.Any(row => !row.Left))
            {
                int best = rows.Where(row => !row.Left).Max(row => row.Points);
                rows = rows.Select(row => row with { Winner = !row.Left && row.Points == best }).ToArray();
            }
            return new MultiplayerScoreboard(Seed, _revision, QuestionCount, finished, rows, _outcomesSaved);
        }
    }

    // Only completed matches with at least two original participants count.
    // Account IDs are captured by the hub, not supplied by the browser.
    public IReadOnlyList<MultiplayerOutcome> GetOutcomes()
    {
        lock (_sync)
        {
            if (_cancelled || _currentRound <= QuestionCount || _names.Count < 2)
                return Array.Empty<MultiplayerOutcome>();
            int best = _names.Keys.Where(id => !_departed.Contains(id))
                .Max(id => _scores.GetValueOrDefault(id).Points);
            return _userIds.Select(pair => new MultiplayerOutcome(
                MatchId, pair.Value,
                !_departed.Contains(pair.Key) && _scores.GetValueOrDefault(pair.Key).Points == best,
                _departed.Contains(pair.Key))).ToArray();
        }
    }

    public async Task SaveOutcomesAsync(Func<IReadOnlyList<MultiplayerOutcome>, Task> save)
    {
        await _outcomeSaveGate.WaitAsync();
        try
        {
            lock (_sync)
            {
                if (_outcomesSaved || _cancelled || _currentRound <= QuestionCount) return;
            }
            var outcomes = GetOutcomes();
            if (outcomes.Count > 0) await save(outcomes);
            lock (_sync)
            {
                _outcomesSaved = true;
                _revision++;
            }
        }
        finally { _outcomeSaveGate.Release(); }
    }

    public void Cancel()
    {
        lock (_sync)
        {
            if (_cancelled || _currentRound > QuestionCount) return;
            _cancelled = true;
            _revision++;
            foreach (var round in _rounds.Values)
            {
                round.Started.TrySetCanceled();
                round.Completed.TrySetCanceled();
            }
        }
    }

    private void CheckParticipant(string connectionId)
    {
        if (_cancelled || !_participants.Contains(connectionId))
            throw new InvalidOperationException("Match is unavailable for this player.");
    }
}

public sealed record MultiplayerScoreRow(string Username, int Points, int Answered, int Correct,
    int BestStreak, bool Left, bool Winner);

public sealed record MultiplayerScoreboard(int Seed, long Revision, int QuestionCount,
    bool Finished, IReadOnlyList<MultiplayerScoreRow> Players, bool OutcomesSaved = false);

public sealed record MultiplayerOutcome(Guid MatchId, string UserId, bool Won, bool Left);

