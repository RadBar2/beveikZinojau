namespace beveikZinojau.lt.Exceptions;

[Serializable]
public class InvalidGameDataException : Exception
{
    public string SourceName { get; }
    public string Record { get; }
    public string Reason { get; }

    public InvalidGameDataException(string source, string record, string reason)
        : base($"Invalid game data for record '{record}' from source '{source}': {reason}")
    {
        SourceName = source;
        Record = record;
        Reason = reason;
    }
}

