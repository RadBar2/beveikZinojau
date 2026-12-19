using beveikZinojau.lt.Data;
using beveikZinojau.lt.Services.History.HistoryGameInterfaces;
using beveikZinojau.lt.Services.History.HistoryGameModels;
using Microsoft.EntityFrameworkCore;

namespace beveikZinojau.lt.Services.History;

public sealed class DbHistoryRepository : IHistoryRepository
{
    private readonly AppDbContext _db;

    public DbHistoryRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<HistoryEvent>> GetEventsAsync(CancellationToken cancellationToken = default)
    {
        return await _db.HistoryEvents.AsNoTracking().ToListAsync(cancellationToken);
    }
}
