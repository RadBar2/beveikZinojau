using beveikZinojau.lt.Models;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using beveikZinojau.lt.Services.Geography.GeoGameRecords;

namespace beveikZinojau.lt.Services.Geography.GeoGameInterfaces;

public interface IGeoSessionService
{
    (GeoSessionCreated? Session, string? Error) CreateSession(GeoSessionCreateRequest request, string? userId = null);
    GameSession<GeoQuestionKey, string>? GetSession(Guid sessionId);
}
