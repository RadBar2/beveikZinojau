using System;
using System.Collections.Generic;
using System.Text;
using beveikZinojau.lt.Services.Geography.GeoGameModels;
using beveikZinojau.lt.Services.Mathematics.MathGameInterfaces;
using beveikZinojau.lt.Services.Mathematics.MathGameRecords;

namespace beveikZinojau.lt.Services.Mathematics
{


    public sealed class MathQuestionGenerator : IMathQuestionGenerator
    {
        // Question type -> symbol shown to the player
        private static readonly Dictionary<string, char> Symbols = new()
        {
            ["add"] = '+',
            ["sub"] = '-',
            ["mul"] = '×',
            ["div"] = '÷'
        };

        public bool IsSupported(string questionType)
        {
            return Symbols.ContainsKey(questionType);
        }

        // Makes one random question of one of the given types
        public GeneratedMathQuestion Generate(
            IReadOnlyList<string> questionTypes,
            Random? random = null)
        {
            random ??= Random.Shared;

            string type = questionTypes[random.Next(questionTypes.Count)];

            int firstOperand;
            int secondOperand;

            if (type == "div")
            {
                // Pick the answer first and build the question from it,
                // so the division always comes out even (no 15 ÷ 12).
                int answer = random.Next(2, 13);
                secondOperand = random.Next(2, 10);
                firstOperand = answer * secondOperand;
            }
            else
            {
                firstOperand = random.Next(10, 20);
                secondOperand = random.Next(10, 20);
            }

            int correctAnswer = Calculate(type, firstOperand, secondOperand);
            string expression = $"{firstOperand} {Symbols[type]} {secondOperand}";

            // The session uses the key to avoid repeating a question in one round.
            // For math the "id" part of the key is the expression itself.
            GeoQuestionKey key = new(expression, type);

            return new GeneratedMathQuestion(
                key,
                type,
                $"{expression} = ?",
                correctAnswer);
        }

        private static int Calculate(string type, int firstOperand, int secondOperand)
        {
            return type switch
            {
                "add" => firstOperand + secondOperand,
                "sub" => firstOperand - secondOperand,
                "mul" => firstOperand * secondOperand,
                "div" => firstOperand / secondOperand,
                _ => throw new ArgumentException($"Unknown question type: {type}")
            };
        }
    }
}
