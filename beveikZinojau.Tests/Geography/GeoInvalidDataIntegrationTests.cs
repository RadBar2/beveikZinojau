using System.Net;
using System.Net.Http.Json;
using beveikZinojau.lt.Data;
using beveikZinojau.lt.Services.Geography.GeoGameRecords;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace beveikZinojau.Tests.Geography;

[Trait("Category", "Integration")]
public class GeoInvalidDataIntegrationTests
{
    [Fact]
    public async Task GetQuestion_NoCountriesInRealStore_ReturnsNotFound()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        using var factory = GeoIntegrationTestFactory.Create(connection);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.True(db.Database.IsSqlite());
            await db.Database.EnsureCreatedAsync();
            Assert.Empty(await db.Countries.ToListAsync());
        }
        using var client = factory.CreateClient();
        using var sessionResponse = await client.PostAsJsonAsync(
            "/api/geoquestions/session", new
            {
                questionCount = 2,
                questionTypes = new[] { "capital" },
                isMultiplayer = false
            });
        Assert.Equal(HttpStatusCode.OK, sessionResponse.StatusCode);
        var session = await sessionResponse.Content.ReadFromJsonAsync<GeoSessionCreated>();
        Assert.NotNull(session);

        using var response = await client.PostAsync(
            $"/api/geoquestions/session/{session.SessionId}/questions", null);
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Game data is not found.", await response.Content.ReadAsStringAsync());
    }
}
