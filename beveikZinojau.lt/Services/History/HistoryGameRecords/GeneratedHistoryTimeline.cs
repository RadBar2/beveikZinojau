using beveikZinojau.lt.Services.History.HistoryGameModels;

namespace beveikZinojau.lt.Services.History.HistoryGameRecords;

public sealed record GeneratedHistoryTimeline(
    string SignatureKey,
    IReadOnlyList<TimelineCardDto> ShuffledCards,
    IReadOnlyList<HistoryEvent> CorrectChronologicalEvents
);
