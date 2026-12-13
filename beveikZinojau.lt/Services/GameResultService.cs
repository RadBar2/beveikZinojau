using System;
using System.Collections.Generic;
using System.Text;
using beveikZinojau.lt.Data;
using beveikZinojau.lt.Data.DBClasses;
using beveikZinojau.lt.Services.ServiceHelpers.Statistics;
using beveikZinojau.lt.Services.ServiceInterfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace beveikZinojau.lt.Services;

public class GameResultService : IGameResultService
{
    private readonly AppDbContext _db;
    public GameResultService(AppDbContext db)
    {
        _db = db;
    }


    public async Task<List<LeaderBoardEntry>> GetTopNUsersAsync(int NumberOfUsers)
    {
        return await _db.GameResults
            .GroupBy(r => r.User.UserName)
            .OrderByDescending(g => g.Sum(r => r.Score))
            .Take(NumberOfUsers)
            .Select(g => new LeaderBoardEntry(g.Key, g.Sum(r => r.Score)))
            .ToListAsync();
    }

    public async Task<List<StatisticsEntry>> GetUserStatsAsync(string username)
    {
        return await _db.UserStats
            .Where(s => s.User.UserName == username)
            .Select(s => new StatisticsEntry(
                Category: s.Category.CategoryName,
                TotalScore: s.TotalScore,
                GamesPlayed: s.GamesPlayed,
                GamesWon: s.GamesWon,
                GamesLost: s.GamesLost,
                TotalQuestions: s.TotalQuestions,
                CorrectAnswers: s.CorrectAnswers,
                TotalAnswerTimeSeconds: s.TotalAnswerTimeSeconds)
            {
                BestStreak = s.BestStreak
            })
            .ToListAsync();
    }

    public async Task<PlayerSummary> GetUserSummaryAsync(string username)
    {
        List<AppUserStats> stats = await _db.UserStats
            .Where(s => s.User.UserName == username)
            .ToListAsync();

        return PlayerSummary.FromStats(stats);
    }

    public async Task<List<ModeStatisticsEntry>> GetUserStatsByModeAsync(string username, string mode)
    {
        var results = _db.GameResults
            .AsNoTracking()
            .Where(r => r.User.UserName == username);

        results = mode switch
        {
            "single" => results.Where(r => r.IsMultiplayer == false),
            "multi" => results.Where(r => r.IsMultiplayer == true),
            "unknown" => results.Where(r => r.IsMultiplayer == null),
            "all" => results,
            _ => throw new ArgumentException("Unknown game mode.", nameof(mode))
        };

        return await results
            .GroupBy(r => r.Category.CategoryName)
            .Select(g => new ModeStatisticsEntry(
                g.Key,
                g.Sum(r => (long)r.Score),
                g.Count(),
                g.Sum(r => r.QuestionsAnswered),
                g.Sum(r => r.CorrectAnswers),
                g.Sum(r => r.TotalAnswerTimeSeconds),
                g.Max(r => r.BestStreak)
            ))
            .ToListAsync();
    }
}
