using beveikZinojau.lt.Models;
using beveikZinojau.lt.Services.Geography.GeoGameRecords;
using beveikZinojau.lt.Services.Geography.GeoGameInterfaces;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using Microsoft.Extensions.Caching.Memory;

namespace beveikZinojau.lt.Services.Geography;

public class GeoSessionService : IGeoSessionService
{
    private readonly IMemoryCache _cache;

    private static readonly HashSet<string> SupportedQuestionTypes = new()
    {
        "capital",
        "flag",
        "map",
        "outline",
        "neighbour"
    };

    public GeoSessionService(IMemoryCache cache)
    {
        _cache = cache;
    }

    public (GeoSessionCreated? Session, string? Error)
        CreateSession(GeoSessionCreateRequest request, string? userId = null)
    {
        if (request.QuestionCount <= 0)
            return (null, "Question count must be positive.");

        List<string> selectedTypes = (request.QuestionTypes ?? new())
            .Where(type => !string.IsNullOrWhiteSpace(type))
            .Select(type => type.Trim().ToLowerInvariant())
            .Distinct()
            .ToList();

        if (selectedTypes.Count == 0)
            return (null, "Select at least one question type.");

        if (selectedTypes.Any(type => !SupportedQuestionTypes.Contains(type)))
            return (null, "Unknown question type selected.");

        Guid sessionId = Guid.NewGuid();

        GameSession<GeoQuestionKey, string> session = new(
            questionCount: request.QuestionCount,
            categories: selectedTypes,
            userId: userId,
            isMultiplayer: request.IsMultiplayer,
            seed: request.Seed
        );

        _cache.Set(
            $"geo-session:{sessionId}",
            session,
            TimeSpan.FromMinutes(30)
        );

        Guid playerId = session.AddPlayer();

        return (new GeoSessionCreated(
            sessionId,
            session.QuestionCount,
            session.Categories,
            playerId
        ), null);
    }

    public GameSession<GeoQuestionKey, string>? GetSession(Guid sessionId)
    {
        _cache.TryGetValue<GameSession<GeoQuestionKey, string>>(
            $"geo-session:{sessionId}", out var session);

        return session;
    }
}
