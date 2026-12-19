using beveikZinojau.lt.Services.History.HistoryGameEnum;
using beveikZinojau.lt.Services.History.HistoryGameRecords;

namespace beveikZinojau.lt.Services.History.HistoryGameInterfaces;

public interface IHistoryGameService
{
    (HistoryAnswerChecked? Answer, HistoryGameError Error) CheckAnswer(Guid sessionId, HistoryAnswerRequest request);
    (HistorySessionCreated? Session, string? Error) CreateSession(HistorySessionCreateRequest request, string? userId = null);
    Task<(HistoryQuestionIssued? Question, bool SessionMissing)> GetQuestionAsync(Guid sessionId);
    Task<(HistoryGameResult? Result, HistoryGameError Error)> GetResultAsync(Guid sessionId, Guid playerId);
}
