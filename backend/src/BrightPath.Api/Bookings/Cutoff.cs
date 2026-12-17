using BrightPath.Api.Clock;

namespace BrightPath.Api.Bookings;

/// <summary>R-CUTOFF: changes made from 16:00 local on the day before a lesson are "after cut-off".</summary>
public static class Cutoff
{
    private static readonly TimeSpan Offset = PinnedTimeProvider.LocalOffset;

    public static bool IsAfterCutoff(DateTimeOffset now, DateTimeOffset lessonStart)
    {
        var lessonDay = lessonStart.ToOffset(Offset).Date;
        var cutoff = new DateTimeOffset(lessonDay.AddDays(-1).AddHours(16), Offset);
        return now >= cutoff;
    }
}
