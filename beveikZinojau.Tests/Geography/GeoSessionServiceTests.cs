using beveikZinojau.lt.Services.Geography;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using Microsoft.Extensions.Caching.Memory;

namespace beveikZinojau.Tests.Geography;

[Trait("Category", "Unit")]
public class GeoSessionServiceTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void CreateSession_NonPositiveCount_ReturnsError(int count)
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new GeoSessionService(cache);
        var (session, error) = service.CreateSession(new GeoSessionCreateRequest
        {
            QuestionCount = count,
            QuestionTypes = ["capital"]
        });
        Assert.Null(session);
        Assert.Equal("Question count must be positive.", error);
    }

    [Fact]
    public void CreateSession_NoTypes_ReturnsError()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new GeoSessionService(cache);
        var (session, error) = service.CreateSession(new GeoSessionCreateRequest
        {
            QuestionCount = 2,
            QuestionTypes = ["", " "]
        });
        Assert.Null(session);
        Assert.Equal("Select at least one question type.", error);
    }

    [Fact]
    public void CreateSession_UnknownType_ReturnsError()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new GeoSessionService(cache);
        var (session, error) = service.CreateSession(new GeoSessionCreateRequest
        {
            QuestionCount = 2,
            QuestionTypes = ["capital", "invalid"]
        });
        Assert.Null(session);
        Assert.Equal("Unknown question type selected.", error);
    }

    [Fact]
    public void CreateSession_ValidRequest_NormalizesTypesAndStoresSession()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new GeoSessionService(cache);
        var (created, error) = service.CreateSession(new GeoSessionCreateRequest
        {
            QuestionCount = 3,
            QuestionTypes = [" CAPITAL ", "flag", "capital", ""],
            IsMultiplayer = true,
            Seed = 123
        }, "user-42");
        Assert.Null(error);
        Assert.NotNull(created);
        Assert.Equal(3, created.QuestionCount);
        Assert.Equal(new[] { "capital", "flag" }, created.QuestionTypes.ToArray());
        var session = service.GetSession(created.SessionId);
        Assert.NotNull(session);
        Assert.Equal("user-42", session.UserId);
        Assert.Equal(true, session.IsMultiplayer);
        Assert.True(session.HasPlayer(created.PlayerId));
    }

    [Fact]
    public void GetSession_UnknownId_ReturnsNull()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        Assert.Null(new GeoSessionService(cache).GetSession(Guid.NewGuid()));
    }
}