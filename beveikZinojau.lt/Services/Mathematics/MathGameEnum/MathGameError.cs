using System;
using System.Collections.Generic;
using System.Text;

namespace beveikZinojau.lt.Services.Mathematics.MathGameEnum;

public enum MathGameError
{
    None,
    SessionNotFound,
    PlayerNotFound,
    QuestionNotFound,
    WrongSession,
    MissingAnswer,
    InvalidAnswer,
    AlreadyAnswered,
    RoundNotFinished
}
