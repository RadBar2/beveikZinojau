using beveikZinojau.lt.Services.Accentuation.AccentuationGameEnum;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameRecords;

namespace beveikZinojau.lt.Services.Accentuation.AccentuationGameInterfaces;

public interface IAccentuationResultService
{
    Task<(AccentuationGameResult? Result, AccentuationGameError Error)> GetResultAsync(Guid sessionId, Guid playerId);
}
