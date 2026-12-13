using beveikZinojau.lt.Exceptions;
using beveikZinojau.lt.Models;
using beveikZinojau.lt.Services.Geography;
using beveikZinojau.lt.Services.Geography.GeoGameInterfaces;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using beveikZinojau.lt.Services.Geography.GeoGameRecords;
using Microsoft.Extensions.Caching.Memory;
using Moq;

namespace beveikZinojau.Tests.Geography;

[Trait("Category", "Unit")]
public class GeoQuestionServiceTests
{
    private readonly Mock<IGeoSessionService> _sessions = new(MockBehavior.Strict);
    private readonly Mock<IGeoQuestionGenerator> _generator = new(MockBehavior.Strict);
    private readonly Mock<ICountryRepository> _repository = new(MockBehavior.Strict);
    private readonly Guid _sessionId = Guid.NewGuid();

    private GeoQuestionService Create(IMemoryCache cache) =>
        new(_sessions.Object, _generator.Object, cache, _repository.Object);

    private GameSession<GeoQuestionKey, string> SetSession(int count = 2)
    {
        var session = new GameSession<GeoQuestionKey, string>(count, ["capital"], null, false, 42);
        _sessions.Setup(s => s.GetSession(_sessionId)).Returns(session);
        return session;
    }

    private static GeneratedGeoQuestion Candidate(string iso = "LT") =>
        new(new GeoQuestionKey(iso, "capital"), "capital", "Test question", null,
            ["Vilnius", "Ryga", "Roma", "Paryžius"], 0);

    private void SetCandidates(params GeneratedGeoQuestion[] candidates)
    {
        IReadOnlyList<Country> countries = new[] { new Country { Iso2 = "LT", Name = "Lietuva", Capital = "Vilnius" } };
        _repository.Setup(r => r.GetCountriesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(countries);
        _generator.Setup(g => g.GenerateCandidates(It.IsAny<IReadOnlyList<string>>(), countries, It.IsAny<Random?>()))
            .Returns(candidates);
    }

    [Fact]
    public async Task GetQuestion_MissingSession_DoesNotAccessRepository()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        _sessions.Setup(s => s.GetSession(_sessionId)).Returns((GameSession<GeoQuestionKey, string>?)null);
        var (question, missing) = await Create(cache).GetQuestionAsync(_sessionId);
        Assert.Null(question);
        Assert.True(missing);
        _repository.VerifyNoOtherCalls();
        _generator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetQuestion_FullSession_DoesNotAccessRepository()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var session = SetSession(1);
        Assert.True(session.TryRecordQuestion(new GeoQuestionKey("LT", "capital"), out _));
        var (question, missing) = await Create(cache).GetQuestionAsync(_sessionId);
        Assert.Null(question);
        Assert.False(missing);
        _repository.VerifyNoOtherCalls();
        _generator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetQuestion_EmptyRepository_ThrowsCustomException()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        SetSession();
        _repository.Setup(r => r.GetCountriesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<Country>)Array.Empty<Country>());
        var exception = await Assert.ThrowsAsync<InvalidGameDataException>(
            async () => { await Create(cache).GetQuestionAsync(_sessionId); });
        Assert.Equal("Countries", exception.Record);
        _generator.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task GetQuestion_GeneratedCandidate_ReturnsAndCachesQuestion()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        SetSession();
        var candidate = Candidate();
        SetCandidates(candidate);
        var (question, missing) = await Create(cache).GetQuestionAsync(_sessionId);
        Assert.False(missing);
        Assert.NotNull(question);
        Assert.Equal(1, question.QuestionNumber);
        Assert.Equal(2, question.TotalQuestions);
        Assert.Equal(candidate.Text, question.Text);
        Assert.Equal(candidate.Options, question.Options);
        Assert.Equal(15.0, question.TimeLimitSeconds);
        Assert.True(cache.TryGetValue<StoredGeoQuestion>($"geo-question:{question.QuestionId}", out var stored));
        Assert.NotNull(stored);
        Assert.Equal(_sessionId, stored.SessionId);
        Assert.Equal(candidate.CorrectOptionIndex, stored.CorrectOptionIndex);
        _repository.Verify(r => r.GetCountriesAsync(It.IsAny<CancellationToken>()), Times.Once);
        _generator.Verify(g => g.GenerateCandidates(It.IsAny<IReadOnlyList<string>>(), It.IsAny<IReadOnlyList<Country>>(), It.IsAny<Random?>()), Times.Once);
    }

    [Fact]
    public async Task GetQuestion_DuplicateCandidate_SkipsToUnusedCandidate()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var session = SetSession();
        Assert.True(session.TryRecordQuestion(Candidate().Key, out _));
        var next = Candidate("LV") with { Text = "Next question" };
        SetCandidates(Candidate(), next);
        var (question, missing) = await Create(cache).GetQuestionAsync(_sessionId);
        Assert.False(missing);
        Assert.NotNull(question);
        Assert.Equal(2, question.QuestionNumber);
        Assert.Equal(next.Text, question.Text);
    }

    [Fact]
    public async Task GetQuestion_NoCandidates_ReturnsNullWithoutMissingSession()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        SetSession();
        SetCandidates();
        var (question, missing) = await Create(cache).GetQuestionAsync(_sessionId);
        Assert.Null(question);
        Assert.False(missing);
    }
}
