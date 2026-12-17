namespace BrightPath.Domain;

public static class BookingStatus
{
    public const string Booked = "booked";
    public const string Cancelled = "cancelled";
}

public static class LessonStatus
{
    public const string Scheduled = "scheduled";
    public const string Cancelled = "cancelled";
}

/// <summary>The kind of an entry in a booking's change history.</summary>
public static class ChangeKind
{
    public const string Booked = "booked";
    public const string Moved = "moved";
    public const string Cancelled = "cancelled";
}

public static class CancelledBy
{
    public const string Family = "family";
    public const string Centre = "centre";

    public static bool IsValid(string? value) => value is Family or Centre;
}
