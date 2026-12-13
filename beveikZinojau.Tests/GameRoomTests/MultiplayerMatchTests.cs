using beveikZinojau.lt.GameRoom;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using beveikZinojau.lt.Models.Records;

namespace beveikZinojau.Tests.GameRoomTests;

public class MultiplayerMatchTests
{
    [Fact]
    public async Task Round_StartsOnlyWhenBothPlayersAreReady_AndUsesSameServerTime()
    {
        var match = new MultiplayerMatch(123, 2, ["a", "b"]);
        var a = new StoredGeoQuestion { SessionId = Guid.NewGuid(), RoundNumber = 1 };
        var b = new StoredGeoQuestion { SessionId = Guid.NewGuid(), RoundNumber = 1 };
        var first = match.Prepare("a", 1, a, Guid.NewGuid(), () => 0);
        Assert.False(first.IsCompleted);
        Assert.False(a.HasSharedStart);

        var second = match.Prepare("b", 1, b, Guid.NewGuid(), () => 0);
        var start = await first;
        Assert.Equal(start, await second);
        Assert.Equal(start, a.EffectiveServedAt);
        Assert.Equal(start, b.EffectiveServedAt);
    }

    [Fact]
    public async Task Round_RequiresBothRecordedAnswers_BeforeNextRound()
    {
        var match = new MultiplayerMatch(123, 2, ["a", "b"]);
        var sessionA = Guid.NewGuid();
        var sessionB = Guid.NewGuid();
        var playerA = Guid.NewGuid();
        var playerB = Guid.NewGuid();
        int answeredA = 0, answeredB = 0;
        var a = new StoredGeoQuestion { SessionId = sessionA, RoundNumber = 1 };
        var b = new StoredGeoQuestion { SessionId = sessionB, RoundNumber = 1 };
        await Task.WhenAll(match.Prepare("a", 1, a, playerA, () => answeredA),
            match.Prepare("b", 1, b, playerB, () => answeredB));

        await Assert.ThrowsAsync<InvalidOperationException>(async () => { await match.Complete("a", 1); });
        answeredA = 1;
        var waiting = match.Complete("a", 1);
        Assert.False(waiting.IsCompleted);
        var next = new StoredGeoQuestion { SessionId = sessionA, RoundNumber = 2 };
        await Assert.ThrowsAsync<InvalidOperationException>(async () => { await match.Prepare("a", 2, next, playerA, () => answeredA); });
        answeredB = 1;
        await Task.WhenAll(waiting, match.Complete("b", 1));
        var firstReady = match.Prepare("a", 2, next, playerA, () => answeredA);
        Assert.False(firstReady.IsCompleted);
        var nextB = new StoredGeoQuestion { SessionId = sessionB, RoundNumber = 2 };
        await Task.WhenAll(firstReady, match.Prepare("b", 2, nextB, playerB, () => answeredB));
        answeredA = answeredB = 2;
        await Task.WhenAll(match.Complete("a", 2), match.Complete("b", 2));
        Assert.False(match.IsActive);
    }

    [Fact]
    public async Task CancellingMatch_ReleasesWaitingPlayer()
    {
        var match = new MultiplayerMatch(123, 1, ["a", "b"]);
        var question = new StoredGeoQuestion { SessionId = Guid.NewGuid(), RoundNumber = 1 };
        var pending = match.Prepare("a", 1, question, Guid.NewGuid(), () => 0);
        match.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => { await pending; });
        Assert.False(match.IsActive);
    }
    [Fact]
    public async Task Departure_ReleasesStartBarrier()
    {
        var match = new MultiplayerMatch(123, 1, ["a", "b"]);
        var question = new StoredGeoQuestion { SessionId = Guid.NewGuid(), RoundNumber = 1 };
        var waiting = match.Prepare("a", 1, question, Guid.NewGuid(), () => 0);
        Assert.False(waiting.IsCompleted);
        match.RemoveParticipant("b");
        await waiting.WaitAsync(TimeSpan.FromSeconds(2));
        Assert.True(question.HasSharedStart);
        Assert.True(match.IsActive);
        Assert.True(match.GetScoreboard().Players.Single(p => p.Username == "b").Left);
    }

    [Fact]
    public async Task Departure_ReleasesCompletionAndRetainsScore()
    {
        var match = new MultiplayerMatch(123, 1, ["a", "b"]);
        PlayerStats statsA = default, statsB = default;
        var a = new StoredGeoQuestion { SessionId = Guid.NewGuid(), RoundNumber = 1 };
        var b = new StoredGeoQuestion { SessionId = Guid.NewGuid(), RoundNumber = 1 };
        await Task.WhenAll(match.Prepare("a", 1, a, Guid.NewGuid(), () => statsA.Answered, () => statsA),
            match.Prepare("b", 1, b, Guid.NewGuid(), () => statsB.Answered, () => statsB));
        statsA = new PlayerStats(1, 0, 0, 2);
        statsB = new PlayerStats(1, 1, 100, 1) { BestStreak = 1 };
        var waiting = match.Complete("a", 1);
        Assert.False(waiting.IsCompleted);
        match.RemoveParticipant("b");
        await waiting.WaitAsync(TimeSpan.FromSeconds(2));
        var board = match.GetScoreboard();
        Assert.True(board.Finished);
        Assert.True(board.Players.Single(p => p.Username == "a").Winner);
        var departed = board.Players.Single(p => p.Username == "b");
        Assert.True(departed.Left);
        Assert.False(departed.Winner);
        Assert.Equal(100, departed.Points);
        Assert.Equal(1, departed.Answered);
    }

    [Fact]
    public void LeavingHost_PromotesRemainingPlayer()
    {
        var room = new GameRoom();
        Assert.True(room.TryJoin("a", "Host"));
        Assert.True(room.TryJoin("b", "Guest"));
        var leave = room.LeaveConnection("a");
        Assert.Equal("Guest", leave.NewHost);
        Assert.False(leave.Empty);
        Assert.NotNull(room.StartMatch("b", 123, 1));
    }
    [Fact]
    public async Task EveryoneLeaves_CancelsMatch()
    {
        var match = new MultiplayerMatch(123, 1, ["a", "b"]);
        var question = new StoredGeoQuestion { SessionId = Guid.NewGuid(), RoundNumber = 1 };
        var waiting = match.Prepare("a", 1, question, Guid.NewGuid(), () => 0);
        match.RemoveParticipant("a");
        match.RemoveParticipant("b");
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () => { await waiting.WaitAsync(TimeSpan.FromSeconds(2)); });
        Assert.False(match.IsActive);
        Assert.All(match.GetScoreboard().Players, p => Assert.True(p.Left));
    }

    [Fact]
    public async Task EqualFinalPoints_BothFinishedPlayersAreWinners()
    {
        var match = new MultiplayerMatch(123, 1, ["a", "b"]);
        PlayerStats stats = default;
        var a = new StoredGeoQuestion { SessionId = Guid.NewGuid(), RoundNumber = 1 };
        var b = new StoredGeoQuestion { SessionId = Guid.NewGuid(), RoundNumber = 1 };
        await Task.WhenAll(match.Prepare("a", 1, a, Guid.NewGuid(), () => stats.Answered, () => stats),
            match.Prepare("b", 1, b, Guid.NewGuid(), () => stats.Answered, () => stats));
        stats = new PlayerStats(1, 1, 100, 1);
        await Task.WhenAll(match.Complete("a", 1), match.Complete("b", 1));
        match.RemoveParticipant("a");
        Assert.All(match.GetScoreboard().Players, p => { Assert.True(p.Winner); Assert.False(p.Left); });
    }
    [Fact]
    public async Task Outcomes_UseAccountsAndRetainDepartureLoss_OnlyAfterFinish()
    {
        var match = new MultiplayerMatch(123, 1, ["a", "b"],
            userIds: new Dictionary<string, string> { ["a"] = "account-a", ["b"] = "account-b" });
        PlayerStats stats = default;
        var q = new StoredGeoQuestion { SessionId = Guid.NewGuid(), RoundNumber = 1 };
        var waiting = match.Prepare("a", 1, q, Guid.NewGuid(), () => stats.Answered, () => stats);
        Assert.Empty(match.GetOutcomes());
        match.RemoveParticipant("b");
        await waiting;
        stats = new PlayerStats(1, 1, 100, 1);
        await match.Complete("a", 1);
        Assert.Collection(match.GetOutcomes().OrderBy(o => o.UserId),
            o => { Assert.Equal("account-a", o.UserId); Assert.True(o.Won); Assert.False(o.Left); },
            o => { Assert.Equal("account-b", o.UserId); Assert.False(o.Won); Assert.True(o.Left); });
        int writes = 0;
        Task Save(IReadOnlyList<MultiplayerOutcome> rows)
        {
            Assert.Equal(2, rows.Count);
            Interlocked.Increment(ref writes);
            return Task.CompletedTask;
        }
        await Task.WhenAll(match.SaveOutcomesAsync(Save), match.SaveOutcomesAsync(Save));
        Assert.Equal(1, writes);
        Assert.True(match.GetScoreboard().OutcomesSaved);
    }

    [Fact]
    public async Task FailedOutcomeWrite_CanBeRetried()
    {
        var match = new MultiplayerMatch(123, 1, ["a", "b"],
            userIds: new Dictionary<string, string> { ["a"] = "account-a" });
        PlayerStats stats = default;
        var q = new StoredGeoQuestion { SessionId = Guid.NewGuid(), RoundNumber = 1 };
        var waiting = match.Prepare("a", 1, q, Guid.NewGuid(), () => stats.Answered, () => stats);
        match.RemoveParticipant("b");
        await waiting;
        stats = new PlayerStats(1, 0, 0, 1);
        await match.Complete("a", 1);
        await Assert.ThrowsAsync<InvalidOperationException>(() => match.SaveOutcomesAsync(
            _ => Task.FromException(new InvalidOperationException("write failed"))));
        Assert.False(match.GetScoreboard().OutcomesSaved);
        await match.SaveOutcomesAsync(_ => Task.CompletedTask);
        Assert.True(match.GetScoreboard().OutcomesSaved);
    }

    [Fact]
    public void DuplicateAccount_CannotJoinRoomTwice()
    {
        var room = new GameRoom();
        Assert.True(room.TryJoin("a", "Player", "account"));
        Assert.False(room.TryJoin("b", "OtherName", "account"));
    }
}
