using beveikZinojau.lt.Data;
using beveikZinojau.lt.Data.DBClasses;
using beveikZinojau.lt.Extensions;
using beveikZinojau.lt.GameRoom;
using beveikZinojau.lt.Services;
using beveikZinojau.lt.Services.Accentuation;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameInterfaces;
using beveikZinojau.lt.Services.Geography;
using beveikZinojau.lt.Services.Geography.GeoGameInterfaces;
using beveikZinojau.lt.Services.History;
using beveikZinojau.lt.Monitoring;
using beveikZinojau.lt.Services.History.HistoryGameInterfaces;
using beveikZinojau.lt.Services.Mathematics;
using beveikZinojau.lt.Services.Mathematics.MathGameInterfaces;
using beveikZinojau.lt.Services.ServiceInterfaces;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using Microsoft.AspNetCore.DataProtection;


var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

//Connect to supabase
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");


//Identity services
builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
{
    options.Password.RequiredLength = 12;
    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

//Login session cookie. Api calls get 401/403 instead of redirect to login
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.SlidingExpiration = true;

    options.Events.OnRedirectToLogin = context =>
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    };
});

builder.Services.AddApplicationServices(builder.Configuration);

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(connectionString));
// Container services
builder.Services.AddControllers();
builder.Services.AddScoped<IGameResultService, GameResultService>();
builder.Services.AddScoped<IAuthService, AuthService>();

builder.Services.AddSignalR();
builder.Services.AddSingleton<GameMetrics>();


// Allowing the React dev server
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowReactApp", policy =>
    {
        policy.WithOrigins(
            "http://localhost:5173",
            "http://localhost:5174",
            "https://beveik-zinojau.vercel.app"
        )
        .AllowAnyHeader()
        .AllowAnyMethod()
        .AllowCredentials();
    });
});

builder.Services.AddMemoryCache();

builder.Services.AddScoped<ICountryRepository, DbCountryRepository>();
builder.Services.AddSingleton<IGeoQuestionGenerator, GeoQuestionGenerator>();
builder.Services.AddScoped<IGeoSessionService, GeoSessionService>();
builder.Services.AddScoped<IGeoQuestionService, GeoQuestionService>();
builder.Services.AddScoped<IGeoAnswerService, GeoAnswerService>();
builder.Services.AddScoped<IGeoResultService, GeoResultService>();

builder.Services.AddSingleton<IMathQuestionGenerator, MathQuestionGenerator>();
builder.Services.AddScoped<IMathGameService, MathGameService>();

builder.Services.AddScoped<IHistoryRepository, DbHistoryRepository>();
builder.Services.AddSingleton<IHistoryQuestionGenerator, HistoryQuestionGenerator>();
builder.Services.AddScoped<IHistoryGameService, HistoryGameService>();

// Accentuation services
builder.Services.AddScoped<IAccentuationRepository, DbAccentuationRepository>();
builder.Services.AddScoped<IAccentuationSessionService, AccentuationSessionService>();
builder.Services.AddScoped<IAccentuationQuestionService, AccentuationQuestionService>();
builder.Services.AddScoped<IAccentuationAnswerService, AccentuationAnswerService>();
builder.Services.AddScoped<IAccentuationResultService, AccentuationResultService>();

var app = builder.Build();

app.MapDefaultEndpoints();

app.Services.GetRequiredService<GameMetrics>();
bool autoMigrate = app.Configuration.GetValue("Database:AutoMigrate", true);
if (autoMigrate)
{
    using IServiceScope scope = app.Services.CreateScope();
    AppDbContext db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    if (db.Database.IsNpgsql())
    {
        await db.Database.MigrateAsync();
    }
}

// HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts(); // Histories (default: 30 days)
}

// app.UseHttpsRedirection();

app.UseRouting();

// Enable the CORS policy to allow React
app.UseCors("AllowReactApp");

app.UseAuthentication();

// Authenticate cross-origin SignalR connections (e.g. Vercel -> Render) using a short-lived signed token
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/gamehub") &&
        context.User.Identity?.IsAuthenticated != true)
    {
        string? token = context.Request.Query["access_token"].FirstOrDefault();
        if (string.IsNullOrEmpty(token))
        {
            string? auth = context.Request.Headers.Authorization.FirstOrDefault();
            if (auth is not null && auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
                token = auth["Bearer ".Length..].Trim();
        }

        if (!string.IsNullOrEmpty(token))
        {
            try
            {
                var protector = context.RequestServices
                    .GetRequiredService<IDataProtectionProvider>()
                    .CreateProtector("GameHub.Token")
                    .ToTimeLimitedDataProtector();

                string[] parts = protector.Unprotect(token).Split('\n', 2);
                if (parts.Length == 2)
                {
                    var identity = new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, parts[0]),
                        new Claim(ClaimTypes.Name, parts[1])
                    ], "HubToken");
                    context.User = new ClaimsPrincipal(identity);
                }
            }
            catch
            {
                // Expired or invalid token -> stay unauthenticated
            }
        }
    }

    await next();
});

app.UseAuthorization();

app.MapControllers();

app.MapGet("/api/hub-token", (HttpContext ctx, IDataProtectionProvider dp) =>
{
    string? userId = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier);
    string? username = ctx.User.Identity?.Name;
    if (ctx.User.Identity?.IsAuthenticated != true || string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(username))
        return Results.Ok(new { token = "" });

    var protector = dp.CreateProtector("GameHub.Token").ToTimeLimitedDataProtector();
    string token = protector.Protect($"{userId}\n{username}", TimeSpan.FromMinutes(10));
    return Results.Ok(new { token });
});

app.MapHub<GameHub>("/gamehub");

app.MapHub<GameHub>("/gamehub").RequireCors("AllowReactApp");

app.Run();

public partial class Program { }
