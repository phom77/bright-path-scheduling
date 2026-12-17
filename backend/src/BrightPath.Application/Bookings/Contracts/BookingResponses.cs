namespace BrightPath.Application.Bookings.Contracts;

public record BookingDto(
    string Id, long LessonId, long StudentId, string StudentName, string TutorId, string RoomId,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Status, bool AfterCutoff);

public record BookingListItem(
    string Id, long LessonId, string StudentName, string TutorId, string RoomId,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Status, bool Legacy, string? Note);

public record CancelledBookingDto(
    string Id, long LessonId, long StudentId, string StudentName, string TutorId, string RoomId,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Status, bool AfterCutoff, bool LateCancellation)
    : BookingDto(Id, LessonId, StudentId, StudentName, TutorId, RoomId, StartsAt, EndsAt, Status, AfterCutoff);

public record BookingChangeDto(
    string Kind, DateTimeOffset ChangedAt, string Actor, string? Reason,
    System.Text.Json.JsonElement? Before, System.Text.Json.JsonElement After, bool AfterCutoff);
