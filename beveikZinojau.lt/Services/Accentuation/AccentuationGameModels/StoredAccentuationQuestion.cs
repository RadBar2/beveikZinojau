using beveikZinojau.lt.Models;
namespace beveikZinojau.lt.Services.Accentuation.AccentuationGameModels;

public class StoredAccentuationQuestion : MultiplayerTimedQuestion
{
    private readonly object _sync = new();
    private readonly HashSet<Guid> _answeredPlayers = new();

    public int Level { get; init; }
    public string Word { get; init; } = string.Empty;
    public string AccentedWord { get; init; } = string.Empty;
    public int CorrectPosition { get; init; }
    public string CorrectAccentType { get; init; } = string.Empty;
    public string Rule { get; init; } = string.Empty;


    public bool TryMarkAnswered(Guid playerId)
    {
        lock (_sync)
        {
            return _answeredPlayers.Add(playerId);
        }
    }
}
