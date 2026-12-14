using beveikZinojau.lt.Models;
using beveikZinojau.lt.Models.Enums;
using beveikZinojau.lt.Models.Structs;
using beveikZinojau.lt.Scoring.StatsAndScoringInterfaces;
using beveikZinojau.lt.Services.Geography;
using beveikZinojau.lt.Services.Geography.GeoGameEnum;
using beveikZinojau.lt.Services.Geography.GeoGameInterfaces;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using Microsoft.Extensions.Caching.Memory;
using Moq;

namespace beveikZinojau.Tests.Geography;

[Trait("Category", "Unit")]
public class GeoAnswerServiceTests : IDisposable
{
    private readonly MemoryCache _cache = new(new MemoryCacheOptions());
    private readonly Mock<IGeoSessionService> _sessions = new(MockBehavior.Strict);
    private readonly Mock<IScoringCalculator> _scoring = new(MockBehavior.Strict);
    private readonly Guid _sessionId = Guid.NewGuid();
    private readonly Guid _questionId = Guid.NewGuid();

    private GeoAnswerService Create() => new(_sessions.Object, _cache, _scoring.Object);

    private (GameSession<GeoQuestionKey, string> Session, GeoAnswerRequest Request) Arrange(
        int? option = 0, bool multiplayer = false, bool storeQuestion = true, bool wrongSession = false)
    {
        var session = new GameSession<GeoQuestionKey, string>(3, ["capital"], null, multiplayer, 42);
        var playerId = session.AddPlayer();
        _sessions.Setup(s => s.GetSession(_sessionId)).Returns(session);
        if (storeQuestion)
        {
            _cache.Set($"geo-question:{_questionId}", new StoredGeoQuestion
            {
                SessionId = wrongSession ? Guid.NewGuid() : _sessionId,
                QuestionType = "capital",
                CorrectOptionIndex = 0,
                Options = ["Vilnius", "Ryga", "Roma", "Paryžius"]
            });
        }
        return (session, new GeoAnswerRequest
        {
            PlayerId = playerId, QuestionId = _questionId, SelectedOptionIndex = option
        });
    }

    [Fact]
    public void CheckAnswer_MissingSession_ReturnsError()
    {
        _sessions.Setup(s => s.GetSession(_sessionId)).Returns((GameSession<GeoQuestionKey, string>?)null);
        var (answer, error) = Create().CheckAnswer(_sessionId, new GeoAnswerRequest());
        Assert.Null(answer);
        Assert.Equal(GeoGameError.SessionNotFound, error);
        _scoring.VerifyNoOtherCalls();
    }

    [Fact]
    public void CheckAnswer_MissingPlayer_ReturnsError()
    {
        var (_, request) = Arrange();
        request.PlayerId = Guid.NewGuid();
        var (answer, error) = Create().CheckAnswer(_sessionId, request);
        Assert.Null(answer);
        Assert.Equal(GeoGameError.PlayerNotFound, error);
        _scoring.VerifyNoOtherCalls();
    }

    [Fact]
    public void CheckAnswer_MissingQuestion_ReturnsError()
    {
        var (_, request) = Arrange(storeQuestion: false);
        var (answer, error) = Create().CheckAnswer(_sessionId, request);
        Assert.Null(answer);
        Assert.Equal(GeoGameError.QuestionNotFound, error);
        _scoring.VerifyNoOtherCalls();
    }

    [Fact]
    public void CheckAnswer_QuestionFromAnotherSession_ReturnsError()
    {
        var (_, request) = Arrange(wrongSession: true);
        var (answer, error) = Create().CheckAnswer(_sessionId, request);
        Assert.Null(answer);
        Assert.Equal(GeoGameError.WrongSession, error);
        _scoring.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void CheckAnswer_InvalidOption_ReturnsError(int option)
    {
        var (_, request) = Arrange(option);
        var (answer, error) = Create().CheckAnswer(_sessionId, request);
        Assert.Null(answer);
        Assert.Equal(GeoGameError.MissingAnswer, error);
        _scoring.VerifyNoOtherCalls();
    }

    [Fact]
    public void CheckAnswer_MultiplayerNotStarted_ReturnsRoundNotFinished()
    {
        var (_, request) = Arrange(multiplayer: true);
        var (answer, error) = Create().CheckAnswer(_sessionId, request);
        Assert.Null(answer);
        Assert.Equal(GeoGameError.RoundNotFinished, error);
        _scoring.VerifyNoOtherCalls();
    }

    [Fact]
    public void CheckAnswer_CorrectAnswer_UsesScoringAndUpdatesStreakOnce()
    {
        var (session, request) = Arrange();
        _scoring.Setup(s => s.Calculate(true, DifficultyLevel.Easy, It.IsAny<AnswerTiming>())).Returns(80);
        var service = Create();
        var (answer, error) = service.CheckAnswer(_sessionId, request);
        Assert.Equal(GeoGameError.None, error);
        Assert.NotNull(answer);
        Assert.True(answer.IsCorrect);
        Assert.Equal(80, answer.PointsEarned);
        Assert.Equal(80, answer.TotalPoints);
        Assert.Equal(1, answer.CurrentStreak);
        Assert.Equal(1, answer.BestStreak);
        var (duplicate, duplicateError) = service.CheckAnswer(_sessionId, request);
        Assert.Null(duplicate);
        Assert.Equal(GeoGameError.AlreadyAnswered, duplicateError);
        Assert.Equal(1, session.GetPlayerStats(request.PlayerId)!.Value.Answered);
        _scoring.Verify(s => s.Calculate(true, DifficultyLevel.Easy, It.IsAny<AnswerTiming>()), Times.Once);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(null)]
    public void CheckAnswer_WrongOrSkipped_ResetsStreak(int? option)
    {
        var (session, request) = Arrange(option);
        session.RecordAnswer(request.PlayerId, true, 80, 1);
        _scoring.Setup(s => s.Calculate(false, DifficultyLevel.Easy, It.IsAny<AnswerTiming>())).Returns(0);
        var (answer, error) = Create().CheckAnswer(_sessionId, request);
        Assert.Equal(GeoGameError.None, error);
        Assert.NotNull(answer);
        Assert.False(answer.IsCorrect);
        Assert.Equal(0, answer.PointsEarned);
        Assert.Equal(80, answer.TotalPoints);
        Assert.Equal(0, answer.CurrentStreak);
        Assert.Equal(1, answer.BestStreak);
    }

    public void Dispose() => _cache.Dispose();
}
