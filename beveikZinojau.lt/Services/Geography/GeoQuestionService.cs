using beveikZinojau.lt.Exceptions;
using beveikZinojau.lt.Models;
using beveikZinojau.lt.Scoring.Geography;
using beveikZinojau.lt.Services.Geography.GeoGameInterfaces;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using beveikZinojau.lt.Services.Geography.GeoGameRecords;
using beveikZinojau.lt.Services.ServiceHelpers;
using Microsoft.Extensions.Caching.Memory;

namespace beveikZinojau.lt.Services.Geography;

public class GeoQuestionService : IGeoQuestionService
{

    private readonly IGeoSessionService _sessions;
    private readonly IGeoQuestionGenerator _generator;
    private readonly CacheStore<StoredGeoQuestion> _questions;
    private readonly ICountryRepository _countryRepository;
    public GeoQuestionService(
        IGeoSessionService sessions,
        IGeoQuestionGenerator generator,
        IMemoryCache cache,
        ICountryRepository countryRepository)
    {
        _sessions = sessions;
        _generator = generator;
        _questions = new(cache, "geo-question");
        _countryRepository = countryRepository;
    }

    public async Task<(GeoQuestionIssued? Question, bool SessionMissing)> GetQuestionAsync(Guid sessionId)
    {
        var session = _sessions.GetSession(sessionId);

        if (session is null)
            return (null, true);

        if (session.IsFull)
            return (null, false);

        IReadOnlyList<Country> countries = await _countryRepository.GetCountriesAsync();

        if (countries.Count == 0)
        {
            throw new InvalidGameDataException(
                "PostgreSQL Countries",
                "Countries",
                "No countries available to generate questions."
            );
        }

        foreach (GeneratedGeoQuestion generated in
            _generator.GenerateCandidates(
                session.Categories,
                countries,
                session.CreateQuestionRandom()))
        {
            if (!session.TryRecordQuestion(generated.Key, out int number))
            {
                if (session.IsFull)
                    break;

                continue;
            }


            StoredGeoQuestion stored = new()
            {
                SessionId = sessionId,
                RoundNumber = number,
                QuestionType = generated.QuestionType,
                Options = generated.Options,
                CorrectOptionIndex = generated.CorrectOptionIndex
            };

            Guid questionId = _questions.Add(stored);


            GeoQuestionIssued question = new(
                questionId,
                number,
                session.QuestionCount,
                generated.QuestionType,
                GeoQuestionRules.For(generated.QuestionType).TimeLimitSeconds,
                generated.Text,
                generated.ImageUrl,
                generated.Options
            );

            return (question, false);
        }

        return (null, false);
    }
}
