using beveikZinojau.lt.Services.Accentuation.AccentuationGameEnum;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameRecords;

namespace beveikZinojau.lt.Services.Accentuation.AccentuationGameInterfaces;

public interface IAccentuationAnswerService
{
    (AccentuationAnswerChecked? Answer, AccentuationGameError Error) CheckAnswer(Guid sessionId, AccentuationAnswerRequest request);
}
