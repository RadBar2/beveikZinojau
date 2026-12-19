using beveikZinojau.lt.Services.Geography.GeoGameEnum;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using beveikZinojau.lt.Services.Geography.GeoGameRecords;

namespace beveikZinojau.lt.Services.Geography.GeoGameInterfaces;

public interface IGeoAnswerService
{
    (GeoAnswerChecked? Answer, GeoGameError Error) CheckAnswer(Guid sessionId, GeoAnswerRequest request);
}
