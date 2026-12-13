using beveikZinojau.lt.Data.DBClasses;
using beveikZinojau.lt.Models;
using beveikZinojau.lt.Models.Structs;
using beveikZinojau.lt.Scoring.Mathematics;
using beveikZinojau.lt.Scoring.StatsAndScoringInterfaces;
using beveikZinojau.lt.Services.Geography.GeoGameRecords;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using beveikZinojau.lt.Services.Mathematics.MathGameEnum;
using beveikZinojau.lt.Services.Mathematics.MathGameInterfaces;
using beveikZinojau.lt.Services.Mathematics.MathGameModels;
using beveikZinojau.lt.Services.Mathematics.MathGameRecords;
using beveikZinojau.lt.Services.ServiceHelpers;
using Microsoft.Extensions.Caching.Memory;
using System.Globalization;


namespace beveikZinojau.lt.Services.Mathematics
{

    public class MathGameService : IMathGameService
    {
        private readonly CacheStore<GameSession<GeoQuestionKey, string>> _sessions;
        private readonly CacheStore<StoredMathQuestion> _questions;
        private readonly IMathQuestionGenerator _generator;
        private readonly IScoringCalculator _scoring;
        private readonly IStatsTracker _statsTracker;

        public MathGameService(IMemoryCache cache, IMathQuestionGenerator generator, IScoringCalculator scoring, IStatsTracker statsTracker)
        {
            _sessions = new(cache, "math-session");
            _questions = new(cache, "math-question");

            _generator = generator;
            _scoring = scoring;
            _statsTracker = statsTracker;
        }
        public (GeoSessionCreated? Session, string? Error) CreateSession(GeoSessionCreateRequest request, string? userId = null)
        {
            if (request.QuestionCount <= 0)
            {
                return (null, "Question count must be positive.");
            }

            List<string> selectedTypes = (request.QuestionTypes ?? new()).Where(type => !string.IsNullOrWhiteSpace(type))
                .Select(type => type.Trim().ToLowerInvariant())
                .Distinct().ToList();
            if (selectedTypes.Count == 0)
            {
                return (null, "Select at least one operation.");
            }
            if (selectedTypes.Any(type => !_generator.IsSupported(type)))
            {

                return (null, "Unknown operation selected.");
            }

            GameSession<GeoQuestionKey, string> session = new(
                request.QuestionCount,
                selectedTypes,
                userId,
                request.IsMultiplayer,
                request.Seed
            );

            Guid sessionId = _sessions.Add(session);

            Guid playerId = session.AddPlayer();

            return (new GeoSessionCreated(
                sessionId,
                session.QuestionCount,
                session.Categories,
                playerId), null);
        }

        public (MathQuestionIssued? Question, bool SessionMissing) GetQuestion(Guid sessionId)
        {
            var session = _sessions.Get(sessionId);
            if (session is null) return (null, true);

            if (session.IsFull)
            {
                return (null, false);
            }

            Random random = session.CreateQuestionRandom();

            for (int attempt = 0; attempt < 200; attempt++)
            {
                GeneratedMathQuestion generated =
                    _generator.Generate(session.Categories, random);

                if (!session.TryRecordQuestion(generated.Key, out int number))
                {
                    if (session.IsFull)
                        break;

                    continue;
                }


                StoredMathQuestion stored = new()
                {
                    SessionId = sessionId,
                    RoundNumber = number,
                    QuestionType = generated.QuestionType,
                    CorrectAnswer = generated.CorrectAnswer
                };
                Guid questionId = _questions.Add(stored);

                MathQuestionIssued question = new(
                    questionId,
                    number,
                    session.QuestionCount,
                    generated.QuestionType,
                    MathQuestionRules.For(generated.QuestionType).TimeLimitSeconds,
                    generated.Text);
                return (question, false);
            }
            return (null, false);
        }



        public (MathAnswerChecked? Answer, MathGameError Error) CheckAnswer(Guid sessionId, MathAnswerRequest request)
        {
            var (session, sessionError) = _sessions.GetOrError(sessionId, MathGameError.SessionNotFound);
            if (session is null) return (null, sessionError);

            if (!session.HasPlayer(request.PlayerId))
                return (null, MathGameError.PlayerNotFound);

            var (question, questionError) = _questions.GetOrError(request.QuestionId, MathGameError.QuestionNotFound);
            if (question is null) return (null, questionError);

            if (question.SessionId != sessionId)
                return (null, MathGameError.WrongSession);

            if (session.IsMultiplayer == true && !question.HasSharedStart)
                return (null, MathGameError.RoundNotFinished);

            int? enteredAnswer = null;
            if (!request.Skip)
            {
                if (string.IsNullOrWhiteSpace(request.Answer))
                    return (null, MathGameError.MissingAnswer);

                string typed = request.Answer.Trim().Replace('−', '-');
                if (!int.TryParse(typed, NumberStyles.AllowLeadingSign,
                        CultureInfo.InvariantCulture, out int parsed))
                    return (null, MathGameError.InvalidAnswer);

                enteredAnswer = parsed;
            }

            MathQuestionRule rule = MathQuestionRules.For(question.QuestionType);

            if (!question.TryAnswer(request.PlayerId, enteredAnswer,
                    out bool isCorrect, out double answerSeconds, rule.TimeLimitSeconds))
                return (null, MathGameError.AlreadyAnswered);


            int pointsEarned = _scoring.Calculate(
                isCorrect,
                rule.Difficulty,
                new AnswerTiming(answerSeconds, rule.TimeLimitSeconds));

            var progress = session.RecordAnswerWithStats(
                request.PlayerId, isCorrect, pointsEarned, answerSeconds);

            return (
    new MathAnswerChecked(
        isCorrect,
        question.CorrectAnswer,
        pointsEarned,
        progress.Points
        )
    {
        CurrentStreak = progress.CurrentStreak,
        BestStreak = progress.BestStreak
    },
        MathGameError.None
    );
        }

        public async Task<(GeoGameResult? Result, MathGameError Error)>
            GetResultAsync(Guid sessionId, Guid playerId)
        {
            var (session, sessionError) = _sessions.GetOrError(sessionId, MathGameError.SessionNotFound);
            if (session is null) return (null, sessionError);

            var stats = session.GetPlayerStats(playerId);

            if (stats is null)
                return (null, MathGameError.PlayerNotFound);

            var (answered, correct, points, totalSeconds) = stats.Value;

            if (answered < session.QuestionCount)
                return (null, MathGameError.RoundNotFinished);

            if (session.UserId is not null && session.TryMarkSaved(playerId))
            {
                try
                {
                    int categoryId = await _statsTracker.GetOrCreateCategoryIdAsync(
                        MathQuestionRules.CategoryName);

                    await _statsTracker.RecordGameAsync(new AppGameResults
                    {
                        UserId = session.UserId,
                        CategoryId = categoryId,
                        Difficulty = session.Categories.Max(t => MathQuestionRules.For(t).Difficulty),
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

            return (result, MathGameError.None);
        }
    }
}
