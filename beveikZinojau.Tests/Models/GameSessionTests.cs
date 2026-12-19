using System;
using System.Collections.Generic;
using System.Text;
using beveikZinojau.lt.Models;
using beveikZinojau.lt.Services.Geography.GeoGameModels;

namespace beveikZinojau.Tests.Models;

public class GameSessionTests
{
    [Fact]
    public void Project_ReturnsCustomShape()
    {
        var session = new GameSession<GeoQuestionKey, string>(5, new List<string> { "capital" }, null);
        Guid playerId = session.AddPlayer();
        session.RecordAnswer(playerId, true, 100, 2.5);

        var summary = session.Project(playerId, s => (s.Correct, s.Points));

        Assert.Equal((1, 100), summary);
    }
}
