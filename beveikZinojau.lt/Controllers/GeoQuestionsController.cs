using System.Security.Claims;
using beveikZinojau.lt.Exceptions;
using beveikZinojau.lt.Services.Geography.GeoGameEnum;
using beveikZinojau.lt.Services.Geography.GeoGameInterfaces;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using beveikZinojau.lt.Services.Geography.GeoGameRecords;
using beveikZinojau.lt.Services.ServiceHelpers;
using Microsoft.AspNetCore.Mvc;

namespace beveikZinojau.lt.Controllers;

[ApiController, Route("api/geoquestions")]
public class GeoQuestionsController : ControllerBase
{
    private readonly IGeoSessionService _sessionService;
    private readonly IGeoQuestionService _questionService;
    private readonly IGeoAnswerService _answerService;
    private readonly IGeoResultService _resultService;

    public GeoQuestionsController(
        IGeoSessionService sessionService,
        IGeoQuestionService questionService,
        IGeoAnswerService answerService,
        IGeoResultService resultService)
    {
        _sessionService = sessionService;
        _questionService = questionService;
        _answerService = answerService;
        _resultService = resultService;
    }

    [HttpPost("session")]
    public IActionResult StartSession(
[FromBody] GeoSessionCreateRequest request)
    {

        string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var (session, error) = _sessionService.CreateSession(request, userId);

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
                await _questionService.GetQuestionAsync(sessionId);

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
[FromBody] GeoAnswerRequest request)
    {
        var (answer, error) = _answerService.CheckAnswer(sessionId, request);

        IActionResult? mapped = error switch
        {
            GeoGameError.MissingAnswer => BadRequest("Select an answer."),
            GeoGameError.InvalidOption => BadRequest("Invalid option."),
            _ => GameErrorMapper.ToResult(error)
        };

        return mapped ?? Ok(answer);
    }


    [HttpGet("session/{sessionId:guid}/result")]
    public async Task<IActionResult> GetResult(
Guid sessionId,
[FromQuery] Guid playerId)
    {
        var (result, error) = await _resultService.GetResultAsync(sessionId, playerId);

        return GameErrorMapper.ToResult(error) ?? Ok(result);
    }
}
