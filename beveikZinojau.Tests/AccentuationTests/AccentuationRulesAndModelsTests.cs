using beveikZinojau.lt.Models.Enums;
using beveikZinojau.lt.Scoring.Accentuation;
using beveikZinojau.lt.Services.Accentuation;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameModels;

namespace beveikZinojau.Tests.AccentuationTests;

public class AccentuationRulesAndModelsTests
{
    [Fact]
    public void Rules_Constants_HaveExpectedValues()
    {
        Assert.Equal("Kirčiavimas", AccentuationQuestionRules.CategoryName);
        Assert.Equal(30.0, AccentuationQuestionRules.DefaultTimeLimitSeconds);
    }

    [Theory]
    [InlineData(1, DifficultyLevel.Easy)]
    [InlineData(2, DifficultyLevel.Easy)]
    [InlineData(3, DifficultyLevel.Medium)]
    [InlineData(4, DifficultyLevel.Medium)]
    [InlineData(5, DifficultyLevel.Hard)]
    [InlineData(99, DifficultyLevel.Hard)]
    public void GetDifficultyForLevel_ReturnsExpectedDifficulty(int level, DifficultyLevel expected)
    {
        Assert.Equal(expected, AccentuationQuestionRules.GetDifficultyForLevel(level));
    }

    [Fact]
    public void StoredQuestion_TryMarkAnswered_AllowsFirstAttemptAndRejectsDuplicate()
    {
        var question = new StoredAccentuationQuestion
        {
            SessionId = Guid.NewGuid(),
            Word = "namas",
            CorrectPosition = 1,
            CorrectAccentType = "RIGHT"
        };

        Guid player1 = Guid.NewGuid();
        Guid player2 = Guid.NewGuid();

        Assert.True(question.TryMarkAnswered(player1));
        Assert.False(question.TryMarkAnswered(player1));
        Assert.True(question.TryMarkAnswered(player2));
    }

    [Fact]
    public void AccentuationSession_SameSeed_ProducesDeterministicRandomSequence()
    {
        var sessionA = new AccentuationSession(5, [1, 2], null, seed: 12345);
        var sessionB = new AccentuationSession(5, [1, 2], null, seed: 12345);

        Assert.Equal(sessionA.NextRandom(), sessionB.NextRandom());
        Assert.Equal(sessionA.NextRandom(), sessionB.NextRandom());
        Assert.Equal(sessionA.NextRandom(), sessionB.NextRandom());
    }
}
