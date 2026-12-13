using Microsoft.EntityFrameworkCore;

namespace beveikZinojau.lt.Data.DBClasses;

[PrimaryKey(nameof(MatchId), nameof(UserId))]
[Index(nameof(UserId))]
public sealed class AppMultiplayerOutcome
{
    public Guid MatchId { get; set; }
    public string UserId { get; set; } = default!;
    public AppUser User { get; set; } = default!;
    public bool Won { get; set; }
    public bool Left { get; set; }
}
