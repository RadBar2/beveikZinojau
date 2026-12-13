using System.Globalization;

namespace beveikZinojau.lt.Services.Geography.GeoGameModels;

public class StoredGeoQuestion
{
    private readonly object _sync = new();
    private readonly HashSet<Guid> _answeredPlayers = new();

    public Guid SessionId { get; init; }

    public string QuestionType { get; init; } = string.Empty;
    public string[] Options { get; init; } = Array.Empty<string>();
    public int CorrectOptionIndex { get; init; }


    public DateTime ServedAt { get; init; } = DateTime.UtcNow;
    public bool TryAnswer(
        Guid playerId,
        int? selectedOptionIndex,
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

            isCorrect = selectedOptionIndex.HasValue && elapsed <= timeLimitSeconds && selectedOptionIndex.Value == CorrectOptionIndex;
            return true;
        }
    }
}
