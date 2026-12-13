using System.Net;
using System.Net.Http.Json;
using beveikZinojau.lt.Data;
using beveikZinojau.lt.Services.Geography.GeoGameRecords;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace beveikZinojau.Tests.Geography;

[Trait("Category", "Integration")]
public class GeoQuestionsIntegrationTests
{
    [Fact]
    public async Task StartSession_ValidRequest_ReturnsSession()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        using var factory = GeoIntegrationTestFactory.Create(connection);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.True(db.Database.IsSqlite());
            await db.Database.EnsureCreatedAsync();
        }
        using var client = factory.CreateClient();
        using var response = await client.PostAsJsonAsync(
            "/api/geoquestions/session", new
            {
                questionCount = 3,
                questionTypes = new[] { "capital" }
            });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var session = await response.Content.ReadFromJsonAsync<GeoSessionCreated>();
        Assert.NotNull(session);
        Assert.Equal(3, session.QuestionCount);
        Assert.Contains("capital", session.QuestionTypes);
        Assert.NotEqual(Guid.Empty, session.SessionId);
        Assert.NotEqual(Guid.Empty, session.PlayerId);
    }
}

