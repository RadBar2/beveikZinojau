using beveikZinojau.lt.Services.Accentuation.AccentuationGameRecords;

namespace beveikZinojau.lt.Services.Accentuation.AccentuationGameInterfaces;

public interface IAccentuationSessionService
{
    (AccentuationSessionCreated? Session, string? Error) CreateSession(AccentuationSessionCreateRequest request, string? userId = null);
    AccentuationSession? GetSession(Guid sessionId);
}
