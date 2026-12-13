using beveikZinojau.lt.Models.Enums;

namespace beveikZinojau.lt.Services.History.HistoryGameModels;

public class StoredHistoryQuestion
{
    private readonly object _sync = new();
    private readonly HashSet<Guid> _answeredPlayers = new();

    public Guid SessionId { get; init; }
    public DifficultyLevel Difficulty { get; init; }
    public IReadOnlyList<HistoryEvent> CorrectEvents { get; init; } = Array.Empty<HistoryEvent>();

    public DateTime ServedAt { get; init; } = DateTime.UtcNow;

    public bool TryAnswer(
        Guid playerId,
        IReadOnlyList<string>? orderedEventIds,
        double timeLimitSeconds,
        out bool isCorrect,
        out double answerSeconds)
    {
        lock (_sync)
        {
            if (!_answeredPlayers.Add(playerId))
            {
                isCorrect = false;
                answerSeconds = 0;
                return false;
            }

            double elapsed = Math.Max(0, (DateTime.UtcNow - ServedAt).TotalSeconds);
            answerSeconds = Math.Min(elapsed, timeLimitSeconds);

            // Check if submission matches the correct chronological order within time limit
            if (orderedEventIds is null ||
                orderedEventIds.Count != CorrectEvents.Count ||
                elapsed > timeLimitSeconds)
            {
                isCorrect = false;
            }
            else
            {
                var correctIds = CorrectEvents.Select(e => e.Id).ToList();
                isCorrect = orderedEventIds.SequenceEqual(correctIds);
            }

            return true;
        }
    }
}
