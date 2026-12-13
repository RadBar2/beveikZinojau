using beveikZinojau.lt.Data.DBClasses;
using beveikZinojau.lt.Scoring.Geography;
using beveikZinojau.lt.Scoring.StatsAndScoringInterfaces;
using beveikZinojau.lt.Services.Geography.GeoGameEnum;
using beveikZinojau.lt.Services.Geography.GeoGameInterfaces;
using beveikZinojau.lt.Services.Geography.GeoGameRecords;

namespace beveikZinojau.lt.Services.Geography;

public class GeoResultService : IGeoResultService
{
    private readonly IGeoSessionService _sessions;
    private readonly IStatsTracker _statsTracker;

    public GeoResultService(
        IGeoSessionService sessions,
        IStatsTracker statsTracker)
    {
        _sessions = sessions;
        _statsTracker = statsTracker;
    }

    public async Task<(GeoGameResult? Result, GeoGameError Error)>
    GetResultAsync(Guid sessionId, Guid playerId)
    {
        var session = _sessions.GetSession(sessionId);

        if (session is null)
            return (null, GeoGameError.SessionNotFound);

        var stats = session.GetPlayerStats(playerId);

        if (stats is null)
            return (null, GeoGameError.PlayerNotFound);

        var (answered, correct, points, totalSeconds) = stats.Value;

        if (answered < session.QuestionCount)
            return (null, GeoGameError.RoundNotFinished);
        if (session.UserId is not null && session.TryMarkSaved(playerId))
        {
            try
            {
                int categoryId = await _statsTracker.GetOrCreateCategoryIdAsync(
                    GeoQuestionRules.CategoryName);

                await _statsTracker.RecordGameAsync(new AppGameResults
                {
                    UserId = session.UserId,
                    CategoryId = categoryId,
                    // A round mixes difficulties, so store the hardest selected type
                    Difficulty = session.Categories.Max(t => GeoQuestionRules.For(t).Difficulty),
                    Score = points,
                    QuestionsAnswered = answered,
                    CorrectAnswers = correct,
                    TotalAnswerTimeSeconds = totalSeconds,
                    BestStreak = stats.Value.BestStreak,
                    IsMultiplayer = session.IsMultiplayer
                });
            }
            catch
            {
                // Let the next request try saving again
                session.UnmarkSaved(playerId);
                throw;
            }
        }

        double accuracy = Math.Round(
            (double)correct / answered * 100, 1
        );

        GeoGameResult result = new(
            session.QuestionCount,
            correct,
            answered - correct,
            accuracy,
            points,
            session.UserId is not null
        )
        {
            BestStreak = stats.Value.BestStreak
        };

        return (result, GeoGameError.None);
    }
}
