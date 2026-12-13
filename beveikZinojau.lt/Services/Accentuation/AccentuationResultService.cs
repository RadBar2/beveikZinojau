using beveikZinojau.lt.Data.DBClasses;
using beveikZinojau.lt.Scoring.Accentuation;
using beveikZinojau.lt.Scoring.StatsAndScoringInterfaces;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameEnum;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameInterfaces;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameRecords;

namespace beveikZinojau.lt.Services.Accentuation;

public class AccentuationResultService : IAccentuationResultService
{
    private readonly IAccentuationSessionService _sessions;
    private readonly IStatsTracker _statsTracker;

    public AccentuationResultService(
        IAccentuationSessionService sessions,
        IStatsTracker statsTracker)
    {
        _sessions = sessions;
        _statsTracker = statsTracker;
    }

    public async Task<(AccentuationGameResult? Result, AccentuationGameError Error)> GetResultAsync(
        Guid sessionId,
        Guid playerId)
    {
        var session = _sessions.GetSession(sessionId);

        if (session is null)
            return (null, AccentuationGameError.SessionNotFound);

        var stats = session.GetPlayerStats(playerId);
        if (stats is null)
            return (null, AccentuationGameError.PlayerNotFound);

        var (answered, correct, points, totalSeconds) = stats.Value;

        if (answered < session.QuestionCount)
            return (null, AccentuationGameError.RoundNotFinished);

        if (session.UserId is not null && session.TryMarkSaved(playerId))
        {
            try
            {
                int categoryId = await _statsTracker.GetOrCreateCategoryIdAsync(
                    AccentuationQuestionRules.CategoryName);

                await _statsTracker.RecordGameAsync(new AppGameResults
                {
                    UserId = session.UserId,
                    CategoryId = categoryId,
                    Difficulty = session.Categories.Max(AccentuationQuestionRules.GetDifficultyForLevel),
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
                session.UnmarkSaved(playerId);
                throw;
            }
        }

        double accuracy = Math.Round((double)correct / answered * 100, 1);

        AccentuationGameResult result = new(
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

        return (result, AccentuationGameError.None);
    }
}
