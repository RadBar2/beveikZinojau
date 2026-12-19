using System.Security.Claims;
using beveikZinojau.lt.Exceptions;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameEnum;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameInterfaces;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameRecords;
using beveikZinojau.lt.Services.ServiceHelpers;
using Microsoft.AspNetCore.Mvc;

namespace beveikZinojau.lt.Controllers;

[ApiController, Route("api/accentuation")]
public class AccentuationQuestionsController : ControllerBase
{
    private readonly IAccentuationSessionService _sessionService;
    private readonly IAccentuationQuestionService _questionService;
    private readonly IAccentuationAnswerService _answerService;
    private readonly IAccentuationResultService _resultService;

    public AccentuationQuestionsController(
        IAccentuationSessionService sessionService,
        IAccentuationQuestionService questionService,
        IAccentuationAnswerService answerService,
        IAccentuationResultService resultService)
    {
        _sessionService = sessionService;
        _questionService = questionService;
        _answerService = answerService;
        _resultService = resultService;
    }

    [HttpPost("session")]
    public IActionResult StartSession([FromBody] AccentuationSessionCreateRequest request)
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
            var (question, sessionMissing) = await _questionService.GetQuestionAsync(
                sessionId,
                HttpContext.RequestAborted);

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
    public IActionResult CheckAnswer(Guid sessionId, [FromBody] AccentuationAnswerRequest request)
    {
        var (answer, error) = _answerService.CheckAnswer(sessionId, request);

        IActionResult? mapped = error switch
        {
            AccentuationGameError.MissingAnswer => BadRequest("Select a letter and accent mark."),
            AccentuationGameError.InvalidOption => BadRequest("Invalid letter position or accent type."),
            _ => GameErrorMapper.ToResult(error)
        };

        return mapped ?? Ok(answer);
    }

    [HttpGet("session/{sessionId:guid}/result")]
    public async Task<IActionResult> GetResult(Guid sessionId, [FromQuery] Guid playerId)
    {
        var (result, error) = await _resultService.GetResultAsync(sessionId, playerId);

        return GameErrorMapper.ToResult(error) ?? Ok(result);
    }
}
