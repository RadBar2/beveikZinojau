using beveikZinojau.lt.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace beveikZinojau.lt.Controllers;

[ApiController]
[Route("api/stats")]
public sealed class MultiplayerStatsController(AppDbContext db) : ControllerBase
{
    [HttpGet("{username}/multiplayer-outcomes")]
    public async Task<IActionResult> GetOutcomes(string username)
    {
        var outcomes = await db.MultiplayerOutcomes.AsNoTracking()
            .Where(o => o.User.UserName == username)
            .GroupBy(o => o.Won)
            .Select(g => new { Won = g.Key, Count = g.Count() })
            .ToListAsync();
        return Ok(new
        {
            Wins = outcomes.Where(o => o.Won).Sum(o => o.Count),
            Losses = outcomes.Where(o => !o.Won).Sum(o => o.Count)
        });
    }
}
