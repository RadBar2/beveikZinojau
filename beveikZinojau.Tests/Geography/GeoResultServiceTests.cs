using beveikZinojau.lt.Data.DBClasses;
using beveikZinojau.lt.Models;
using beveikZinojau.lt.Scoring.StatsAndScoringInterfaces;
using beveikZinojau.lt.Services.Geography;
using beveikZinojau.lt.Services.Geography.GeoGameEnum;
using beveikZinojau.lt.Services.Geography.GeoGameInterfaces;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using Moq;

namespace beveikZinojau.Tests.Geography;

[Trait("Category", "Unit")]
public class GeoResultServiceTests
{
    private readonly Mock<IGeoSessionService> _sessions = new(MockBehavior.Strict);
    private readonly Mock<IStatsTracker> _tracker = new(MockBehavior.Strict);
    private readonly Guid _sessionId = Guid.NewGuid();
    private GeoResultService Create() => new(_sessions.Object, _tracker.Object);

    private (GameSession<GeoQuestionKey, string> Session, Guid PlayerId) Arrange(string? userId = null, bool multiplayer = false)
    {
        var session = new GameSession<GeoQuestionKey, string>(3, ["capital"], userId, multiplayer);
        _sessions.Setup(s => s.GetSession(_sessionId)).Returns(session);
        return (session, session.AddPlayer());
    }

    private static void Complete(GameSession<GeoQuestionKey, string> session, Guid player)
    {
        session.RecordAnswer(player, true, 80, 2);
        session.RecordAnswer(player, true, 60, 3);
        session.RecordAnswer(player, false, 0, 4);
    }

    [Fact]
    public async Task GetResult_MissingSession_ReturnsError()
    {
        _sessions.Setup(s => s.GetSession(_sessionId)).Returns((GameSession<GeoQuestionKey, string>?)null);
        var (result, error) = await Create().GetResultAsync(_sessionId, Guid.NewGuid());
        Assert.Null(result);
        Assert.Equal(GeoGameError.SessionNotFound, error);
        _tracker.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetResult_MissingPlayer_ReturnsError()
    {
        Arrange();
        var (result, error) = await Create().GetResultAsync(_sessionId, Guid.NewGuid());
        Assert.Null(result);
        Assert.Equal(GeoGameError.PlayerNotFound, error);
        _tracker.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetResult_IncompleteRound_DoesNotSave()
    {
        var (session, player) = Arrange("user-42");
        session.RecordAnswer(player, true, 80, 2);
        var (result, error) = await Create().GetResultAsync(_sessionId, player);
        Assert.Null(result);
        Assert.Equal(GeoGameError.RoundNotFinished, error);
        _tracker.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetResult_Guest_ReturnsStatisticsWithoutSaving()
    {
        var (session, player) = Arrange();
        Complete(session, player);
        var (result, error) = await Create().GetResultAsync(_sessionId, player);
        Assert.Equal(GeoGameError.None, error);
        Assert.NotNull(result);
        Assert.Equal(3, result.TotalQuestions);
        Assert.Equal(2, result.CorrectAnswers);
        Assert.Equal(1, result.WrongAnswers);
        Assert.Equal(66.7, result.AccuracyPercent);
        Assert.Equal(140, result.TotalPoints);
        Assert.Equal(2, result.BestStreak);
        Assert.False(result.Saved);
        _tracker.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetResult_RegisteredPlayer_SavesStreakAndModeOnlyOnce()
    {
        var (session, player) = Arrange("user-42", true);
        Complete(session, player);
        _tracker.Setup(t => t.GetOrCreateCategoryIdAsync("Geografija")).ReturnsAsync(7);
        _tracker.Setup(t => t.RecordGameAsync(It.IsAny<AppGameResults>())).Returns(Task.CompletedTask);
        var service = Create();
        var (result, error) = await service.GetResultAsync(_sessionId, player);
        Assert.Equal(GeoGameError.None, error);
        Assert.NotNull(result);
        Assert.True(result.Saved);
        await service.GetResultAsync(_sessionId, player);
        _tracker.Verify(t => t.RecordGameAsync(It.Is<AppGameResults>(r =>
            r.UserId == "user-42" && r.CategoryId == 7 && r.Score == 140 &&
            r.QuestionsAnswered == 3 && r.CorrectAnswers == 2 &&
            r.TotalAnswerTimeSeconds == 9 && r.BestStreak == 2 && r.IsMultiplayer == true)), Times.Once);
        _tracker.Verify(t => t.RecordGameAsync(It.IsAny<AppGameResults>()), Times.Once);
        _tracker.Verify(t => t.GetOrCreateCategoryIdAsync("Geografija"), Times.Once);
    }

    [Fact]
    public async Task GetResult_SaveFailure_AllowsRetry()
    {
        var (session, player) = Arrange("user-42");
        Complete(session, player);
        _tracker.Setup(t => t.GetOrCreateCategoryIdAsync("Geografija")).ReturnsAsync(7);
        _tracker.SetupSequence(t => t.RecordGameAsync(It.IsAny<AppGameResults>()))
            .ThrowsAsync(new InvalidOperationException("Test failure"))
            .Returns(Task.CompletedTask);
        var service = Create();
        await Assert.ThrowsAsync<InvalidOperationException>(async () => { await service.GetResultAsync(_sessionId, player); });
        var (result, error) = await service.GetResultAsync(_sessionId, player);
        Assert.Equal(GeoGameError.None, error);
        Assert.NotNull(result);
        Assert.True(result.Saved);
        _tracker.Verify(t => t.RecordGameAsync(It.IsAny<AppGameResults>()), Times.Exactly(2));
    }
}
