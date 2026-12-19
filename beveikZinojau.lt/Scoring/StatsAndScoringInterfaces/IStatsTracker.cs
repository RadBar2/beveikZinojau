using beveikZinojau.lt.Data.DBClasses;

namespace beveikZinojau.lt.Scoring.StatsAndScoringInterfaces;

public interface IStatsTracker
{
    Task<int> GetOrCreateCategoryIdAsync(string categoryName);
    Task RecordGameAsync(AppGameResults results);
}
