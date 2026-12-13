using System.Security.Claims;
using beveikZinojau.lt.Exceptions;
using beveikZinojau.lt.Models;
using beveikZinojau.lt.Services.History.HistoryGameEnum;
using beveikZinojau.lt.Services.History.HistoryGameInterfaces;
using beveikZinojau.lt.Services.History.HistoryGameRecords;
using beveikZinojau.lt.Services.ServiceHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace beveikZinojau.lt.Controllers;

[ApiController, Route("api/historyquestions")]
public class HistoryQuestionsController : ControllerBase
{
    private readonly IMemoryCache _cache;
    private readonly IHistoryGameService _gameService;

    public HistoryQuestionsController(IMemoryCache cache, IHistoryGameService gameService)
    {
        _cache = cache;
        _gameService = gameService;
    }

    [HttpPost("session")]
    public IActionResult StartSession([FromBody] HistorySessionCreateRequest request)
    {
        string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var (session, error) = _gameService.CreateSession(request, userId);

        if (session is null)
            return BadRequest(error);

        return Ok(session);
    }

    [HttpPost("session/{sessionId:guid}/questions")]
    public async Task<IActionResult> GetQuestion(Guid sessionId)
    {
        try
        {
            var (question, sessionMissing) =
                await _gameService.GetQuestionAsync(sessionId);

            if (sessionMissing)
                return NotFound("Session not found or expired.");

            if (question is null)
                return Conflict("Round finished or no unused questions remain.");

            return Ok(question);
        }
        catch (InvalidGameDataException ex)
        {
            Console.WriteLine($"Error occurred while fetching question: {ex.Message}");
            return StatusCode(
                StatusCodes.Status404NotFound,
                "Game data is not found."
            );
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Unexpected error occurred while fetching question: {ex.Message}");
            return StatusCode(
                StatusCodes.Status500InternalServerError,
                "An unexpected error occurred."
            );
        }
    }

    [HttpPost("session/{sessionId:guid}/answer")]
    public IActionResult CheckAnswer(
        Guid sessionId,
        [FromBody] HistoryAnswerRequest request)
    {
        var (answer, error) = _gameService.CheckAnswer(sessionId, request);

        IActionResult? mapped = error switch
        {
            HistoryGameError.InvalidSubmission =>
                BadRequest("Invalid submission or incorrect number of event cards provided."),
            _ => GameErrorMapper.ToResult(error)
        };

        return mapped ?? Ok(answer);
    }

    [HttpGet("session/{sessionId:guid}/result")]
    public async Task<IActionResult> GetResult(
        Guid sessionId,
        [FromQuery] Guid playerId)
    {
        var (result, error) = await _gameService.GetResultAsync(sessionId, playerId);

        return GameErrorMapper.ToResult(error) ?? Ok(result);
    }
}
