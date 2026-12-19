namespace beveikZinojau.lt.Models;

// A question's original issue time is used in solo play. Multiplayer uses
// the server's common start time, assigned once all participants are ready.
public abstract class MultiplayerTimedQuestion
{
    private long _sharedStartTicks;

    public Guid SessionId { get; init; }
    public int RoundNumber { get; init; }
    public DateTime ServedAt { get; init; } = DateTime.UtcNow;
    public bool HasSharedStart => Interlocked.Read(ref _sharedStartTicks) != 0;
    public DateTime EffectiveServedAt
    {
        get
        {
            long ticks = Interlocked.Read(ref _sharedStartTicks);
            return ticks == 0 ? ServedAt : new DateTime(ticks, DateTimeKind.Utc);
        }
    }

    public void StartTogether(DateTime utcStart)
    {
        Interlocked.CompareExchange(ref _sharedStartTicks, utcStart.Ticks, 0);
    }
}
