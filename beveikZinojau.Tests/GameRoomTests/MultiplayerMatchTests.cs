using beveikZinojau.lt.Services.Geography.GeoGameModels;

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

        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => { await match.Complete("a", 1); });
        answeredA = 1;
        var waiting = match.Complete("a", 1);
        Assert.False(waiting.IsCompleted);
        var next = new StoredGeoQuestion { SessionId = sessionA, RoundNumber = 2 };
        await Assert.ThrowsAsync<InvalidOperationException>(
            async () => { await match.Prepare("a", 2, next, playerA, () => answeredA); });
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
}