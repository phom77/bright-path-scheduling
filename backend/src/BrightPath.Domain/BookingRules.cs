namespace BrightPath.Domain;

/// <summary>Pure booking rules and limits (no database, no clock): R-OPEN, R-CUTOFF, R-CANCEL, R-LOAD, R-PAIR.</summary>
public static class BookingRules
{
    public const int MaxLessonsPerTutorDay = 6;
    public const int MaxStudentsPerLesson = 2;

    public static bool IsAllowedDuration(int durationMin) => durationMin is 60 or 90;

    /// <summary>R-OPEN on a local start time: Tuesday to Sunday, 09:00 to 21:00, within one day.</summary>
    public static bool IsOpen(DateTimeOffset localStart, int durationMin)
    {
        var startMinute = (int)localStart.TimeOfDay.TotalMinutes;
        return localStart.DayOfWeek != DayOfWeek.Monday
            && startMinute >= 9 * 60 && startMinute + durationMin <= 21 * 60;
    }

    /// <summary>R-CUTOFF: changes made from 16:00 local on the day before a lesson are "after cut-off".</summary>
    public static bool IsAfterCutoff(DateTimeOffset now, DateTimeOffset lessonStart)
    {
        var lessonDay = lessonStart.ToOffset(LocalTime.Offset).Date;
        var cutoff = new DateTimeOffset(lessonDay.AddDays(-1).AddHours(16), LocalTime.Offset);
        return now >= cutoff;
    }

    /// <summary>R-CANCEL: a family cancelling less than 4 hours before the lesson is a late cancellation.</summary>
    public static bool IsLateCancellation(string cancelledBy, DateTimeOffset lessonStart, DateTimeOffset now) =>
        cancelledBy == CancelledBy.Family && lessonStart - now < TimeSpan.FromHours(4);
}
