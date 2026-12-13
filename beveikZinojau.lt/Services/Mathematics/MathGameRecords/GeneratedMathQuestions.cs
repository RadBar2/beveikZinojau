using System;
using System.Collections.Generic;
using System.Text;
using beveikZinojau.lt.Services.Geography.GeoGameModels;

namespace beveikZinojau.lt.Services.Mathematics.MathGameRecords;

public sealed record GeneratedMathQuestion(
GeoQuestionKey Key,
string QuestionType,
string Text,
int CorrectAnswer);
