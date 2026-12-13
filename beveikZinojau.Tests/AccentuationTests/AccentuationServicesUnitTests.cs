using beveikZinojau.lt.Data.DBClasses;
using beveikZinojau.lt.Exceptions;
using beveikZinojau.lt.Models.Enums;
using beveikZinojau.lt.Models.Structs;
using beveikZinojau.lt.Scoring.Accentuation;
using beveikZinojau.lt.Scoring.StatsAndScoringInterfaces;
using beveikZinojau.lt.Services.Accentuation;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameEnum;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameInterfaces;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameModels;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameRecords;
using Microsoft.Extensions.Caching.Memory;
using Moq;

namespace beveikZinojau.Tests.AccentuationTests;

public class AccentuationServicesUnitTests
{
    // AccentuationSessionService

    [Fact]
    public void CreateSession_InvalidQuestionCount_ReturnsError()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new AccentuationSessionService(cache);

        var (session, error) = service.CreateSession(new AccentuationSessionCreateRequest(0, [1]));

        Assert.Null(session);
        Assert.Equal("Question count must be positive.", error);
    }

    [Fact]
    public void CreateSession_NoValidLevels_ReturnsError()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new AccentuationSessionService(cache);

        var (session, error) = service.CreateSession(new AccentuationSessionCreateRequest(5, [0, 6, -1]));

        Assert.Null(session);
        Assert.Equal("Select at least one valid level (1-5).", error);
    }

    [Fact]
    public void CreateSession_ValidRequest_FiltersDuplicatesAndStoresSession()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new AccentuationSessionService(cache);

        var request = new AccentuationSessionCreateRequest(3, [1, 1, 3, 99], Seed: 42)
        {
            IsMultiplayer = true
        };

        var (created, error) = service.CreateSession(request, userId: "user-1");

        Assert.Null(error);
        Assert.NotNull(created);
        Assert.Equal(3, created.QuestionCount);
        Assert.Equal([1, 3], created.Levels);

        var stored = service.GetSession(created.SessionId);
        Assert.NotNull(stored);
        Assert.Equal("user-1", stored.UserId);
        Assert.True(stored.IsMultiplayer);
        Assert.True(stored.HasPlayer(created.PlayerId));
    }

    [Fact]
    public void GetSession_UnknownId_ReturnsNull()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new AccentuationSessionService(cache);

        Assert.Null(service.GetSession(Guid.NewGuid()));
    }

    // AccentuationQuestionService (mocked IAccentuationSessionService + IAccentuationRepository)

    [Fact]
    public async Task GetQuestionAsync_MissingSession_ReturnsSessionMissing()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var sessionsMock = new Mock<IAccentuationSessionService>();
        var repoMock = new Mock<IAccentuationRepository>();

        sessionsMock.Setup(s => s.GetSession(It.IsAny<Guid>())).Returns((AccentuationSession?)null);

        var service = new AccentuationQuestionService(sessionsMock.Object, repoMock.Object, cache);

        var (question, sessionMissing) = await service.GetQuestionAsync(Guid.NewGuid());

        Assert.Null(question);
        Assert.True(sessionMissing);
        repoMock.Verify(r => r.GetEntriesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetQuestionAsync_FullSession_ReturnsNullWithoutCallingRepository()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var session = new AccentuationSession(1, [1], null, seed: 1);
        session.TryRecordQuestion("1:na\u0301mas", out _);

        Guid sessionId = Guid.NewGuid();
        var sessionsMock = new Mock<IAccentuationSessionService>();
        var repoMock = new Mock<IAccentuationRepository>();
        sessionsMock.Setup(s => s.GetSession(sessionId)).Returns(session);

        var service = new AccentuationQuestionService(sessionsMock.Object, repoMock.Object, cache);

        var (question, sessionMissing) = await service.GetQuestionAsync(sessionId);

        Assert.Null(question);
        Assert.False(sessionMissing);
        repoMock.Verify(r => r.GetEntriesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetQuestionAsync_EmptyRepository_ThrowsInvalidGameDataException()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var session = new AccentuationSession(2, [1], null, seed: 1);
        Guid sessionId = Guid.NewGuid();

        var sessionsMock = new Mock<IAccentuationSessionService>();
        var repoMock = new Mock<IAccentuationRepository>();
        sessionsMock.Setup(s => s.GetSession(sessionId)).Returns(session);
        repoMock.Setup(r => r.GetEntriesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<AccentuationEntry>());

        var service = new AccentuationQuestionService(sessionsMock.Object, repoMock.Object, cache);

        await Assert.ThrowsAsync<InvalidGameDataException>(() => service.GetQuestionAsync(sessionId));
    }

    [Fact]
    public async Task GetQuestionAsync_ValidEntries_SkipsBlankAndIssuesUniqueQuestions()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var session = new AccentuationSession(2, [1], null, seed: 10);
        Guid sessionId = Guid.NewGuid();

        var entries = new List<AccentuationEntry>
        {
            new() { Level = 1, Word = "bad", AccentedWord = "   ", Position = 0, AccentType = "RIGHT" },
            new()
            {
                Level = 1,
                Word = "namas",
                AccentedWord = "na\u0301mas",
                Position = 1,
                AccentType = "RIGHT",
                Explanations = ["4 kirčiuotė"],
                Rule = "Taisyklė"
            }
        };

        var sessionsMock = new Mock<IAccentuationSessionService>();
        var repoMock = new Mock<IAccentuationRepository>();
        sessionsMock.Setup(s => s.GetSession(sessionId)).Returns(session);
        repoMock.Setup(r => r.GetEntriesAsync(It.IsAny<IReadOnlyCollection<int>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(entries);

        var service = new AccentuationQuestionService(sessionsMock.Object, repoMock.Object, cache);

        var (first, firstMissing) = await service.GetQuestionAsync(sessionId);
        var (second, secondMissing) = await service.GetQuestionAsync(sessionId);

        Assert.False(firstMissing);
        Assert.NotNull(first);
        Assert.Equal("namas", first.Word);
        Assert.Equal("4 kirčiuotė", first.Explanation);
        Assert.Equal(1, first.QuestionNumber);

        // Only 1 valid word existed, so second call cannot find unused words
        Assert.False(secondMissing);
        Assert.Null(second);
    }

    // AccentuationAnswerService (mocked IAccentuationSessionService + IScoringCalculator)

    [Fact]
    public void CheckAnswer_CorrectAnswer_AwardsFullPointsFromScoringMock()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var session = new AccentuationSession(2, [1], null);
        Guid sessionId = Guid.NewGuid();
        Guid playerId = session.AddPlayer();
        Guid questionId = Guid.NewGuid();

        cache.Set($"acc-question:{questionId}", new StoredAccentuationQuestion
        {
            SessionId = sessionId,
            Level = 1,
            Word = "namas",
            AccentedWord = "na\u0301mas",
            CorrectPosition = 1,
            CorrectAccentType = "RIGHT",
            Rule = "Test rule"
        });

        var sessionsMock = new Mock<IAccentuationSessionService>();
        var scoringMock = new Mock<IScoringCalculator>();
        sessionsMock.Setup(s => s.GetSession(sessionId)).Returns(session);
        scoringMock.Setup(s => s.Calculate(true, DifficultyLevel.Easy, It.IsAny<AnswerTiming>()))
            .Returns(100);

        var service = new AccentuationAnswerService(sessionsMock.Object, cache, scoringMock.Object);

        var (answer, error) = service.CheckAnswer(
            sessionId,
            new AccentuationAnswerRequest(playerId, questionId, 1, "right"));

        Assert.Equal(AccentuationGameError.None, error);
        Assert.NotNull(answer);
        Assert.Equal("correct", answer.Status);
        Assert.True(answer.IsCorrect);
        Assert.Equal(100, answer.PointsEarned);
        Assert.Equal(100, answer.TotalPoints);
        Assert.Equal(1, answer.CurrentStreak);
        scoringMock.Verify(s => s.Calculate(true, DifficultyLevel.Easy, It.IsAny<AnswerTiming>()), Times.Once);
    }

    [Fact]
    public void CheckAnswer_RightPositionWrongAccent_ReturnsHalfCorrectAndHalfPoints()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var session = new AccentuationSession(2, [3], null);
        Guid sessionId = Guid.NewGuid();
        Guid playerId = session.AddPlayer();
        Guid questionId = Guid.NewGuid();

        cache.Set($"acc-question:{questionId}", new StoredAccentuationQuestion
        {
            SessionId = sessionId,
            Level = 3,
            Word = "namas",
            AccentedWord = "na\u0301mas",
            CorrectPosition = 1,
            CorrectAccentType = "RIGHT"
        });

        var sessionsMock = new Mock<IAccentuationSessionService>();
        var scoringMock = new Mock<IScoringCalculator>();
        sessionsMock.Setup(s => s.GetSession(sessionId)).Returns(session);
        scoringMock.Setup(s => s.Calculate(true, DifficultyLevel.Medium, It.IsAny<AnswerTiming>()))
            .Returns(120);

        var service = new AccentuationAnswerService(sessionsMock.Object, cache, scoringMock.Object);

        var (answer, error) = service.CheckAnswer(
            sessionId,
            new AccentuationAnswerRequest(playerId, questionId, 1, "LEFT"));

        Assert.Equal(AccentuationGameError.None, error);
        Assert.NotNull(answer);
        Assert.Equal("halfcorrect", answer.Status);
        Assert.False(answer.IsCorrect);
        Assert.Equal(60, answer.PointsEarned);
    }

    [Fact]
    public void CheckAnswer_WrongPosition_ReturnsIncorrectAndNeverCallsScoring()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var session = new AccentuationSession(2, [5], null);
        Guid sessionId = Guid.NewGuid();
        Guid playerId = session.AddPlayer();
        Guid questionId = Guid.NewGuid();

        cache.Set($"acc-question:{questionId}", new StoredAccentuationQuestion
        {
            SessionId = sessionId,
            Level = 5,
            Word = "namas",
            AccentedWord = "na\u0301mas",
            CorrectPosition = 1,
            CorrectAccentType = "RIGHT"
        });

        var sessionsMock = new Mock<IAccentuationSessionService>();
        var scoringMock = new Mock<IScoringCalculator>();
        sessionsMock.Setup(s => s.GetSession(sessionId)).Returns(session);

        var service = new AccentuationAnswerService(sessionsMock.Object, cache, scoringMock.Object);

        var (answer, error) = service.CheckAnswer(
            sessionId,
            new AccentuationAnswerRequest(playerId, questionId, 3, "RIGHT"));

        Assert.Equal(AccentuationGameError.None, error);
        Assert.NotNull(answer);
        Assert.Equal("incorrect", answer.Status);
        Assert.False(answer.IsCorrect);
        Assert.Equal(0, answer.PointsEarned);
        scoringMock.Verify(s => s.Calculate(It.IsAny<bool>(), It.IsAny<DifficultyLevel>(), It.IsAny<AnswerTiming>()), Times.Never);
    }

    [Fact]
    public void CheckAnswer_ErrorCases_ReturnExpectedGameErrors()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var session = new AccentuationSession(2, [1], null);
        Guid sessionId = Guid.NewGuid();
        Guid otherSessionId = Guid.NewGuid();
        Guid playerId = session.AddPlayer();
        Guid questionId = Guid.NewGuid();
        Guid wrongSessionQuestionId = Guid.NewGuid();

        cache.Set($"acc-question:{questionId}", new StoredAccentuationQuestion
        {
            SessionId = sessionId,
            Level = 1,
            Word = "namas",
            CorrectPosition = 1,
            CorrectAccentType = "RIGHT"
        });
        cache.Set($"acc-question:{wrongSessionQuestionId}", new StoredAccentuationQuestion
        {
            SessionId = otherSessionId,
            Level = 1,
            Word = "namas",
            CorrectPosition = 1,
            CorrectAccentType = "RIGHT"
        });

        var sessionsMock = new Mock<IAccentuationSessionService>();
        var scoringMock = new Mock<IScoringCalculator>();
        sessionsMock.Setup(s => s.GetSession(sessionId)).Returns(session);

        var service = new AccentuationAnswerService(sessionsMock.Object, cache, scoringMock.Object);

        Assert.Equal(AccentuationGameError.SessionNotFound,
            service.CheckAnswer(Guid.NewGuid(), new AccentuationAnswerRequest(playerId, questionId, 1, "RIGHT")).Error);
        Assert.Equal(AccentuationGameError.PlayerNotFound,
            service.CheckAnswer(sessionId, new AccentuationAnswerRequest(Guid.NewGuid(), questionId, 1, "RIGHT")).Error);
        Assert.Equal(AccentuationGameError.QuestionNotFound,
            service.CheckAnswer(sessionId, new AccentuationAnswerRequest(playerId, Guid.NewGuid(), 1, "RIGHT")).Error);
        Assert.Equal(AccentuationGameError.WrongSession,
            service.CheckAnswer(sessionId, new AccentuationAnswerRequest(playerId, wrongSessionQuestionId, 1, "RIGHT")).Error);
        Assert.Equal(AccentuationGameError.MissingAnswer,
            service.CheckAnswer(sessionId, new AccentuationAnswerRequest(playerId, questionId, null, "RIGHT")).Error);
        Assert.Equal(AccentuationGameError.InvalidOption,
            service.CheckAnswer(sessionId, new AccentuationAnswerRequest(playerId, questionId, 99, "RIGHT")).Error);
        Assert.Equal(AccentuationGameError.InvalidOption,
            service.CheckAnswer(sessionId, new AccentuationAnswerRequest(playerId, questionId, 1, "UNKNOWN")).Error);

        // Answer once, then second attempt --> AlreadyAnswered
        Assert.Equal(AccentuationGameError.None,
            service.CheckAnswer(sessionId, new AccentuationAnswerRequest(playerId, questionId, 1, "RIGHT")).Error);
        Assert.Equal(AccentuationGameError.AlreadyAnswered,
            service.CheckAnswer(sessionId, new AccentuationAnswerRequest(playerId, questionId, 1, "RIGHT")).Error);
    }

    // AccentuationResultService (mocked IAccentuationSessionService + IStatsTracker)

    [Fact]
    public async Task GetResultAsync_ErrorCases_ReturnExpectedErrors()
    {
        var session = new AccentuationSession(2, [1], null);
        Guid sessionId = Guid.NewGuid();
        Guid playerId = session.AddPlayer();
        session.RecordAnswer(playerId, true, 100, 2.0); // only 1 of 2 answered

        var sessionsMock = new Mock<IAccentuationSessionService>();
        var statsMock = new Mock<IStatsTracker>();
        sessionsMock.Setup(s => s.GetSession(sessionId)).Returns(session);

        var service = new AccentuationResultService(sessionsMock.Object, statsMock.Object);

        Assert.Equal(AccentuationGameError.SessionNotFound, (await service.GetResultAsync(Guid.NewGuid(), playerId)).Error);
        Assert.Equal(AccentuationGameError.PlayerNotFound, (await service.GetResultAsync(sessionId, Guid.NewGuid())).Error);
        Assert.Equal(AccentuationGameError.RoundNotFinished, (await service.GetResultAsync(sessionId, playerId)).Error);
    }

    [Fact]
    public async Task GetResultAsync_GuestPlayer_ReturnsResultWithoutSaving()
    {
        var session = new AccentuationSession(2, [1], userId: null);
        Guid sessionId = Guid.NewGuid();
        Guid playerId = session.AddPlayer();
        session.RecordAnswer(playerId, true, 100, 2.0);
        session.RecordAnswer(playerId, false, 0, 3.0);

        var sessionsMock = new Mock<IAccentuationSessionService>();
        var statsMock = new Mock<IStatsTracker>();
        sessionsMock.Setup(s => s.GetSession(sessionId)).Returns(session);

        var service = new AccentuationResultService(sessionsMock.Object, statsMock.Object);

        var (result, error) = await service.GetResultAsync(sessionId, playerId);

        Assert.Equal(AccentuationGameError.None, error);
        Assert.NotNull(result);
        Assert.False(result.Saved);
        Assert.Equal(50.0, result.AccuracyPercent);
        Assert.Equal(100, result.TotalPoints);
        statsMock.Verify(s => s.RecordGameAsync(It.IsAny<AppGameResults>()), Times.Never);
    }

    [Fact]
    public async Task GetResultAsync_LoggedInPlayer_SavesOnceAndUnmarksOnFailure()
    {
        var session = new AccentuationSession(1, [2, 5], userId: "u-1", isMultiplayer: true);
        Guid sessionId = Guid.NewGuid();
        Guid playerId = session.AddPlayer();
        session.RecordAnswer(playerId, true, 180, 1.5);

        var sessionsMock = new Mock<IAccentuationSessionService>();
        var statsMock = new Mock<IStatsTracker>();
        sessionsMock.Setup(s => s.GetSession(sessionId)).Returns(session);
        statsMock.Setup(s => s.GetOrCreateCategoryIdAsync(AccentuationQuestionRules.CategoryName))
            .ReturnsAsync(7);

        // First call fails, should unmark saved so retry succeeds
        statsMock.SetupSequence(s => s.RecordGameAsync(It.IsAny<AppGameResults>()))
            .ThrowsAsync(new Exception("DB temporary error"))
            .Returns(Task.CompletedTask);

        var service = new AccentuationResultService(sessionsMock.Object, statsMock.Object);

        await Assert.ThrowsAsync<Exception>(() => service.GetResultAsync(sessionId, playerId));

        // Retry succeeds and saves
        var (firstSuccess, err1) = await service.GetResultAsync(sessionId, playerId);
        // Calling a second time must NOT save again
        var (secondSuccess, err2) = await service.GetResultAsync(sessionId, playerId);

        Assert.Equal(AccentuationGameError.None, err1);
        Assert.Equal(AccentuationGameError.None, err2);
        Assert.True(firstSuccess!.Saved);
        Assert.True(secondSuccess!.Saved);
        statsMock.Verify(s => s.RecordGameAsync(It.Is<AppGameResults>(r =>
            r.UserId == "u-1" &&
            r.CategoryId == 7 &&
            r.Difficulty == DifficultyLevel.Hard &&
            r.Score == 180 &&
            r.IsMultiplayer == true)), Times.Exactly(2)); // 1 failed + 1 succeeded, not 3
    }
}
