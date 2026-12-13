using System.Net;
using System.Net.Http.Json;
using beveikZinojau.lt.Data;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameModels;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameRecords;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace beveikZinojau.Tests.AccentuationTests;

public class AccentuationApiIntegrationTests
{
    [Fact]
    public async Task FullGame_TwoQuestions_CorrectAndIncorrect_ReturnsExpectedResult()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        using var factory = await CreateFactoryAsync(connection, seedEntries: true);
        using var client = factory.CreateClient();

        // Create session via real HTTP API
        var sessionResponse = await client.PostAsJsonAsync(
            "/api/accentuation/session",
            new { questionCount = 2, levels = new[] { 1 }, seed = 1 });

        Assert.Equal(HttpStatusCode.OK, sessionResponse.StatusCode);
        var session = await sessionResponse.Content.ReadFromJsonAsync<AccentuationSessionCreated>();
        Assert.NotNull(session);

        string baseUrl = $"/api/accentuation/session/{session.SessionId}";

        // Question 1 -> answer correctly (position 1, RIGHT)
        var q1Response = await client.PostAsync($"{baseUrl}/questions", content: null);
        Assert.Equal(HttpStatusCode.OK, q1Response.StatusCode);
        var q1 = await q1Response.Content.ReadFromJsonAsync<AccentuationQuestionIssued>();
        Assert.NotNull(q1);
        Assert.Equal(1, q1.QuestionNumber);

        var a1Response = await client.PostAsJsonAsync(
            $"{baseUrl}/answer",
            new
            {
                playerId = session.PlayerId,
                questionId = q1.QuestionId,
                selectedPosition = 1,
                selectedAccentType = "RIGHT"
            });
        Assert.Equal(HttpStatusCode.OK, a1Response.StatusCode);
        var a1 = await a1Response.Content.ReadFromJsonAsync<AccentuationAnswerChecked>();
        Assert.NotNull(a1);
        Assert.True(a1.IsCorrect);
        Assert.Equal("correct", a1.Status);
        Assert.True(a1.PointsEarned > 0);

        // Question 2 -> answer incorrectly (position 0, LEFT)
        var q2Response = await client.PostAsync($"{baseUrl}/questions", content: null);
        Assert.Equal(HttpStatusCode.OK, q2Response.StatusCode);
        var q2 = await q2Response.Content.ReadFromJsonAsync<AccentuationQuestionIssued>();
        Assert.NotNull(q2);
        Assert.Equal(2, q2.QuestionNumber);
        Assert.NotEqual(q1.Word, q2.Word);

        var a2Response = await client.PostAsJsonAsync(
            $"{baseUrl}/answer",
            new
            {
                playerId = session.PlayerId,
                questionId = q2.QuestionId,
                selectedPosition = 0,
                selectedAccentType = "LEFT"
            });
        Assert.Equal(HttpStatusCode.OK, a2Response.StatusCode);
        var a2 = await a2Response.Content.ReadFromJsonAsync<AccentuationAnswerChecked>();
        Assert.NotNull(a2);
        Assert.False(a2.IsCorrect);
        Assert.Equal("incorrect", a2.Status);
        Assert.Equal(0, a2.PointsEarned);

        // Get final result
        var resultResponse = await client.GetAsync($"{baseUrl}/result?playerId={session.PlayerId}");
        Assert.Equal(HttpStatusCode.OK, resultResponse.StatusCode);
        var result = await resultResponse.Content.ReadFromJsonAsync<AccentuationGameResult>();
        Assert.NotNull(result);
        Assert.Equal(2, result.TotalQuestions);
        Assert.Equal(1, result.CorrectAnswers);
        Assert.Equal(1, result.WrongAnswers);
        Assert.Equal(50.0, result.AccuracyPercent);
        Assert.Equal(a1.PointsEarned, result.TotalPoints);
        Assert.Equal(1, result.BestStreak);
        Assert.False(result.Saved);
    }

    [Fact]
    public async Task ErrorFlows_InvalidSession_MissingSession_EmptyDatabase_ReturnExpectedStatuses()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        using var factory = await CreateFactoryAsync(connection, seedEntries: false);
        using var client = factory.CreateClient();

        // Invalid session count -> 400
        var badSession = await client.PostAsJsonAsync(
            "/api/accentuation/session",
            new { questionCount = 0, levels = new[] { 1 } });
        Assert.Equal(HttpStatusCode.BadRequest, badSession.StatusCode);

        // Missing session -> 404
        var missingSession = await client.PostAsync(
            $"/api/accentuation/session/{Guid.NewGuid()}/questions",
            content: null);
        Assert.Equal(HttpStatusCode.NotFound, missingSession.StatusCode);

        // Valid session, but DB has 0 accentuation entries -> InvalidGameDataException -> 404
        var validSessionRes = await client.PostAsJsonAsync(
            "/api/accentuation/session",
            new { questionCount = 1, levels = new[] { 1 } });
        Assert.Equal(HttpStatusCode.OK, validSessionRes.StatusCode);
        var session = await validSessionRes.Content.ReadFromJsonAsync<AccentuationSessionCreated>();
        Assert.NotNull(session);

        var emptyDbQuestion = await client.PostAsync(
            $"/api/accentuation/session/{session.SessionId}/questions",
            content: null);
        Assert.Equal(HttpStatusCode.NotFound, emptyDbQuestion.StatusCode);
    }

    private static async Task<WebApplicationFactory<Program>> CreateFactoryAsync(
        SqliteConnection connection,
        bool seedEntries)
    {
        var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureTestServices(services =>
                {
                    services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();
                    services.RemoveAll<DbContextOptions<AppDbContext>>();
                    services.AddDbContext<AppDbContext>(options =>
                        options.UseSqlite(connection));
                });
            });

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();

        if (seedEntries)
        {
            db.AccentuationEntries.AddRange(
                new AccentuationEntry
                {
                    Level = 1,
                    Word = "namas",
                    AccentedWord = "na\u0301mas",
                    Position = 1,
                    AccentType = "RIGHT",
                    Explanations = ["4 kirčiuotė"],
                    Rule = "Test rule 1"
                },
                new AccentuationEntry
                {
                    Level = 1,
                    Word = "langas",
                    AccentedWord = "la\u0301ngas",
                    Position = 1,
                    AccentType = "RIGHT",
                    Explanations = ["3 kirčiuotė"],
                    Rule = "Test rule 2"
                });
            await db.SaveChangesAsync();
        }

        return factory;
    }
}
