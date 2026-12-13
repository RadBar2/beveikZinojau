using beveikZinojau.lt.Models.Records;
using System;
using System.Collections.Generic;
using System.Text;

namespace beveikZinojau.lt.Models
{
    public class GameSession<TKey> where TKey : notnull, IEquatable<TKey>
    {

        protected readonly object _sync = new();
        private readonly HashSet<TKey> usedQuestions = new();
        private readonly Dictionary<Guid, PlayerProgress> players = new();
        private readonly Random _questionRandom;


        private int generatedQuestions = 0;
        public int QuestionCount { get; }
        public string? UserId { get; }
        public bool? IsMultiplayer { get; }

        public GameSession(int questionCount, string? userId, bool? isMultiplayer = null, int? seed = null)
        {
            QuestionCount = questionCount;
            UserId = userId;
            IsMultiplayer = isMultiplayer;
            _questionRandom = new Random(seed ?? Random.Shared.Next());
        }

        public Random CreateQuestionRandom()
        {
            lock (_sync)
            {
                return new Random(_questionRandom.Next());
            }
        }

        public bool TryRecordQuestion(
            TKey questionKey,
            out int questionNumber)
        {
            lock (_sync)
            {
                if (generatedQuestions >= QuestionCount ||
                    !usedQuestions.Add(questionKey))
                {
                    questionNumber = 0;
                    return false;
                }

                generatedQuestions++;
                questionNumber = generatedQuestions;
                return true;
            }
        }


        public Guid AddPlayer()
        {
            lock (_sync)
            {
                Guid playerId = Guid.NewGuid();
                players.Add(playerId, new PlayerProgress());

                return playerId;
            }
        }

        public bool HasPlayer(Guid playerId)
        {
            lock (_sync)
            {
                return players.ContainsKey(playerId);
            }
        }

        public int RecordAnswer(Guid playerId, bool isCorrect, int points, double answerTimeSeconds)
        {
            return RecordAnswerWithStats(playerId, isCorrect, points, answerTimeSeconds).Points;
        }

        public PlayerStats RecordAnswerWithStats(Guid playerId, bool isCorrect, int points, double answerTimeSeconds)
        {
            lock (_sync)
            {
                PlayerProgress progress = players[playerId];
                progress.RecordAnswer(isCorrect, points, answerTimeSeconds);

                return PlayerStats.FromProgress(progress);
            }
        }

        public PlayerStats? GetPlayerStats(Guid playerId)
        {
            lock (_sync)
            {
                if (!players.TryGetValue(playerId, out var progress))
                    return null;

                return PlayerStats.FromProgress(progress);
            }
        }

        //For specific stats
        public TResult? Project<TResult>(Guid playerId, Func<PlayerStats, TResult> projector)
        {
            ArgumentNullException.ThrowIfNull(projector);

            var stats = GetPlayerStats(playerId);
            return stats is { } s ? projector(s) : default;
        }

        //True only for the first caller
        public bool TryMarkSaved(Guid playerId)
        {
            lock (_sync)
            {
                if (!players.TryGetValue(playerId, out var progress) || progress.Saved)
                    return false;
                progress.Saved = true;
                return true;
            }
        }

        // Used when the database write failed so the save can be retried
        public void UnmarkSaved(Guid playerId)
        {
            lock (_sync)
            {
                if (players.TryGetValue(playerId, out var progress))
                    progress.Saved = false;
            }
        }
        public bool IsFull
        {
            get
            {
                lock (_sync)
                    return generatedQuestions >= QuestionCount;
            }
        }
    }

    public class GameSession<TKey, TCategory> : GameSession<TKey>
        where TKey : notnull, IEquatable<TKey>
    {
        public IReadOnlyList<TCategory> Categories { get; }
        public GameSession(int questionCount, IEnumerable<TCategory> categories, string? userId, bool? isMultiplayer = null, int? seed = null) : base(questionCount, userId, isMultiplayer, seed)
        {
            ArgumentNullException.ThrowIfNull(categories);
            Categories = Array.AsReadOnly(categories.ToArray());
        }

    }

}
