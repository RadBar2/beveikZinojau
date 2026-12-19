using System.Text.Json;
using beveikZinojau.lt.Controllers;
using beveikZinojau.lt.Data;
using beveikZinojau.lt.Data.DBClasses;
using beveikZinojau.lt.Extensions;
using beveikZinojau.lt.GameRoom;
using beveikZinojau.lt.Models.Enums;
using beveikZinojau.lt.Scoring;
using beveikZinojau.lt.Scoring.StatsAndScoringInterfaces;
using beveikZinojau.lt.Services;
using beveikZinojau.lt.Services.ServiceHelpers.Statistics;
using beveikZinojau.lt.Services.ServiceInterfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;

namespace beveikZinojau.Tests.GameDataTests;

public class GameDataUnitTests
{
    [Fact]
    public async Task GameDataController_ValidEndpoints_ReturnOkFromService()
    {
        var serviceMock = new Mock<IGameResultService>();
        var leaderboard = new List<LeaderBoardEntry> { new("Jonas", 250) };
        var stats = new List<StatisticsEntry> { new("Geografija", 250, 2, 2, 0, 10, 9, 25.0) { BestStreak = 5 } };
        var summary = new PlayerSummary(250, 2, 2, 10, 9, 25.0);
        var byMode = new List<ModeStatisticsEntry> { new("Geografija", 250, 2, 10, 9, 25.0, 5) };

        serviceMock.Setup(s => s.GetTopNUsersAsync(10)).ReturnsAsync(leaderboard);
        serviceMock.Setup(s => s.GetUserStatsAsync("Jonas")).ReturnsAsync(stats);
        serviceMock.Setup(s => s.GetUserSummaryAsync("Jonas")).ReturnsAsync(summary);
        serviceMock.Setup(s => s.GetUserStatsByModeAsync("Jonas", "single")).ReturnsAsync(byMode);

        var controller = new GameDataController(serviceMock.Object);

        var lbResult = Assert.IsType<OkObjectResult>(await controller.GetLeaderboard());
        Assert.Same(leaderboard, lbResult.Value);

        var statsResult = Assert.IsType<OkObjectResult>(await controller.GetUserStats("Jonas"));
        Assert.Same(stats, statsResult.Value);

        var summaryResult = Assert.IsType<OkObjectResult>(await controller.GetUserSummary("Jonas"));
        Assert.Same(summary, summaryResult.Value);

        var modeResult = Assert.IsType<OkObjectResult>(await controller.GetUserStatsByMode("Jonas", "single"));
        Assert.Same(byMode, modeResult.Value);
    }

    [Fact]
    public async Task GameDataController_GetUserStatsByMode_InvalidMode_ReturnsBadRequest()
    {
        var serviceMock = new Mock<IGameResultService>();
        var controller = new GameDataController(serviceMock.Object);

        var result = Assert.IsType<BadRequestObjectResult>(await controller.GetUserStatsByMode("Jonas", "ranked"));
        Assert.Equal("Unknown game mode.", result.Value);
        serviceMock.Verify(s => s.GetUserStatsByModeAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public void PlayerSummary_FromStats_ComputesTotalsAndSafeDivisions()
    {
        var empty = PlayerSummary.FromStats(Array.Empty<AppUserStats>());
        Assert.Equal(0, empty.TotalScore);
        Assert.Equal(0, empty.WinRate);
        Assert.Equal(0, empty.Accuracy);
        Assert.Equal(0, empty.AverageAnswerTimeSeconds);

        var summary = PlayerSummary.FromStats(
        [
            new AppUserStats
            {
                TotalScore = 100,
                GamesPlayed = 2,
                GamesWon = 1,
                TotalQuestions = 10,
                CorrectAnswers = 8,
                TotalAnswerTimeSeconds = 20.0
            },
            new AppUserStats
            {
                TotalScore = 200,
                GamesPlayed = 2,
                GamesWon = 2,
                TotalQuestions = 10,
                CorrectAnswers = 6,
                TotalAnswerTimeSeconds = 30.0
            }
        ]);

        Assert.Equal(300, summary.TotalScore);
        Assert.Equal(4, summary.GamesPlayed);
        Assert.Equal(3, summary.GamesWon);
        Assert.Equal(0.75, summary.WinRate);
        Assert.Equal(0.7, summary.Accuracy);
        Assert.Equal(2.5, summary.AverageAnswerTimeSeconds);
    }

    [Fact]
    public async Task GameResultService_AndMultiplayerStatsController_QueryStatsCorrectly()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var db = new AppDbContext(options);
        await db.Database.EnsureCreatedAsync();

        var Jonas = new AppUser { Id = "u1", UserName = "Jonas" };
        var Ona = new AppUser { Id = "u2", UserName = "Ona" };
        var geo = new AppCategory { CategoryName = "Geografija" };
        db.Users.AddRange(Jonas, Ona);
        db.Categories.Add(geo);
        await db.SaveChangesAsync();

        db.GameResults.AddRange(
            new AppGameResults
            {
                UserId = Jonas.Id,
                CategoryId = geo.Id,
                Difficulty = DifficultyLevel.Easy,
                Score = 150,
                QuestionsAnswered = 5,
                CorrectAnswers = 4,
                TotalAnswerTimeSeconds = 12.5,
                IsMultiplayer = false,
                BestStreak = 3
            },
            new AppGameResults
            {
                UserId = Jonas.Id,
                CategoryId = geo.Id,
                Difficulty = DifficultyLevel.Medium,
                Score = 200,
                QuestionsAnswered = 5,
                CorrectAnswers = 5,
                TotalAnswerTimeSeconds = 10.0,
                IsMultiplayer = true,
                BestStreak = 5
            },
            new AppGameResults
            {
                UserId = Jonas.Id,
                CategoryId = geo.Id,
                Difficulty = DifficultyLevel.Hard,
                Score = 50,
                QuestionsAnswered = 2,
                CorrectAnswers = 1,
                TotalAnswerTimeSeconds = 8.0,
                IsMultiplayer = null,
                BestStreak = 1
            },
            new AppGameResults
            {
                UserId = Ona.Id,
                CategoryId = geo.Id,
                Difficulty = DifficultyLevel.Easy,
                Score = 90,
                QuestionsAnswered = 5,
                CorrectAnswers = 3,
                TotalAnswerTimeSeconds = 15.0,
                IsMultiplayer = false
            });

        db.UserStats.Add(new AppUserStats
        {
            UserId = Jonas.Id,
            CategoryId = geo.Id,
            TotalScore = 400,
            GamesPlayed = 3,
            GamesWon = 3,
            GamesLost = 0,
            TotalQuestions = 12,
            CorrectAnswers = 10,
            TotalAnswerTimeSeconds = 30.5,
            BestStreak = 5
        });

        db.MultiplayerOutcomes.AddRange(
            new AppMultiplayerOutcome { MatchId = Guid.NewGuid(), UserId = Jonas.Id, Won = true, Left = false },
            new AppMultiplayerOutcome { MatchId = Guid.NewGuid(), UserId = Jonas.Id, Won = true, Left = false },
            new AppMultiplayerOutcome { MatchId = Guid.NewGuid(), UserId = Jonas.Id, Won = false, Left = false });
        await db.SaveChangesAsync();

        var service = new GameResultService(db);

        var top1 = await service.GetTopNUsersAsync(1);
        Assert.Single(top1);
        Assert.Equal("Jonas", top1[0].username);
        Assert.Equal(400, top1[0].score);

        var userStats = await service.GetUserStatsAsync("Jonas");
        Assert.Single(userStats);
        Assert.Equal(5, userStats[0].BestStreak);

        var summary = await service.GetUserSummaryAsync("Jonas");
        Assert.Equal(400, summary.TotalScore);
        Assert.Equal(3, summary.GamesPlayed);

        var allMode = await service.GetUserStatsByModeAsync("Jonas", "all");
        var singleMode = await service.GetUserStatsByModeAsync("Jonas", "single");
        var multiMode = await service.GetUserStatsByModeAsync("Jonas", "multi");
        var unknownMode = await service.GetUserStatsByModeAsync("Jonas", "unknown");

        Assert.Equal(400, allMode[0].TotalScore);
        Assert.Equal(150, singleMode[0].TotalScore);
        Assert.Equal(200, multiMode[0].TotalScore);
        Assert.Equal(50, unknownMode[0].TotalScore);

        await Assert.ThrowsAsync<ArgumentException>(() => service.GetUserStatsByModeAsync("Jonas", "bogus"));

        var mpController = new MultiplayerStatsController(db);
        var mpOk = Assert.IsType<OkObjectResult>(await mpController.GetOutcomes("Jonas"));
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(mpOk.Value));
        Assert.Equal(2, doc.RootElement.GetProperty("Wins").GetInt32());
        Assert.Equal(1, doc.RootElement.GetProperty("Losses").GetInt32());
    }

    [Fact]
    public void ServiceCollectionExtensions_AddApplicationServices_RegistersExpectedServices()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Scoring:BasePoints"] = "120"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddApplicationServices(config);

        Assert.Contains(services, s => s.ServiceType == typeof(IStatsTracker));
        Assert.Contains(services, s => s.ServiceType == typeof(IScoringCalculator));
        Assert.Contains(services, s => s.ServiceType == typeof(GameRoomManager));

        var scoringConfig = services.Single(s => s.ServiceType == typeof(ScoringConfig)).ImplementationInstance as ScoringConfig;
        Assert.NotNull(scoringConfig);
        Assert.Equal(120, scoringConfig.BasePoints);
    }
}