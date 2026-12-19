using beveikZinojau.lt.Data;
using beveikZinojau.lt.Models;
using beveikZinojau.lt.Services.Geography.GeoGameInterfaces;
using Microsoft.EntityFrameworkCore;

namespace beveikZinojau.lt.Services.Geography;

public sealed class DbCountryRepository : ICountryRepository
{
    private readonly AppDbContext _db;

    public DbCountryRepository(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<Country>> GetCountriesAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Countries.AsNoTracking().ToListAsync(cancellationToken);
    }
}
