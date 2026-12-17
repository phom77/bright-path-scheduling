namespace BrightPath.Domain;

public static class LocalTime
{
    /// <summary>Local time is a fixed +07:00 (Vietnam has no DST).</summary>
    public static readonly TimeSpan Offset = TimeSpan.FromHours(7);
}
