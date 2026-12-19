using System;
using beveikZinojau.lt.Models.Enums;
using beveikZinojau.lt.Models.Structs;
using beveikZinojau.lt.Scoring.StatsAndScoringInterfaces;

namespace beveikZinojau.lt.Scoring;

public class ScoringCalculator : IScoringCalculator
{
    private readonly ScoringConfig _config;

    public ScoringCalculator(ScoringConfig config)
    {
        _config = config;
    }

    public int Calculate(bool isCorrect, DifficultyLevel difficulty, AnswerTiming timing)
    {
        if (!isCorrect || !timing.IsWithinLimit)
        {
            return 0;
        }
        double speedMultiplier = 1 - (1 - _config.CorrectAnswerShare) * timing.Ratio;

        double points = _config.BasePoints * speedMultiplier * GetDifficultyMultiplier(difficulty);

        return (int)System.Math.Round(points);
    }

    public double GetDifficultyMultiplier(DifficultyLevel difficulty)
    {
        return difficulty switch
        {
            DifficultyLevel.Easy => _config.EasyMultiplier,
            DifficultyLevel.Medium => _config.MediumMultiplier,
            DifficultyLevel.Hard => _config.HardMultiplier,
            _ => throw new ArgumentOutOfRangeException(nameof(difficulty), difficulty, null)
        };
    }
}
