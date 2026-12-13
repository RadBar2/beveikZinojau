using beveikZinojau.lt.Data.DBClasses;
using beveikZinojau.lt.Exceptions;
using beveikZinojau.lt.Models.Structs;
using beveikZinojau.lt.Scoring.History;
using beveikZinojau.lt.Scoring.StatsAndScoringInterfaces;
using beveikZinojau.lt.Services.History.HistoryGameEnum;
using beveikZinojau.lt.Services.History.HistoryGameInterfaces;
using beveikZinojau.lt.Services.History.HistoryGameModels;
using beveikZinojau.lt.Services.History.HistoryGameRecords;
using beveikZinojau.lt.Services.ServiceHelpers;
using Microsoft.Extensions.Caching.Memory;


namespace beveikZinojau.lt.Services.History;



public class HistoryGameService : IHistoryGameService
{
    private readonly CacheStore<HistorySession> _sessions;
    private readonly CacheStore<StoredHistoryQuestion> _questions;
    private readonly IHistoryQuestionGenerator _generator;
    private readonly IScoringCalculator _scoring;
    private readonly IStatsTracker _statsTracker;
    private readonly IHistoryRepository _repository;

    public HistoryGameService(
        IMemoryCache cache,
        IHistoryQuestionGenerator generator,
        IScoringCalculator scoring,
        IStatsTracker statsTracker,
        IHistoryRepository repository)
    {
        _sessions = new(cache, "history-session");
        _questions = new(cache, "history-question");
        _generator = generator;
        _scoring = scoring;
        _statsTracker = statsTracker;
        _repository = repository;
    }

    public (HistorySessionCreated? Session, string? Error) CreateSession(
        HistorySessionCreateRequest request,
        string? userId = null)
    {
        if (request.QuestionCount <= 0)
        {
            return (null, "Question count must be positive.");
        }

        string scope = string.IsNullOrWhiteSpace(request.Scope) ? "All" : request.Scope.Trim();
        string period = string.IsNullOrWhiteSpace(request.Period) ? "All" : request.Period.Trim();


        HistorySession session = new(
            questionCount: request.QuestionCount,
            scope: scope,
            period: period,
            difficulty: request.Difficulty,
            userId: userId,
            isMultiplayer: request.IsMultiplayer,
            seed: request.Seed
        );

        Guid sessionId = _sessions.Add(session);

        Guid playerId = session.AddPlayer();

        return (new HistorySessionCreated(
            sessionId,
            session.QuestionCount,
            session.Scope,
            session.Period,
            session.Difficulty,
            playerId
        ), null);
    }

    public async Task<(HistoryQuestionIssued? Question, bool SessionMissing)> GetQuestionAsync(Guid sessionId)
    {
        var session = _sessions.Get(sessionId);

        if (session is null)
            return (null, true);

        if (session.IsFull)
            return (null, false);

        IReadOnlyList<HistoryEvent> events = await _repository.GetEventsAsync();

        if (events.Count == 0)
        {
            throw new InvalidGameDataException(
                "PostgreSQL History Events",
                "Events",
                "No events available to generate questions."
            );
        }

        Random random = session.CreateQuestionRandom();

        for (int attempt = 0; attempt < 200; attempt++)
        {
            var generated = _generator.GenerateTimeline(
                session.Scope,
                session.Period,
                session.Difficulty,
                events,
                random
            );

            if (generated is null)
            {
                return (null, false);
            }

            if (!session.TryRecordQuestion(generated.SignatureKey, out int number))
            {
                if (session.IsFull)
                    break;

                continue;
            }


            StoredHistoryQuestion stored = new()
            {
                SessionId = sessionId,
                RoundNumber = number,
                Difficulty = session.Difficulty,
                CorrectEvents = generated.CorrectChronologicalEvents
            };

            Guid questionId = _questions.Add(stored);

            HistoryTimelineRule rule = HistoryQuestionRules.For(session.Difficulty);

            HistoryQuestionIssued question = new(
                questionId,
                number,
                session.QuestionCount,
                rule.TimeLimitSeconds,
                generated.ShuffledCards
            );

            return (question, false);
        }

        return (null, false);
    }

    public (HistoryAnswerChecked? Answer, HistoryGameError Error) CheckAnswer(Guid sessionId, HistoryAnswerRequest request)
    {
        var (session, sessionError) = _sessions.GetOrError(sessionId, HistoryGameError.SessionNotFound);
        if (session is null) return (null, sessionError);

        if (!session.HasPlayer(request.PlayerId))
            return (null, HistoryGameError.PlayerNotFound);

        var (question, questionError) = _questions.GetOrError(request.QuestionId, HistoryGameError.QuestionNotFound);
        if (question is null) return (null, questionError);

        if (question.SessionId != sessionId)
            return (null, HistoryGameError.WrongSession);

        if (session.IsMultiplayer == true && !question.HasSharedStart)
            return (null, HistoryGameError.RoundNotFinished);

        if (!request.Skip && (request.OrderedEventIds is null || request.OrderedEventIds.Count == 0))
            return (null, HistoryGameError.InvalidSubmission);

        HistoryTimelineRule rule = HistoryQuestionRules.For(question.Difficulty);

        if (!question.TryAnswer(
            request.PlayerId,
            request.Skip ? null : request.OrderedEventIds,
            rule.TimeLimitSeconds,
            out bool isCorrect,
            out double answerSeconds))
        {
            return (null, HistoryGameError.AlreadyAnswered);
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

        var revealed = question.CorrectEvents
            .Select((ev, index) => new TimelineCardRevealedDto(ev.Id, ev.Title, ev.DisplayDate, index))
            .ToList();

        return (
            new HistoryAnswerChecked(
                isCorrect,
                revealed,
                pointsEarned,
                progress.Points
            )
            {
                CurrentStreak = progress.CurrentStreak,
                BestStreak = progress.BestStreak
            },
            HistoryGameError.None
        );
    }

    public async Task<(HistoryGameResult? Result, HistoryGameError Error)> GetResultAsync(Guid sessionId, Guid playerId)
    {
        var (session, sessionError) = _sessions.GetOrError(sessionId, HistoryGameError.SessionNotFound);
        if (session is null) return (null, sessionError);

        var stats = session.GetPlayerStats(playerId);

        if (stats is null)
            return (null, HistoryGameError.PlayerNotFound);

        var (answered, correct, points, totalSeconds) = stats.Value;

        if (answered < session.QuestionCount)
            return (null, HistoryGameError.RoundNotFinished);

        if (session.UserId is not null && session.TryMarkSaved(playerId))
        {
            try
            {
                int categoryId = await _statsTracker.GetOrCreateCategoryIdAsync(
                    HistoryQuestionRules.CategoryName);

                await _statsTracker.RecordGameAsync(new AppGameResults
                {
                    UserId = session.UserId,
                    CategoryId = categoryId,
                    Difficulty = session.Difficulty,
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

        double accuracy = Math.Round(
            (double)correct / answered * 100, 1
        );

        HistoryGameResult result = new(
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

        return (result, HistoryGameError.None);
    }
}
