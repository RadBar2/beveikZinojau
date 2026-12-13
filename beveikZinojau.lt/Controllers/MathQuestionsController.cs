using System.Data;
using System.Security.Claims;
using System.Text.Json;
using beveikZinojau.lt.Data;
using beveikZinojau.lt.Scoring;
using beveikZinojau.lt.Services.Geography;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using beveikZinojau.lt.Services.Mathematics.MathGameEnum;
using beveikZinojau.lt.Services.Mathematics.MathGameInterfaces;
using beveikZinojau.lt.Services.Mathematics.MathGameModels;
using beveikZinojau.lt.Services.Mathematics.MathGameRecords;
using beveikZinojau.lt.Services.ServiceHelpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace beveikZinojau.lt.Controllers;

[ApiController, Route("api/mathquestions")]
public class MathQuestionsController : ControllerBase
{
    private readonly IMathGameService _gameService;


    public MathQuestionsController(IMathGameService gameService)
    {
        _gameService = gameService;
    }


    [HttpPost("session")]

    public IActionResult StartSession(
[FromBody] GeoSessionCreateRequest request)
    {

        string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var (session, error) = _gameService.CreateSession(request, userId);

        if (session is null)
            return BadRequest(error);

        return Ok(session);
    }


    [HttpPost("session/{sessionId:guid}/questions")]
    public IActionResult GetQuestion(Guid sessionId)
    {
        var (question, sessionMissing) = _gameService.GetQuestion(sessionId);

        if (sessionMissing)
            return NotFound("Session not found or expired.");

        if (question is null)
            return Conflict("Round finished or no unused questions remain.");

        return Ok(question);
    }


    [HttpPost("session/{sessionId:guid}/answer")]

    public IActionResult CheckAnswer(
Guid sessionId,
[FromBody] MathAnswerRequest request)
    {
        var (answer, error) = _gameService.CheckAnswer(sessionId, request);

        IActionResult? mapped = error switch
        {
            MathGameError.MissingAnswer => BadRequest("Select an answer."),
            MathGameError.InvalidAnswer => BadRequest("Invalid Answer."),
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
