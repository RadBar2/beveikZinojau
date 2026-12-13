using System.Security.Claims;
using beveikZinojau.lt.Controllers;
using beveikZinojau.lt.Exceptions;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameEnum;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameInterfaces;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameRecords;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace beveikZinojau.Tests.AccentuationTests;

public class AccentuationControllerUnitTests
{
    private readonly Mock<IAccentuationSessionService> _sessionMock = new();
    private readonly Mock<IAccentuationQuestionService> _questionMock = new();
    private readonly Mock<IAccentuationAnswerService> _answerMock = new();
    private readonly Mock<IAccentuationResultService> _resultMock = new();

    private AccentuationQuestionsController CreateController(string? userId = null)
    {
        var controller = new AccentuationQuestionsController(
            _sessionMock.Object,
            _questionMock.Object,
            _answerMock.Object,
            _resultMock.Object);

        var identity = userId is null
            ? new ClaimsIdentity()
            : new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)], "Test");

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };

        return controller;
    }

    [Fact]
    public void StartSession_ValidRequest_ReturnsOkAndPassesUserId()
    {
        var request = new AccentuationSessionCreateRequest(3, [1, 2]);
        var created = new AccentuationSessionCreated(Guid.NewGuid(), 3, [1, 2], Guid.NewGuid());
        _sessionMock.Setup(s => s.CreateSession(request, "user-42")).Returns((created, null));

        var controller = CreateController("user-42");

        var result = controller.StartSession(request);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(created, ok.Value);
    }

    [Fact]
    public void StartSession_InvalidRequest_ReturnsBadRequest()
    {
        var request = new AccentuationSessionCreateRequest(0, [1]);
        _sessionMock.Setup(s => s.CreateSession(request, null))
            .Returns((null, "Question count must be positive."));

        var controller = CreateController();

        var result = controller.StartSession(request);

        var bad = Assert.IsType<BadRequestObjectResult>(result);
        Assert.Equal("Question count must be positive.", bad.Value);
    }

    [Fact]
    public async Task GetQuestion_ValidSession_ReturnsOk()
    {
        Guid sessionId = Guid.NewGuid();
        var issued = new AccentuationQuestionIssued(Guid.NewGuid(), 1, 3, 1, 30.0, "namas", "exp");
        _questionMock.Setup(q => q.GetQuestionAsync(sessionId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((issued, false));

        var controller = CreateController();

        var result = await controller.GetQuestion(sessionId);

        var ok = Assert.IsType<OkObjectResult>(result);
        Assert.Equal(issued, ok.Value);
    }

    [Fact]
    public async Task GetQuestion_SessionMissing_ReturnsNotFound()
    {
        Guid sessionId = Guid.NewGuid();
        _questionMock.Setup(q => q.GetQuestionAsync(sessionId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((null, true));

        var controller = CreateController();

        var result = await controller.GetQuestion(sessionId);

        Assert.IsType<NotFoundObjectResult>(result);
    }

    [Fact]
    public async Task GetQuestion_RoundFinished_ReturnsConflict()
    {
        Guid sessionId = Guid.NewGuid();
        _questionMock.Setup(q => q.GetQuestionAsync(sessionId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((null, false));

        var controller = CreateController();

        var result = await controller.GetQuestion(sessionId);

        Assert.IsType<ConflictObjectResult>(result);
    }

    [Fact]
    public async Task GetQuestion_InvalidGameDataException_Returns404()
    {
        Guid sessionId = Guid.NewGuid();
        _questionMock.Setup(q => q.GetQuestionAsync(sessionId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidGameDataException("src", "rec", "empty"));

        var controller = CreateController();

        var result = await controller.GetQuestion(sessionId);

        var status = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status404NotFound, status.StatusCode);
    }

    [Fact]
    public async Task GetQuestion_UnexpectedException_Returns500()
    {
        Guid sessionId = Guid.NewGuid();
        _questionMock.Setup(q => q.GetQuestionAsync(sessionId, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("boom"));

        var controller = CreateController();

        var result = await controller.GetQuestion(sessionId);

        var status = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status500InternalServerError, status.StatusCode);
    }

    [Fact]
    public void CheckAnswer_ValidAndErrorMappings_ReturnExpectedResults()
    {
        Guid sessionId = Guid.NewGuid();
        var req = new AccentuationAnswerRequest(Guid.NewGuid(), Guid.NewGuid(), 1, "RIGHT");
        var checkedAns = new AccentuationAnswerChecked("correct", true, 1, "RIGHT", "na\u0301mas", "rule", 100, 100);

        var controller = CreateController();

        _answerMock.Setup(a => a.CheckAnswer(sessionId, req)).Returns((checkedAns, AccentuationGameError.None));
        Assert.IsType<OkObjectResult>(controller.CheckAnswer(sessionId, req));

        _answerMock.Setup(a => a.CheckAnswer(sessionId, req)).Returns((null, AccentuationGameError.MissingAnswer));
        Assert.IsType<BadRequestObjectResult>(controller.CheckAnswer(sessionId, req));

        _answerMock.Setup(a => a.CheckAnswer(sessionId, req)).Returns((null, AccentuationGameError.InvalidOption));
        Assert.IsType<BadRequestObjectResult>(controller.CheckAnswer(sessionId, req));

        _answerMock.Setup(a => a.CheckAnswer(sessionId, req)).Returns((null, AccentuationGameError.SessionNotFound));
        Assert.IsType<NotFoundObjectResult>(controller.CheckAnswer(sessionId, req));

        _answerMock.Setup(a => a.CheckAnswer(sessionId, req)).Returns((null, AccentuationGameError.AlreadyAnswered));
        Assert.IsType<ConflictObjectResult>(controller.CheckAnswer(sessionId, req));
    }

    [Fact]
    public async Task GetResult_ValidAndErrorMappings_ReturnExpectedResults()
    {
        Guid sessionId = Guid.NewGuid();
        Guid playerId = Guid.NewGuid();
        var gameResult = new AccentuationGameResult(2, 2, 0, 100.0, 200, false);

        var controller = CreateController();

        _resultMock.Setup(r => r.GetResultAsync(sessionId, playerId))
            .ReturnsAsync((gameResult, AccentuationGameError.None));
        var ok = Assert.IsType<OkObjectResult>(await controller.GetResult(sessionId, playerId));
        Assert.Equal(gameResult, ok.Value);

        _resultMock.Setup(r => r.GetResultAsync(sessionId, playerId))
            .ReturnsAsync((null, AccentuationGameError.RoundNotFinished));
        Assert.IsType<ConflictObjectResult>(await controller.GetResult(sessionId, playerId));
    }
}
