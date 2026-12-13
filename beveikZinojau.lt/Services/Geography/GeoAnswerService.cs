using beveikZinojau.lt.Models.Structs;
using beveikZinojau.lt.Services.ServiceHelpers;
using beveikZinojau.lt.Services.Geography.GeoGameEnum;
using beveikZinojau.lt.Services.Geography.GeoGameRecords;
using Microsoft.Extensions.Caching.Memory;
using beveikZinojau.lt.Services.Geography.GeoGameInterfaces;
using beveikZinojau.lt.Scoring.Geography;
using beveikZinojau.lt.Scoring.StatsAndScoringInterfaces;
using beveikZinojau.lt.Services.Geography.GeoGameModels;

namespace beveikZinojau.lt.Services.Geography;

public class GeoAnswerService : IGeoAnswerService
{
    private readonly IGeoSessionService _sessions;
    private readonly CacheStore<StoredGeoQuestion> _questions;
    private readonly IScoringCalculator _scoring;

    public GeoAnswerService(
        IGeoSessionService sessions,
        IMemoryCache cache,
        IScoringCalculator scoring)
    {
        _sessions = sessions;
        _questions = new(cache, "geo-question");
        _scoring = scoring;
    }

    public (GeoAnswerChecked? Answer, GeoGameError Error) CheckAnswer(Guid sessionId, GeoAnswerRequest request)
    {
        var session = _sessions.GetSession(sessionId);

        if (session is null)
            return (null, GeoGameError.SessionNotFound);

        if (!session.HasPlayer(request.PlayerId))
            return (null, GeoGameError.PlayerNotFound);

        var (question, questionError) = _questions.GetOrError(request.QuestionId, GeoGameError.QuestionNotFound);
        if (question is null) return (null, questionError);

        if (question.SessionId != sessionId)
            return (null, GeoGameError.WrongSession);

        if (session.IsMultiplayer == true && !question.HasSharedStart)
            return (null, GeoGameError.RoundNotFinished);

        if (request.SelectedOptionIndex is int selectedIndex &&
            (selectedIndex < 0 || selectedIndex >= question.Options.Length))
            return (null, GeoGameError.MissingAnswer);

        GeoQuestionRule rule = GeoQuestionRules.For(question.QuestionType);

        if (!question.TryAnswer(
            request.PlayerId,
            request.SelectedOptionIndex,
            rule.TimeLimitSeconds,
            out bool isCorrect,
            out double answerSeconds))
        {
            return (null, GeoGameError.AlreadyAnswered);
        }

        int pointsEarned = _scoring.Calculate(
            isCorrect,
            rule.Difficulty,
            new AnswerTiming(answerSeconds, rule.TimeLimitSeconds)
        );

        var progress = session.RecordAnswerWithStats(
            request.PlayerId,
            isCorrect,
            pointsEarned,
            answerSeconds
        );

        return (new GeoAnswerChecked(
        isCorrect,
        question.CorrectOptionIndex,
        pointsEarned,
        progress.Points)
        {
            CurrentStreak = progress.CurrentStreak,
            BestStreak = progress.BestStreak
        },
        GeoGameError.None);
    }
}
