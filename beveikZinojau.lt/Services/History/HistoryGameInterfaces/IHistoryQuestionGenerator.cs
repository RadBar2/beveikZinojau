using beveikZinojau.lt.Models.Enums;
using beveikZinojau.lt.Services.History.HistoryGameModels;
using beveikZinojau.lt.Services.History.HistoryGameRecords;

namespace beveikZinojau.lt.Services.History.HistoryGameInterfaces;

public interface IHistoryQuestionGenerator
{
    GeneratedHistoryTimeline? GenerateTimeline(string scope, string period, DifficultyLevel difficulty, IReadOnlyList<HistoryEvent> allEvents, Random? random = null);
}
