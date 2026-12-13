namespace beveikZinojau.lt.Services.Geography.GeoGameModels
{
    public class GeoSessionCreateRequest
    {
        public int QuestionCount { get; set; }

        public List<string> QuestionTypes { get; set; } = new();
        public bool? IsMultiplayer { get; set; }
        public int? Seed { get; set; }
    }
}
