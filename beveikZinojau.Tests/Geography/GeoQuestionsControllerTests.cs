using System.Security.Claims;
using beveikZinojau.lt.Controllers;
using beveikZinojau.lt.Exceptions;
using beveikZinojau.lt.Services.Geography.GeoGameEnum;
using beveikZinojau.lt.Services.Geography.GeoGameInterfaces;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using beveikZinojau.lt.Services.Geography.GeoGameRecords;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;

namespace beveikZinojau.Tests.Geography;

[Trait("Category", "Unit")]
public class GeoQuestionsControllerTests
{
    private readonly Mock<IGeoSessionService> _sessions = new(MockBehavior.Strict);
    private readonly Mock<IGeoQuestionService> _questions = new(MockBehavior.Strict);
    private readonly Mock<IGeoAnswerService> _answers = new(MockBehavior.Strict);
    private readonly Mock<IGeoResultService> _results = new(MockBehavior.Strict);
    private readonly Guid _sessionId = Guid.NewGuid();
    private readonly Guid _playerId = Guid.NewGuid();

    private GeoQuestionsController Create(string? userId = null)
    {
        var controller = new GeoQuestionsController(_sessions.Object, _questions.Object, _answers.Object, _results.Object);
        var identity = userId is null ? new ClaimsIdentity() :
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId)], "Test");
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
        };
        return controller;
    }

    [Fact]
    public void StartSession_ValidRequest_ReturnsSessionAndPassesUserId()
    {
        var request = new GeoSessionCreateRequest { QuestionCount = 3, QuestionTypes = ["capital"] };
        var created = new GeoSessionCreated(_sessionId, 3, ["capital"], _playerId);
        _sessions.Setup(s => s.CreateSession(request, "user-42")).Returns((created, null));
        var ok = Assert.IsType<OkObjectResult>(Create("user-42").StartSession(request));
        Assert.Same(created, ok.Value);
        _sessions.Verify(s => s.CreateSession(request, "user-42"), Times.Once);
    }

    [Fact]
    public void StartSession_InvalidRequest_ReturnsBadRequest()
    {
        var request = new GeoSessionCreateRequest { QuestionCount = 0 };
        _sessions.Setup(s => s.CreateSession(request, null)).Returns((null, "Invalid settings"));
        var bad = Assert.IsType<BadRequestObjectResult>(Create().StartSession(request));
        Assert.Equal("Invalid settings", bad.Value);
    }

    [Fact]
    public async Task GetQuestion_ValidQuestion_ReturnsOk()
    {
        var issued = new GeoQuestionIssued(Guid.NewGuid(), 1, 3, "capital", 15, "Test question", null, ["A", "B", "C", "D"]);
        _questions.Setup(q => q.GetQuestionAsync(_sessionId)).ReturnsAsync((issued, false));
        var ok = Assert.IsType<OkObjectResult>(await Create().GetQuestion(_sessionId));
        Assert.Same(issued, ok.Value);
    }

    [Theory]
    [InlineData(true, 404)]
    [InlineData(false, 409)]
    public async Task GetQuestion_NoQuestion_ReturnsExpectedStatus(bool missing, int expected)
    {
        _questions.Setup(q => q.GetQuestionAsync(_sessionId)).ReturnsAsync(((GeoQuestionIssued?)null, missing));
        var response = Assert.IsAssignableFrom<ObjectResult>(await Create().GetQuestion(_sessionId));
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task GetQuestion_InvalidData_ReturnsNotFound()
    {
        _questions.Setup(q => q.GetQuestionAsync(_sessionId))
            .ThrowsAsync(new InvalidGameDataException("Test source", "Countries", "Empty"));
        var response = Assert.IsAssignableFrom<ObjectResult>(await Create().GetQuestion(_sessionId));
        Assert.Equal(404, response.StatusCode);
        Assert.Equal("Game data is not found.", response.Value);
    }

    [Fact]
    public async Task GetQuestion_UnexpectedException_ReturnsInternalServerError()
    {
        _questions.Setup(q => q.GetQuestionAsync(_sessionId)).ThrowsAsync(new InvalidOperationException("Test failure"));
        var response = Assert.IsAssignableFrom<ObjectResult>(await Create().GetQuestion(_sessionId));
        Assert.Equal(500, response.StatusCode);
        Assert.Equal("An unexpected error occurred.", response.Value);
    }

    [Fact]
    public void CheckAnswer_ValidAnswer_ReturnsOk()
    {
        var request = new GeoAnswerRequest { PlayerId = _playerId, SelectedOptionIndex = 0 };
        var checkedAnswer = new GeoAnswerChecked(true, 0, 80, 80) { CurrentStreak = 1, BestStreak = 1 };
        _answers.Setup(a => a.CheckAnswer(_sessionId, request)).Returns((checkedAnswer, GeoGameError.None));
        var ok = Assert.IsType<OkObjectResult>(Create().CheckAnswer(_sessionId, request));
        Assert.Same(checkedAnswer, ok.Value);
    }

    [Theory]
    [InlineData(GeoGameError.SessionNotFound, 404)]
    [InlineData(GeoGameError.PlayerNotFound, 404)]
    [InlineData(GeoGameError.QuestionNotFound, 404)]
    [InlineData(GeoGameError.WrongSession, 400)]
    [InlineData(GeoGameError.MissingAnswer, 400)]
    [InlineData(GeoGameError.InvalidOption, 400)]
    [InlineData(GeoGameError.AlreadyAnswered, 409)]
    [InlineData(GeoGameError.RoundNotFinished, 409)]
    public void CheckAnswer_ServiceError_ReturnsExpectedStatus(GeoGameError error, int expected)
    {
        var request = new GeoAnswerRequest { PlayerId = _playerId };
        _answers.Setup(a => a.CheckAnswer(_sessionId, request)).Returns((null, error));
        var response = Assert.IsAssignableFrom<ObjectResult>(Create().CheckAnswer(_sessionId, request));
        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task GetResult_ValidResult_ReturnsOk()
    {
        var result = new GeoGameResult(3, 2, 1, 66.7, 140, false) { BestStreak = 2 };
        _results.Setup(r => r.GetResultAsync(_sessionId, _playerId)).ReturnsAsync((result, GeoGameError.None));
        var ok = Assert.IsType<OkObjectResult>(await Create().GetResult(_sessionId, _playerId));
        Assert.Same(result, ok.Value);
    }

    [Theory]
    [InlineData(GeoGameError.SessionNotFound, 404)]
    [InlineData(GeoGameError.PlayerNotFound, 404)]
    [InlineData(GeoGameError.RoundNotFinished, 409)]
    public async Task GetResult_ServiceError_ReturnsExpectedStatus(GeoGameError error, int expected)
    {
        _results.Setup(r => r.GetResultAsync(_sessionId, _playerId)).ReturnsAsync(((GeoGameResult?)null, error));
        var response = Assert.IsAssignableFrom<ObjectResult>(await Create().GetResult(_sessionId, _playerId));
        Assert.Equal(expected, response.StatusCode);
    }
}
