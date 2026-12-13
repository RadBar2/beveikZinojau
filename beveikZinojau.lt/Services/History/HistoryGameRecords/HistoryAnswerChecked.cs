namespace beveikZinojau.lt.Services.History.HistoryGameRecords;

public record HistoryAnswerChecked(
    bool IsCorrect,
    IReadOnlyList<TimelineCardRevealedDto> CorrectTimeline,
    int PointsEarned,
    int TotalPoints
)
{
    public int CurrentStreak { get; init; }
    public int BestStreak { get; init; }
}
