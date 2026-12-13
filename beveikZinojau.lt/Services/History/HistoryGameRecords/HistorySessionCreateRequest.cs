using beveikZinojau.lt.Models.Enums;
using System;
using System.Collections.Generic;
using System.Text;

namespace beveikZinojau.lt.Services.History.HistoryGameRecords
{
    public record HistorySessionCreateRequest(
        int QuestionCount,
        string Scope,
        string Period,
        DifficultyLevel Difficulty
    )
    {
        public bool? IsMultiplayer { get; init; }
        public int? Seed { get; init; }
    }
}
