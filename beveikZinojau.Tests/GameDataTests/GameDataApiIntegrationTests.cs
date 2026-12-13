using System.Net;
using System.Net.Http.Json;
using beveikZinojau.lt.Data;
using beveikZinojau.lt.Data.DBClasses;
using beveikZinojau.lt.Models.Enums;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameModels;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameRecords;
using beveikZinojau.lt.Services.ServiceHelpers.Authentication;
using beveikZinojau.lt.Services.ServiceHelpers.Statistics;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace beveikZinojau.Tests.GameDataTests;

public class GameDataApiIntegrationTests
{
    [Fact]
    public async Task LoggedInAccentuationGame_SavesToDbAndShowsUpInLeaderboardAndStats()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        using var factory = await CreateFactoryAsync(connection);
        using var client = factory.CreateClient();

        // 1. Register & login
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/register",
            new RegisterRequest("StatsHero", "stats@example.com", "StrongPassword123!"))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/login",
            new LoginRequest("StatsHero", "StrongPassword123!"))).StatusCode);

        // 2. Play a 1-question Accentuation round while logged in
        var sessionRes = await client.PostAsJsonAsync("/api/accentuation/session",
            new { questionCount = 1, levels = new[] { 1 }, isMultiplayer = false });
        Assert.Equal(HttpStatusCode.OK, sessionRes.StatusCode);
        var session = await sessionRes.Content.ReadFromJsonAsync<AccentuationSessionCreated>();
        Assert.NotNull(session);

        string baseUrl = $"/api/accentuation/session/{session.SessionId}";

        var q = await (await client.PostAsync($"{baseUrl}/questions", content: null))
            .Content.ReadFromJsonAsync<AccentuationQuestionIssued>();
        Assert.NotNull(q);

        var aRes = await client.PostAsJsonAsync($"{baseUrl}/answer", new
        {
            playerId = session.PlayerId,
            questionId = q.QuestionId,
            selectedPosition = 1,
            selectedAccentType = "RIGHT"
        });
        Assert.Equal(HttpStatusCode.OK, aRes.StatusCode);

        var result = await client.GetFromJsonAsync<AccentuationGameResult>(
            $"{baseUrl}/result?playerId={session.PlayerId}");
        Assert.NotNull(result);
        Assert.True(result.Saved);
        Assert.True(result.TotalPoints > 0);

        // 3. Verify leaderboard, stats,sSummary, and by-mode endpoints return saved DB data
        var leaderboard = await client.GetFromJsonAsync<List<LeaderBoardEntry>>("/api/leaderboard");
        Assert.NotNull(leaderboard);
        Assert.Single(leaderboard);
        Assert.Equal("StatsHero", leaderboard[0].username);
        Assert.Equal(result.TotalPoints, leaderboard[0].score);

        var stats = await client.GetFromJsonAsync<List<StatisticsEntry>>("/api/stats/StatsHero");
        Assert.NotNull(stats);
        Assert.Single(stats);
        Assert.Equal("Kirčiavimas", stats[0].Category);
        Assert.Equal(1, stats[0].GamesPlayed);

        var summary = await client.GetFromJsonAsync<PlayerSummary>("/api/stats/StatsHero/summary");
        Assert.NotNull(summary);
        Assert.Equal(1, summary.GamesPlayed);
        Assert.Equal(1.0, summary.WinRate);
        Assert.Equal(1.0, summary.Accuracy);
        Assert.True(summary.AverageAnswerTimeSeconds >= 0);

        var singleMode = await client.GetFromJsonAsync<List<ModeStatisticsEntry>>("/api/stats/StatsHero/by-mode?mode=single");
        Assert.NotNull(singleMode);
        Assert.Single(singleMode);

        var allMode = await client.GetFromJsonAsync<List<ModeStatisticsEntry>>("/api/stats/StatsHero/by-mode?mode=all");
        Assert.NotNull(allMode);
        Assert.Single(allMode);

        var multiMode = await client.GetFromJsonAsync<List<ModeStatisticsEntry>>("/api/stats/StatsHero/by-mode?mode=multi");
        Assert.NotNull(multiMode);
        Assert.Empty(multiMode);

        var unknownMode = await client.GetFromJsonAsync<List<ModeStatisticsEntry>>("/api/stats/StatsHero/by-mode?mode=unknown");
        Assert.NotNull(unknownMode);
        Assert.Empty(unknownMode);

        var invalidMode = await client.GetAsync("/api/stats/StatsHero/by-mode?mode=bogus");
        Assert.Equal(HttpStatusCode.BadRequest, invalidMode.StatusCode);
    }

    [Fact]
    public async Task LeaderboardAndByMode_MultipleUsersAndModes_RanksAndFiltersCorrectly()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        using var factory = await CreateFactoryAsync(connection);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var u1 = new AppUser { Id = "u1", UserName = "Greta" };
            var u2 = new AppUser { Id = "u2", UserName = "Rokas" };
            var cat = new AppCategory { CategoryName = "Kirčiavimas" };
            db.Users.AddRange(u1, u2);
            db.Categories.Add(cat);
            await db.SaveChangesAsync();

            db.GameResults.AddRange(
                new AppGameResults { UserId = u1.Id, CategoryId = cat.Id, Difficulty = DifficultyLevel.Easy, Score = 150, QuestionsAnswered = 3, CorrectAnswers = 3, TotalAnswerTimeSeconds = 6, BestStreak = 3, IsMultiplayer = true },
                new AppGameResults { UserId = u1.Id, CategoryId = cat.Id, Difficulty = DifficultyLevel.Medium, Score = 50, QuestionsAnswered = 3, CorrectAnswers = 1, TotalAnswerTimeSeconds = 9, BestStreak = 1, IsMultiplayer = null },
                new AppGameResults { UserId = u2.Id, CategoryId = cat.Id, Difficulty = DifficultyLevel.Hard, Score = 400, QuestionsAnswered = 3, CorrectAnswers = 3, TotalAnswerTimeSeconds = 4, BestStreak = 3, IsMultiplayer = false }
            );
            await db.SaveChangesAsync();
        }

        using var client = factory.CreateClient();

        // Rokas (400) should rank above Greta (200)
        var leaderboard = await client.GetFromJsonAsync<List<LeaderBoardEntry>>("/api/leaderboard");
        Assert.NotNull(leaderboard);
        Assert.Equal(2, leaderboard.Count);
        Assert.Equal("Rokas", leaderboard[0].username);
        Assert.Equal(400, leaderboard[0].score);
        Assert.Equal("Greta", leaderboard[1].username);
        Assert.Equal(200, leaderboard[1].score);

        // Mode filtering for Greta: multi=150, unknown=50, all=200
        var GretaMulti = await client.GetFromJsonAsync<List<ModeStatisticsEntry>>("/api/stats/Greta/by-mode?mode=multi");
        Assert.Equal(150, GretaMulti!.Single().TotalScore);

        var GretaUnknown = await client.GetFromJsonAsync<List<ModeStatisticsEntry>>("/api/stats/Greta/by-mode?mode=unknown");
        Assert.Equal(50, GretaUnknown!.Single().TotalScore);

        var GretaAll = await client.GetFromJsonAsync<List<ModeStatisticsEntry>>("/api/stats/Greta/by-mode?mode=all");
        Assert.Equal(200, GretaAll!.Single().TotalScore);

        // User with no stats -> empty summary
        var emptySummary = await client.GetFromJsonAsync<PlayerSummary>("/api/stats/Nobody/summary");
        Assert.NotNull(emptySummary);
        Assert.Equal(0, emptySummary.GamesPlayed);
        Assert.Equal(0, emptySummary.Accuracy);
    }

    private static async Task<WebApplicationFactory<Program>> CreateFactoryAsync(SqliteConnection connection)
    {
        var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
                    services.RemoveAll<DbContextOptions<AppDbContext>>();
                    services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
                });
            });

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();

        db.AccentuationEntries.Add(new AccentuationEntry
        {
            Level = 1,
            Word = "namas",
            AccentedWord = "na\u0301mas",
            Position = 1,
            AccentType = "RIGHT",
            Explanations = ["4 kirčiuotė"],
            Rule = "Test rule"
        });
        await db.SaveChangesAsync();

        return factory;
    }
}
