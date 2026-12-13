using beveikZinojau.lt.Models;
using beveikZinojau.lt.Models.Enums;

namespace beveikZinojau.lt.Services.History;

public class HistorySession : GameSession<string>
{
    public string Scope { get; }
    public string Period { get; }
    public DifficultyLevel Difficulty { get; }

    public HistorySession(
        int questionCount,
        string scope,
        string period,
        DifficultyLevel difficulty,
        string? userId,
        bool? isMultiplayer = null,
        int? seed = null)
        : base(questionCount, userId, isMultiplayer, seed)
    {
        Scope = scope;
        Period = period;
        Difficulty = difficulty;
    }
}
