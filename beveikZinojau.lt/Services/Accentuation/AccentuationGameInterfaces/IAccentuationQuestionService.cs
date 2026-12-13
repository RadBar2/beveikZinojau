using beveikZinojau.lt.Services.Accentuation.AccentuationGameRecords;

namespace beveikZinojau.lt.Services.Accentuation.AccentuationGameInterfaces;

public interface IAccentuationQuestionService
{
    Task<(AccentuationQuestionIssued? Question, bool SessionMissing)> GetQuestionAsync(Guid sessionId, CancellationToken cancellationToken = default);
}
