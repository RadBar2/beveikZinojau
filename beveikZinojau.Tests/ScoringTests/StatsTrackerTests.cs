using beveikZinojau.lt.Data;
using beveikZinojau.lt.Data.DBClasses;
using beveikZinojau.lt.Models.Enums;
using beveikZinojau.lt.Scoring;

using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace beveikZinojau.Tests.ScoringTests
{
    public class StatsTrackerTests : IAsyncLifetime
    {
        private NpgsqlConnection connection = null!;
        private NpgsqlTransaction transaction = null!;

        private AppDbContext db = null!;
        private StatsTracker tracker = null!;

        public async Task InitializeAsync()
        {
            connection = new NpgsqlConnection(
            Environment.GetEnvironmentVariable("MY_DB_CONNECTION"));
            await connection.OpenAsync();
            transaction = await connection.BeginTransactionAsync();

            DbContextOptions<AppDbContext> options = new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(connection)
                .Options;

            db = new AppDbContext(options);
            await db.Database.UseTransactionAsync(transaction);


            tracker = new StatsTracker(db);
        }

        public async Task DisposeAsync()
        {
            await transaction.RollbackAsync();
            await db.DisposeAsync();
            await connection.DisposeAsync();
        }

        //helpers



        private AppUser AddUser(string name)
        {
            AppUser user = new AppUser { UserName = name + "-" + Guid.NewGuid() };
            db.Users.Add(user);
            db.SaveChanges();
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
            return db.UserStats.Single(s => s.UserId == userId && s.CategoryId == categoryId);
        }

        //GetOrCreateCategoryId

        [Fact]
        public async Task GetOrCreateCategoryId_NewCategory_CreatesCategory()
        {
            string name = "Math" + "-" + Guid.NewGuid();
            int id = await tracker.GetOrCreateCategoryIdAsync(name);

            AppCategory? saved = db.Categories.Find(id);
            Assert.NotNull(saved);
            Assert.Equal(name, saved.CategoryName);
        }

        [Fact]
        public async Task GetOrCreateCategoryId_ExistingCategory_ReturnsSameIdWithoutDuplicate()
        {
            string name = "Math" + "-" + Guid.NewGuid();

            int first = await tracker.GetOrCreateCategoryIdAsync(name);
            int second = await tracker.GetOrCreateCategoryIdAsync(name);

            Assert.Equal(first, second);
            Assert.Equal(1, db.Categories.Count(c => c.CategoryName == name));
        }

        [Fact]
        public async Task GetOrCreateCategoryId_DifferentNames_ReturnDifferentIds()
        {
            string mathName = "Math" + "-" + Guid.NewGuid();
            string historyName = "History" + "-" + Guid.NewGuid();


            int math = await tracker.GetOrCreateCategoryIdAsync(mathName );
            int history = await tracker.GetOrCreateCategoryIdAsync(historyName);

            Assert.NotEqual(math, history);
            Assert.Equal(2, db.Categories.Count(c => c.CategoryName == mathName || c.CategoryName == historyName));
        }

        //RecordGame

        [Fact]
        public async Task RecordGame_FirstGame_SavesResultAndCreatesStats()
        {
            AppUser user = AddUser("User1");
            int categoryId = await tracker.GetOrCreateCategoryIdAsync("Math");

            await tracker.RecordGameAsync(MakeResult(user.Id, categoryId, score: 80, answered: 10, correct: 7, seconds: 25.5));

            Assert.Equal(1, db.GameResults.Count(r => r.UserId == user.Id));
            Assert.Equal(1, db.UserStats.Count(s => s.UserId == user.Id));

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
            int categoryId = await tracker.GetOrCreateCategoryIdAsync("Math");

            await tracker.RecordGameAsync(MakeResult(user.Id, categoryId, score: 80, answered: 10, correct: 7, seconds: 25.5));
            await tracker.RecordGameAsync(MakeResult(user.Id, categoryId, score: 40, answered: 5, correct: 3, seconds: 10.0));

            Assert.Equal(2, db.GameResults.Count(r => r.UserId == user.Id));
            Assert.Equal(1, db.UserStats.Count(s => s.UserId == user.Id));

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
            int categoryId = await tracker.GetOrCreateCategoryIdAsync("Math");

            await tracker.RecordGameAsync(MakeResult(user.Id, categoryId, score));

            AppUserStats stats = GetStats(user.Id, categoryId);
            Assert.Equal(expectedWins, stats.GamesWon);
            Assert.Equal(expectedLosses, stats.GamesLost);
        }

        [Fact]
        public async Task RecordGame_DifferentCategories_CreatesSeparateStatsRows()
        {
            AppUser user = AddUser("User1");
            int math = await tracker.GetOrCreateCategoryIdAsync("Math");
            int history = await tracker.GetOrCreateCategoryIdAsync("History");

            await tracker.RecordGameAsync(MakeResult(user.Id, math, score: 50));
            await tracker.RecordGameAsync(MakeResult(user.Id, history, score: 30));

            Assert.Equal(2, db.UserStats.Count(s => s.UserId == user.Id));
            Assert.Equal(50L, GetStats(user.Id, math).TotalScore);
            Assert.Equal(30L, GetStats(user.Id, history).TotalScore);
        }

        [Fact]
        public async Task RecordGame_DifferentUsers_CreatesSeparateStatsRows()
        {
            AppUser first = AddUser("User1");
            AppUser second = AddUser("User2");
            int categoryId = await tracker.GetOrCreateCategoryIdAsync("Math");

            await tracker.RecordGameAsync(MakeResult(first.Id, categoryId, score: 50));
            await tracker.RecordGameAsync(MakeResult(second.Id, categoryId, score: 70));

            Assert.Equal(2, db.UserStats.Count(s => s.UserId == first.Id || s.UserId == second.Id));
            Assert.Equal(50L, GetStats(first.Id, categoryId).TotalScore);
            Assert.Equal(70L, GetStats(second.Id, categoryId).TotalScore);
        }
    }
}
