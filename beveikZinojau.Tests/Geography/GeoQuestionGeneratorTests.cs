using beveikZinojau.lt.Models;
using beveikZinojau.lt.Services.Geography;

namespace beveikZinojau.Tests.Geography;

[Trait("Category", "Unit")]
public class GeoQuestionGeneratorTests
{
    private readonly GeoQuestionGenerator _generator = new();

    private static Country[] Countries() =>
    [
        new() { Iso2 = "LT", Name = "Lietuva", Capital = "Vilnius", Flag = "lt-flag", Map = "lt-map", Outline = "lt-outline", Neighbours = ["Latvija", "Lenkija"] },
        new() { Iso2 = "LV", Name = "Latvija", Capital = "Ryga", Flag = "lv-flag", Map = "lv-map", Outline = "lv-outline" },
        new() { Iso2 = "PL", Name = "Lenkija", Capital = "Varšuva", Flag = "pl-flag", Map = "pl-map", Outline = "pl-outline" },
        new() { Iso2 = "FR", Name = "Prancūzija", Capital = "Paryžius", Flag = "fr-flag", Map = "fr-map", Outline = "fr-outline" },
        new() { Iso2 = "IT", Name = "Italija", Capital = "Roma", Flag = "it-flag", Map = "it-map", Outline = "it-outline" },
        new() { Iso2 = "ES", Name = "Ispanija", Capital = "Madridas", Flag = "es-flag", Map = "es-map", Outline = "es-outline" }
    ];

    [Theory]
    [InlineData("capital")]
    [InlineData("flag")]
    [InlineData("map")]
    [InlineData("outline")]
    public void GenerateCandidates_KnownType_HasFourDistinctOptionsAndCorrectAnswer(string type)
    {
        var countries = Countries();
        var generated = _generator.GenerateCandidates([type], countries, new Random(42)).ToArray();
        Assert.Equal(countries.Length, generated.Length);
        Assert.All(generated, question =>
        {
            var country = Assert.Single(countries, c => c.Iso2 == question.Key.CountryIso2);
            Assert.Equal(type, question.QuestionType);
            Assert.Equal(4, question.Options.Length);
            Assert.Equal(4, question.Options.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.InRange(question.CorrectOptionIndex, 0, 3);
            Assert.Equal(type == "capital" ? country.Capital : country.Name,
                question.Options[question.CorrectOptionIndex]);
            Assert.Equal(type switch
            {
                "flag" => country.Flag,
                "map" => country.Map,
                "outline" => country.Outline,
                _ => null
            }, question.ImageUrl);
        });
    }

    [Fact]
    public void GenerateCandidates_Neighbour_OnlyCorrectOptionBordersCountry()
    {
        var countries = Countries();
        var question = Assert.Single(_generator.GenerateCandidates(["neighbour"], countries, new Random(42)));
        Assert.Equal("LT", question.Key.CountryIso2);
        Assert.Equal(4, question.Options.Length);
        Assert.InRange(question.CorrectOptionIndex, 0, 3);
        Assert.Contains(question.Options[question.CorrectOptionIndex], countries[0].Neighbours);
        Assert.Single(question.Options.Where(option => countries[0].Neighbours.Contains(option)));
    }

    [Fact]
    public void GenerateCandidates_SameSeedAndDifferentInputOrder_ReturnsSameQuestions()
    {
        var countries = Countries();
        string[] types = ["capital", "flag", "map", "outline", "neighbour"];
        var first = _generator.GenerateCandidates(types, countries, new Random(123)).ToArray();
        var second = _generator.GenerateCandidates(types, countries.Reverse().ToArray(), new Random(123)).ToArray();
        Assert.NotEmpty(first);
        Assert.Equal(first.Length, second.Length);
        for (int i = 0; i < first.Length; i++)
        {
            Assert.Equal(first[i].Key, second[i].Key);
            Assert.Equal(first[i].QuestionType, second[i].QuestionType);
            Assert.Equal(first[i].Text, second[i].Text);
            Assert.Equal(first[i].ImageUrl, second[i].ImageUrl);
            Assert.Equal(first[i].Options, second[i].Options);
            Assert.Equal(first[i].CorrectOptionIndex, second[i].CorrectOptionIndex);
        }
    }

    [Fact]
    public void GenerateCandidates_TooFewOptions_ReturnsEmpty()
    {
        Assert.Empty(_generator.GenerateCandidates(["capital"], Countries().Take(3).ToArray(), new Random(42)));
    }

    [Fact]
    public void GenerateCandidates_UnknownType_ReturnsEmpty()
    {
        Assert.Empty(_generator.GenerateCandidates(["invalid"], Countries(), new Random(42)));
    }

    [Fact]
    public void GenerateCandidates_EmptyCountries_ReturnsEmpty()
    {
        Assert.Empty(_generator.GenerateCandidates(["capital"], [], new Random(42)));
    }

    [Fact]
    public void GenerateCandidates_MissingCapital_SkipsCountry()
    {
        var countries = Countries();
        countries[0].Capital = null;
        var questions = _generator.GenerateCandidates(["capital"], countries, new Random(42)).ToArray();
        Assert.Equal(countries.Length - 1, questions.Length);
        Assert.DoesNotContain(questions, q => q.Key.CountryIso2 == "LT");
    }
}
