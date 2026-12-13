using System.Net;
using System.Net.Http.Json;
using beveikZinojau.lt.Data;
using beveikZinojau.lt.Services.ServiceHelpers.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace beveikZinojau.Tests.AuthTests;

public class AuthApiIntegrationTests
{
    [Fact]
    public async Task AuthFlow_Register_Login_Me_Logout_WorksEndToEnd()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        using var factory = await CreateFactoryAsync(connection);
        using var client = factory.CreateClient();

        // 1. Unauthenticated /api/me -> 401 Unauthorized
        var unauthMe = await client.GetAsync("/api/me");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthMe.StatusCode);

        // 2. Register new user -> 200 OK
        var registerRes = await client.PostAsJsonAsync(
            "/api/register",
            new RegisterRequest("TestPlayer", "test@example.com", "TestPassword123!"));
        Assert.Equal(HttpStatusCode.OK, registerRes.StatusCode);

        var registerBody = await registerRes.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(registerBody);
        Assert.True(registerBody.Success);
        Assert.Equal("TestPlayer", registerBody.Username);

        // 3. Login with valid credentials -> 200 OK 
        var loginRes = await client.PostAsJsonAsync(
            "/api/login",
            new LoginRequest("TestPlayer", "TestPassword123!"));
        Assert.Equal(HttpStatusCode.OK, loginRes.StatusCode);

        var loginBody = await loginRes.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(loginBody);
        Assert.True(loginBody.Success);
        Assert.Equal("TestPlayer", loginBody.Username);

        // 4. Authenticated /api/me -> 200 OK with logged-in username
        var authMe = await client.GetAsync("/api/me");
        Assert.Equal(HttpStatusCode.OK, authMe.StatusCode);
        string meContent = await authMe.Content.ReadAsStringAsync();
        Assert.Contains("TestPlayer", meContent);

        // 5. Logout -> 200 OK
        var logoutRes = await client.PostAsync("/api/logout", content: null);
        Assert.Equal(HttpStatusCode.OK, logoutRes.StatusCode);

        // 6. /api/me after logout -> 401 Unauthorized again
        var afterLogoutMe = await client.GetAsync("/api/me");
        Assert.Equal(HttpStatusCode.Unauthorized, afterLogoutMe.StatusCode);
    }

    [Fact]
    public async Task Register_InvalidFieldsWeakPasswordAndDuplicates_ReturnBadRequest()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        using var factory = await CreateFactoryAsync(connection);
        using var client = factory.CreateClient();

        // Missing username / email / password -> 400
        var noUser = await client.PostAsJsonAsync("/api/register",
            new RegisterRequest("", "a@example.com", "TestPassword123!"));
        Assert.Equal(HttpStatusCode.BadRequest, noUser.StatusCode);

        var noEmail = await client.PostAsJsonAsync("/api/register",
            new RegisterRequest("User1", "   ", "TestPassword123!"));
        Assert.Equal(HttpStatusCode.BadRequest, noEmail.StatusCode);

        var noPass = await client.PostAsJsonAsync("/api/register",
            new RegisterRequest("User1", "a@example.com", ""));
        Assert.Equal(HttpStatusCode.BadRequest, noPass.StatusCode);

        // Weak password (Identity requires min length 12) -> 400
        var weakPass = await client.PostAsJsonAsync("/api/register",
            new RegisterRequest("User1", "a@example.com", "short"));
        Assert.Equal(HttpStatusCode.BadRequest, weakPass.StatusCode);

        // Valid user -> 200
        var valid = await client.PostAsJsonAsync("/api/register",
            new RegisterRequest("User1", "unique@example.com", "TestPassword123!"));
        Assert.Equal(HttpStatusCode.OK, valid.StatusCode);

        // Duplicate email -> 400
        var dupEmail = await client.PostAsJsonAsync("/api/register",
            new RegisterRequest("User2", "unique@example.com", "TestPassword123!"));
        Assert.Equal(HttpStatusCode.BadRequest, dupEmail.StatusCode);
    }

    [Fact]
    public async Task Login_InvalidCredentialsAndLockout_ReturnUnauthorized()
    {
        await using var connection = new SqliteConnection("DataSource=:memory:");
        await connection.OpenAsync();
        using var factory = await CreateFactoryAsync(connection);
        using var client = factory.CreateClient();

        // Missing fields -> 401
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/login", new LoginRequest("", "pw"))).StatusCode);

        // Unknown user -> 401
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await client.PostAsJsonAsync("/api/login", new LoginRequest("Ghost", "TestPassword123!"))).StatusCode);

        // Register real user
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/register",
            new RegisterRequest("LockUser", "lock@example.com", "TestPassword123!"))).StatusCode);

        // 5 failed attempts trigger real Identity lockout
        AuthResponse? lastBody = null;
        for (int i = 0; i < 5; i++)
        {
            var res = await client.PostAsJsonAsync("/api/login",
                new LoginRequest("LockUser", "WrongPassword123!"));
            Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
            lastBody = await res.Content.ReadFromJsonAsync<AuthResponse>();
        }

        Assert.NotNull(lastBody);
        Assert.False(lastBody.Success);
        Assert.Contains("Too many failed attempts", lastBody.Message);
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

        return factory;
    }
}
