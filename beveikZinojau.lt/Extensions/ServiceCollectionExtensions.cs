using beveikZinojau.lt.GameRoom;
using beveikZinojau.lt.Scoring;
using beveikZinojau.lt.Scoring.StatsAndScoringInterfaces;

namespace beveikZinojau.lt.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApplicationServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddScoped<IStatsTracker, StatsTracker>();

        var scoringConfig = configuration
            .GetSection("Scoring")
            .Get<ScoringConfig>() ?? new ScoringConfig();

        services.AddSingleton(scoringConfig);
        services.AddSingleton<IScoringCalculator, ScoringCalculator>();

        services.AddSingleton<GameRoomManager>();

        return services;
    }
}
