using beveikZinojau.lt.Services.Geography.GeoGameModels;
using beveikZinojau.lt.Services.Geography.GeoGameRecords;
using beveikZinojau.lt.Services.Mathematics.MathGameEnum;
using beveikZinojau.lt.Services.Mathematics.MathGameModels;
using beveikZinojau.lt.Services.Mathematics.MathGameRecords;

namespace beveikZinojau.lt.Services.Mathematics.MathGameInterfaces;

public interface IMathGameService
{
    (MathAnswerChecked? Answer, MathGameError Error) CheckAnswer(Guid sessionId, MathAnswerRequest request);
    (GeoSessionCreated? Session, string? Error) CreateSession(GeoSessionCreateRequest request, string? userId = null);
    (MathQuestionIssued? Question, bool SessionMissing) GetQuestion(Guid sessionId);
    Task<(GeoGameResult? Result, MathGameError Error)> GetResultAsync(Guid sessionId, Guid playerId);
}
