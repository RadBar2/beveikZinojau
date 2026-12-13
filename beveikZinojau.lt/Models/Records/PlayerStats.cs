namespace beveikZinojau.lt.Models.Records;

public readonly record struct PlayerStats(
    int Answered,
    int Correct,
    int Points,
    double TotalAnswerTimeSeconds)
{
    public int CurrentStreak { get; init; }
    public int BestStreak { get; init; }

    public static PlayerStats FromProgress(PlayerProgress progress)
    {
        return new PlayerStats(
            progress.AnsweredQuestions,
            progress.CorrectAnswers,
            progress.Points,
            progress.TotalAnswerTimeSeconds)
        {
            CurrentStreak = progress.CurrentStreak,
            BestStreak = progress.BestStreak
        };
    }
}
