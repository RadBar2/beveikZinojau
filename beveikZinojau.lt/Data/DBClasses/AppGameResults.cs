using System;
using System.Collections.Generic;
using System.Text;
using beveikZinojau.lt.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace beveikZinojau.lt.Data.DBClasses;

[Index(nameof(CategoryId), nameof(PlayedAt))]
[Index(nameof(UserId))]
public class AppGameResults
{
    public int Id { get; set; }
    public string UserId { get; set; } = default!;
    public AppUser User { get; set; } = default!;
    public int CategoryId { get; set; }
    public AppCategory Category { get; set; } = default!;
    public DifficultyLevel Difficulty { get; set; }
    public int Score { get; set; } // win or lose
    public int QuestionsAnswered { get; set; }
    public int CorrectAnswers { get; set; }
    public double TotalAnswerTimeSeconds { get; set; }
    public DateTime PlayedAt { get; set; } = DateTime.UtcNow;
    public int? BestStreak { get; set; }
    public bool? IsMultiplayer { get; set; }
}
