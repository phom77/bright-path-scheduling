namespace BrightPath.Application.Seed;

/// <summary>One line of lessons_export.csv, with local (+07:00) start and end.</summary>
public record ExportRow(string Id, DateTimeOffset Start, DateTimeOffset End, string Student, string Tutor,
    string Room, string Status, DateTimeOffset? CancelledAt, string? Note)
{
    public bool Cancelled => Status == Domain.BookingStatus.Cancelled;
    public LessonKey Key => new(Tutor, Room, Start, End);
}

public record struct LessonKey(string Tutor, string Room, DateTimeOffset Start, DateTimeOffset End);

public record TutorRow(string Id, string Name, string Subject);

public record ExportData(IReadOnlyList<ExportRow> Rows, IReadOnlyList<TutorRow> Tutors);

/// <summary>A lesson to load: its slot, status, whether it is history, and the bookings in it.</summary>
public record SeedLesson(LessonKey Key, string Status, bool Legacy, IReadOnlyList<ExportRow> Rows);

/// <summary>Everything the writer stores, in insertion order.</summary>
public record SeedPlan(IReadOnlyList<TutorRow> Tutors, IReadOnlyList<string> Students,
    IReadOnlyList<SeedLesson> Lessons, IReadOnlyList<SeedIssue> Issues, int HighestBookingNumber);
