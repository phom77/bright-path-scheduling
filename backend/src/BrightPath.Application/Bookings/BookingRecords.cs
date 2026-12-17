namespace BrightPath.Application.Bookings;

/// <summary>A booking joined with its lesson and student; times are local (+07:00).</summary>
public record BookingRecord(
    string Id, long LessonId, long StudentId, string StudentName, string TutorId, string RoomId,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Status, bool Legacy, string? Note);

/// <summary>One stored history entry; Before/After are JSON text.</summary>
public record ChangeRecord(
    string Kind, DateTimeOffset ChangedAt, string Actor, string? Reason, string? BeforeJson, string AfterJson, bool AfterCutoff);
