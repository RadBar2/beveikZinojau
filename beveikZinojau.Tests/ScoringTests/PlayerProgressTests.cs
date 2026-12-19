
using beveikZinojau.lt.Models;

namespace beveikZinojau.Tests.ScoringTests;

public class PlayerProgressTests
{
    [Fact]
    public void NewPlayer_HasZeroStreak()
    {
        var progress = new PlayerProgress();

        Assert.Equal(0, progress.CurrentStreak);
        Assert.Equal(0, progress.BestStreak);
    }

    [Fact]
    public void RecordAnswer_CorrectAnswers_IncreaseStreak()
    {
        var progress = new PlayerProgress();

        progress.RecordAnswer(true, 100, 2);
        progress.RecordAnswer(true, 100, 3);
        progress.RecordAnswer(true, 100, 1);

        Assert.Equal(3, progress.CurrentStreak);
        Assert.Equal(3, progress.BestStreak);
        Assert.Equal(3, progress.CorrectAnswers);
        Assert.Equal(300, progress.Points);
    }

    [Fact]
    public void RecordAnswer_IncorrectAnswer_ResetsCurrentStreak()
    {
        var progress = new PlayerProgress();

        progress.RecordAnswer(true, 100, 2);
        progress.RecordAnswer(true, 100, 3);
        progress.RecordAnswer(false, 0, 4);

        Assert.Equal(0, progress.CurrentStreak);
        Assert.Equal(2, progress.BestStreak);
    }

    [Fact]
    public void RecordAnswer_NewRecord_UpdatesBestStreak()
    {
        var progress = new PlayerProgress();

        progress.RecordAnswer(true, 100, 2);
        progress.RecordAnswer(false, 0, 3);

        progress.RecordAnswer(true, 100, 2);
        progress.RecordAnswer(true, 100, 2);
        progress.RecordAnswer(true, 100, 2);

        Assert.Equal(3, progress.CurrentStreak);
        Assert.Equal(3, progress.BestStreak);
    }

    [Fact]
    public void RecordAnswer_PartialPoints_DoNotIncreaseStreak()
    {
        var progress = new PlayerProgress();

        progress.RecordAnswer(true, 100, 2);
        progress.RecordAnswer(false, 50, 3);

        Assert.Equal(0, progress.CurrentStreak);
        Assert.Equal(1, progress.BestStreak);
        Assert.Equal(150, progress.Points);
        Assert.Equal(1, progress.CorrectAnswers);
        Assert.Equal(2, progress.AnsweredQuestions);
    }
}
