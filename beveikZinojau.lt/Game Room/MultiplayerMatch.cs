using beveikZinojau.lt.Models;

public sealed class MultiplayerMatch
{
    private readonly object _sync = new();
    private readonly HashSet<string> _participants;
    private readonly Dictionary<string, Guid> _sessions = new();
    private readonly Dictionary<int, Round> _rounds = new();
    private int _currentRound = 1;
    private bool _cancelled;
    public int Seed { get; }
    public int QuestionCount { get; }
    public bool IsActive { get { lock (_sync) return !_cancelled && _currentRound <= QuestionCount; } }

    public MultiplayerMatch(int seed, int questionCount, IEnumerable<string> participants)
    {
        Seed = seed;
        QuestionCount = questionCount;
        _participants = participants.ToHashSet();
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
        Guid playerId, Func<int?> answeredCount)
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
            round.Players.Add(connectionId, new PlayerRound(question, playerId, answeredCount));
            if (round.Players.Count == _participants.Count)
            {
                DateTime start = DateTime.UtcNow;
                foreach (var player in round.Players.Values)
                    player.Question.StartTogether(start);
                round.Started.TrySetResult(start);
            }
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
            round.Finished.Add(connectionId);
            if (round.Finished.Count == _participants.Count)
            {
                _currentRound++;
                round.Completed.TrySetResult(true);
            }
            return round.Completed.Task;
        }
    }

    public void Cancel()
    {
        lock (_sync)
        {
            _cancelled = true;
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