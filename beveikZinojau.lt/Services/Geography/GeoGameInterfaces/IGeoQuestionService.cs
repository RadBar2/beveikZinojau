using beveikZinojau.lt.Services.Geography.GeoGameRecords;

namespace beveikZinojau.lt.Services.Geography.GeoGameInterfaces;

public interface IGeoQuestionService
{
    Task<(GeoQuestionIssued? Question, bool SessionMissing)> GetQuestionAsync(Guid sessionId);
}
