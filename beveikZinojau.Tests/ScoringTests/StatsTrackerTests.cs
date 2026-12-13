using beveikZinojau.lt.Data;
using beveikZinojau.lt.Data.DBClasses;
using beveikZinojau.lt.Models.Enums;
using beveikZinojau.lt.Scoring;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace beveikZinojau.Tests.ScoringTests;

public class StatsTrackerTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;
    private readonly StatsTracker _tracker;

    public StatsTrackerTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();

        _tracker = new StatsTracker(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    //helpers


    private AppUser AddUser(string name)
    {
        AppUser user = new AppUser { UserName = name };
        _db.Users.Add(user);
        _db.SaveChanges();
        return user;
    }

    private static AppGameResults MakeResult(
        string userId, int categoryId, int score,
        int answered = 10, int correct = 7, double seconds = 20.0)
    {
        return new AppGameResults
        {
            UserId = userId,
            CategoryId = categoryId,
            Difficulty = DifficultyLevel.Easy,
            Score = score,
            QuestionsAnswered = answered,
            CorrectAnswers = correct,
            TotalAnswerTimeSeconds = seconds
        };
    }

    private AppUserStats GetStats(string userId, int categoryId)
    {
        foreach (AppUserStats stats in _db.UserStats.ToList())
        {
            if (stats.UserId == userId && stats.CategoryId == categoryId)
            {
                return stats;
            }
        }
        throw new InvalidOperationException("Stats row not found.");
    }

    //GetOrCreateCategoryId

    [Fact]
    public async Task GetOrCreateCategoryId_NewCategory_CreatesCategory()
    {
        int id = await _tracker.GetOrCreateCategoryIdAsync("Math");

        AppCategory? saved = _db.Categories.Find(id);
        Assert.NotNull(saved);
        Assert.Equal("Math", saved.CategoryName);
    }

    [Fact]
    public async Task GetOrCreateCategoryId_ExistingCategory_ReturnsSameIdWithoutDuplicate()
    {
        int first = await _tracker.GetOrCreateCategoryIdAsync("Math");
        int second = await _tracker.GetOrCreateCategoryIdAsync("Math");

        Assert.Equal(first, second);
        Assert.Equal(1, _db.Categories.Count());
    }

    [Fact]
    public async Task GetOrCreateCategoryId_DifferentNames_ReturnDifferentIds()
    {
        int math = await _tracker.GetOrCreateCategoryIdAsync("Math");
        int history = await _tracker.GetOrCreateCategoryIdAsync("History");

        Assert.NotEqual(math, history);
        Assert.Equal(2, _db.Categories.Count());
    }

    //RecordGame

    [Fact]
    public async Task RecordGame_FirstGame_SavesResultAndCreatesStats()
    {
        AppUser user = AddUser("User1");
        int categoryId = await _tracker.GetOrCreateCategoryIdAsync("Math");

        await _tracker.RecordGameAsync(MakeResult(user.Id, categoryId, score: 80, answered: 10, correct: 7, seconds: 25.5));

        Assert.Equal(1, _db.GameResults.Count());
        Assert.Equal(1, _db.UserStats.Count());

        AppUserStats stats = GetStats(user.Id, categoryId);
        Assert.Equal(80L, stats.TotalScore);
        Assert.Equal(1, stats.GamesPlayed);
        Assert.Equal(1, stats.GamesWon);
        Assert.Equal(0, stats.GamesLost);
        Assert.Equal(10, stats.TotalQuestions);
        Assert.Equal(7, stats.CorrectAnswers);
        Assert.Equal(25.5, stats.TotalAnswerTimeSeconds);
    }

    [Fact]
    public async Task RecordGame_SecondGameSameCategory_AddsToExistingTotals()
    {
        AppUser user = AddUser("User1");
        int categoryId = await _tracker.GetOrCreateCategoryIdAsync("Math");

        await _tracker.RecordGameAsync(MakeResult(user.Id, categoryId, score: 80, answered: 10, correct: 7, seconds: 25.5));
        await _tracker.RecordGameAsync(MakeResult(user.Id, categoryId, score: 40, answered: 5, correct: 3, seconds: 10.0));

        Assert.Equal(2, _db.GameResults.Count());
        Assert.Equal(1, _db.UserStats.Count());

        AppUserStats stats = GetStats(user.Id, categoryId);
        Assert.Equal(120L, stats.TotalScore);
        Assert.Equal(2, stats.GamesPlayed);
        Assert.Equal(2, stats.GamesWon);
        Assert.Equal(15, stats.TotalQuestions);
        Assert.Equal(10, stats.CorrectAnswers);
        Assert.Equal(35.5, stats.TotalAnswerTimeSeconds);
    }

    [Theory]
    [InlineData(100, 1, 0)]
    [InlineData(1, 1, 0)]
    [InlineData(0, 0, 1)]
    [InlineData(-5, 0, 1)]
    public async Task RecordGame_Score_DecidesWinOrLoss(int score, int expectedWins, int expectedLosses)
    {
        AppUser user = AddUser("User1");
        int categoryId = await _tracker.GetOrCreateCategoryIdAsync("Math");

        await _tracker.RecordGameAsync(MakeResult(user.Id, categoryId, score));

        AppUserStats stats = GetStats(user.Id, categoryId);
        Assert.Equal(expectedWins, stats.GamesWon);
        Assert.Equal(expectedLosses, stats.GamesLost);
    }

    [Fact]
    public async Task RecordGame_DifferentCategories_CreatesSeparateStatsRows()
    {
        AppUser user = AddUser("User1");
        int math = await _tracker.GetOrCreateCategoryIdAsync("Math");
        int history = await _tracker.GetOrCreateCategoryIdAsync("History");

        await _tracker.RecordGameAsync(MakeResult(user.Id, math, score: 50));
        await _tracker.RecordGameAsync(MakeResult(user.Id, history, score: 30));

        Assert.Equal(2, _db.UserStats.Count());
        Assert.Equal(50L, GetStats(user.Id, math).TotalScore);
        Assert.Equal(30L, GetStats(user.Id, history).TotalScore);
    }

    [Fact]
    public async Task RecordGame_DifferentUsers_CreatesSeparateStatsRows()
    {
        AppUser first = AddUser("User1");
        AppUser second = AddUser("User2");
        int categoryId = await _tracker.GetOrCreateCategoryIdAsync("Math");

        await _tracker.RecordGameAsync(MakeResult(first.Id, categoryId, score: 50));
        await _tracker.RecordGameAsync(MakeResult(second.Id, categoryId, score: 70));

        Assert.Equal(2, _db.UserStats.Count());
        Assert.Equal(50L, GetStats(first.Id, categoryId).TotalScore);
        Assert.Equal(70L, GetStats(second.Id, categoryId).TotalScore);
    }
}
