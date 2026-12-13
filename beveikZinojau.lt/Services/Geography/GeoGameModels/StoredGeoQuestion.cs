using beveikZinojau.lt.Models;
using System.Globalization;

namespace beveikZinojau.lt.Services.Geography.GeoGameModels
{
    public class StoredGeoQuestion : MultiplayerTimedQuestion
    {
        private readonly object sync = new();
        private readonly HashSet<Guid> answeredPlayers = new();


        public string QuestionType { get; init; } = string.Empty;
        public string[] Options { get; init; } = Array.Empty<string>();
        public int CorrectOptionIndex { get; init; }

        public bool TryAnswer(
            Guid playerId,
            int? selectedOptionIndex,
            double timeLimitSeconds,
            out bool isCorrect,
            out double answerSeconds)
        {
            lock (sync)
            {
                if (!answeredPlayers.Add(playerId))
                {
                    isCorrect = false;
                    answerSeconds = 0;
                    return false;
                }

                double elapsed = Math.Max(0, (DateTime.UtcNow - EffectiveServedAt).TotalSeconds);

                answerSeconds = Math.Min(elapsed, timeLimitSeconds);

                isCorrect = selectedOptionIndex.HasValue && elapsed <= timeLimitSeconds && selectedOptionIndex.Value == CorrectOptionIndex;
                return true;
            }
        }
    }
}
