using System;
using System.Collections.Generic;
using System.Text;
using beveikZinojau.lt.Data;
using beveikZinojau.lt.Services.ServiceHelpers;
using beveikZinojau.lt.Services.ServiceInterfaces;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace beveikZinojau.lt.Controllers;

[ApiController, Route("api")]
public class GameDataController : ControllerBase
{
    private IGameResultService _gameDataService;
    public GameDataController(IGameResultService service)
    {
        _gameDataService = service;
    }

    [HttpGet("leaderboard")]
    public async Task<IActionResult> GetLeaderboard()
    {
        return Ok(await _gameDataService.GetTopNUsersAsync(10));
    }
    [HttpGet("stats/{username}")]
    public async Task<IActionResult> GetUserStats(string username)
    {
        return Ok(await _gameDataService.GetUserStatsAsync(username));
    }
    [HttpGet("stats/{username}/summary")]
    public async Task<IActionResult> GetUserSummary(string username)
    {

        return Ok(await _gameDataService.GetUserSummaryAsync(username));
    }

    [HttpGet("stats/{username}/by-mode")]
    public async Task<IActionResult> GetUserStatsByMode(string username, [FromQuery] string mode = "all")
    {
        if (mode is not ("all" or "single" or "multi" or "unknown"))
            return BadRequest("Unknown game mode.");

        return Ok(
            await _gameDataService.GetUserStatsByModeAsync(username, mode)
        );
    }

}
