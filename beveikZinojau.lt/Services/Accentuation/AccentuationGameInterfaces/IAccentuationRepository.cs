using beveikZinojau.lt.Services.Accentuation.AccentuationGameModels;

namespace beveikZinojau.lt.Services.Accentuation.AccentuationGameInterfaces;

public interface IAccentuationRepository
{
    Task<IReadOnlyList<AccentuationEntry>> GetEntriesAsync(IReadOnlyCollection<int> levels, CancellationToken cancellationToken = default);
}
