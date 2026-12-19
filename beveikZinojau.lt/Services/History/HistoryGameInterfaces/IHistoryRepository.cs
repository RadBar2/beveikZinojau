using beveikZinojau.lt.Services.History.HistoryGameModels;

namespace beveikZinojau.lt.Services.History.HistoryGameInterfaces;

public interface IHistoryRepository
{
    Task<IReadOnlyList<HistoryEvent>> GetEventsAsync(CancellationToken cancellationToken = default);
}
