using beveikZinojau.lt.Data;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameInterfaces;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameModels;
using Microsoft.EntityFrameworkCore;

namespace beveikZinojau.lt.Services.Accentuation;

public sealed class DbAccentuationRepository : IAccentuationRepository
{
    private readonly AppDbContext _db;

    public DbAccentuationRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<AccentuationEntry>> GetEntriesAsync(
    IReadOnlyCollection<int> levels,
    CancellationToken cancellationToken = default)
    {
        List<int> selectedLevels = levels.ToList();

        return await _db.AccentuationEntries
            .AsNoTracking()
            .Where(entry => selectedLevels.Contains(entry.Level))
            .ToListAsync(cancellationToken);
    }
}
