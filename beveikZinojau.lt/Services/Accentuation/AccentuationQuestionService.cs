using beveikZinojau.lt.Exceptions;
using beveikZinojau.lt.Scoring.Accentuation;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameInterfaces;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameModels;
using beveikZinojau.lt.Services.Accentuation.AccentuationGameRecords;
using beveikZinojau.lt.Services.ServiceHelpers;
using Microsoft.Extensions.Caching.Memory;

namespace beveikZinojau.lt.Services.Accentuation;

public class AccentuationQuestionService : IAccentuationQuestionService
{
    private readonly IAccentuationSessionService _sessions;
    private readonly IAccentuationRepository _repository;
    private readonly CacheStore<StoredAccentuationQuestion> _questions;

    public AccentuationQuestionService(
        IAccentuationSessionService sessions,
        IAccentuationRepository repository,
        IMemoryCache cache)
    {
        _sessions = sessions;
        _repository = repository;
        _questions = new(cache, "acc-question");
    }

    public async Task<(AccentuationQuestionIssued? Question, bool SessionMissing)> GetQuestionAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        var session = _sessions.GetSession(sessionId);

        if (session is null)
            return (null, true);

        if (session.IsFull)
            return (null, false);

        IReadOnlyList<AccentuationEntry> entries = await _repository.GetEntriesAsync(
            session.Categories,
            cancellationToken);

        if (entries.Count == 0)
        {
            throw new InvalidGameDataException(
                "Accentuation Entries",
                "Entries",
                "No entries available to generate questions."
            );
        }

        foreach (AccentuationEntry entry in entries
            .OrderBy(entry => entry.Id)
            .OrderBy(_ => session.NextRandom()))
        {
            if (string.IsNullOrWhiteSpace(entry.AccentedWord))
                continue;

            string uniqueKey = $"{entry.Level}:{entry.AccentedWord}";

            if (!session.TryRecordQuestion(uniqueKey, out int number))
            {
                if (session.IsFull)
                    break;
                continue;
            }

            StoredAccentuationQuestion stored = new()
            {
                SessionId = sessionId,
                RoundNumber = number,
                Level = entry.Level,
                Word = entry.Word,
                AccentedWord = entry.AccentedWord,
                CorrectPosition = entry.Position,
                CorrectAccentType = entry.AccentType,
                Rule = entry.Rule
            };

            Guid questionId = _questions.Add(stored);
            string explanation = entry.Explanations.FirstOrDefault() ?? string.Empty;

            AccentuationQuestionIssued issued = new(
                questionId,
                number,
                session.QuestionCount,
                entry.Level,
                AccentuationQuestionRules.DefaultTimeLimitSeconds,
                entry.Word,
                explanation
            );

            return (issued, false);
        }

        return (null, false);
    }
}
