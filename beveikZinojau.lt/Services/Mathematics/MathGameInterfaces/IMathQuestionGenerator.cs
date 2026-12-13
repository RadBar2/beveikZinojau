using beveikZinojau.lt.Services.Mathematics.MathGameRecords;

namespace beveikZinojau.lt.Services.Mathematics.MathGameInterfaces
{
    public interface IMathQuestionGenerator
    {
        GeneratedMathQuestion Generate(
            IReadOnlyList<string> questionTypes,
            Random? random = null);
        bool IsSupported(string questionType);
    }
}