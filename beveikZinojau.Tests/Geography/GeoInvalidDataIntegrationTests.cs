using System.Net;
using System.Net.Http.Json;
using beveikZinojau.lt.Data;
using beveikZinojau.lt.Models; // Adjust namespace if Country lives elsewhere
using beveikZinojau.lt.Services.Geography.GeoGameRecords;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace beveikZinojau.Tests.Geography;

public class GeoInvalidDataIntegrationTests : IAsyncLifetime
{
    private readonly string? _testConnectionString =
        Environment.GetEnvironmentVariable("TEST_DB_CONNECTION");

    private WebApplicationFactory<Program>? _factory;
    private HttpClient? _client;
    private List<Country>? _snapshotCountries;

    public async Task InitializeAsync()
    {
        if (string.IsNullOrWhiteSpace(_testConnectionString))
        {
            throw new InvalidOperationException(
                "TEST_DB_CONNECTION must be set to a dedicated test database before running this integration test.");
        }

        _factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((_, config) =>
                {
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["ConnectionStrings:DefaultConnection"] = _testConnectionString
                    });
                });
            });

        _client = _factory.CreateClient();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();

        // Snapshot existing rows so they can be restored after the test
        _snapshotCountries = await db.Countries
            .AsNoTracking()
            .ToListAsync();

        await db.Database.ExecuteSqlRawAsync("DELETE FROM \"Countries\";");
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null && _snapshotCountries is not null)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            // Clear any rows created during the test and restore the snapshot
            await db.Database.ExecuteSqlRawAsync("DELETE FROM \"Countries\";");

            if (_snapshotCountries.Count > 0)
            {
                // Detach/reset tracked keys if needed depending on your Country entity configuration
                await db.Countries.AddRangeAsync(_snapshotCountries);
                await db.SaveChangesAsync();
            }
        }

        _client?.Dispose();
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }
    }

    [Fact]
    public async Task GetQuestion_NoCountriesInRealStore_ReturnsNotFound()
    {
        Assert.NotNull(_client);

        var sessionResponse = await _client.PostAsJsonAsync(
            "/api/geoquestions/session",
            new
            {
                questionCount = 2,
                questionTypes = new[] { "capital" }
            });

        sessionResponse.EnsureSuccessStatusCode();

        var session = await sessionResponse.Content
            .ReadFromJsonAsync<GeoSessionCreated>();

        Assert.NotNull(session);

        var response = await _client.PostAsJsonAsync(
            $"/api/geoquestions/session/{session.SessionId}/questions",
            new { });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
