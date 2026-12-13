using beveikZinojau.lt.Models.Enums;
using beveikZinojau.lt.Models.Structs;

namespace beveikZinojau.lt.Scoring.StatsAndScoringInterfaces;

public interface IScoringCalculator
{
    int Calculate(bool isCorrect, DifficultyLevel difficulty, AnswerTiming timing);
    double GetDifficultyMultiplier(DifficultyLevel difficulty);
}
