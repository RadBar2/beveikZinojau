using System;
using System.Collections.Generic;
using System.Text;

namespace beveikZinojau.lt.Services.Mathematics.MathGameRecords;

public record MathAnswerChecked(
bool IsCorrect,
int CorrectAnswer,
int PointsEarned,
int TotalPoints
)
{
    public int CurrentStreak { get; init; }
    public int BestStreak { get; init; }
}
