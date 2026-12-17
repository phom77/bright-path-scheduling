namespace BrightPath.Api.Bookings;

public record CreateBookingRequest(
    long StudentId, string? TutorId, string? RoomId, DateTimeOffset StartsAt, int DurationMin, string? Actor, string? Note);

public record StudentDto(long Id, string Name);

public record BookingDto(
    string Id, long LessonId, long StudentId, string StudentName, string TutorId, string RoomId,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Status, bool AfterCutoff);

public record BookingListItem(
    string Id, long LessonId, string StudentName, string TutorId, string RoomId,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Status, bool Legacy, string? Note);

public record MoveBookingRequest(
    DateTimeOffset StartsAt, string? RoomId, int? DurationMin, string? Actor, string? Reason);

public record CancelBookingRequest(string? CancelledBy, string? Actor, string? Reason);

public record CancelledBookingDto(
    string Id, long LessonId, long StudentId, string StudentName, string TutorId, string RoomId,
    DateTimeOffset StartsAt, DateTimeOffset EndsAt, string Status, bool AfterCutoff, bool LateCancellation)
    : BookingDto(Id, LessonId, StudentId, StudentName, TutorId, RoomId, StartsAt, EndsAt, Status, AfterCutoff);

public record BookingChangeDto(
    string Kind, DateTimeOffset ChangedAt, string Actor, string? Reason,
    System.Text.Json.JsonElement? Before, System.Text.Json.JsonElement After, bool AfterCutoff);

public record ConflictBody(string Rule, string Message, IReadOnlyList<string> ConflictsWith);

/// <summary>Outcome of creating a booking: exactly one of Booking, Error (400) or Conflict (409).</summary>
public class CreateBookingResult
{
    public BookingDto? Booking { get; private init; }
    public string? Error { get; private init; }
    public ConflictBody? Conflict { get; private init; }

    public static CreateBookingResult Created(BookingDto booking) => new() { Booking = booking };
    public static CreateBookingResult Invalid(string error) => new() { Error = error };
    public static CreateBookingResult Refused(string rule, string message, IReadOnlyList<string>? conflictsWith = null) =>
        new() { Conflict = new ConflictBody(rule, message, conflictsWith ?? []) };
}

/// <summary>Outcome of moving or cancelling: exactly one of Value, NotFound (404), Error (400) or Conflict (409).</summary>
public class ChangeResult<T> where T : class
{
    public T? Value { get; private init; }
    public bool IsNotFound { get; private init; }
    public string? Error { get; private init; }
    public ConflictBody? Conflict { get; private init; }

    public static ChangeResult<T> Ok(T value) => new() { Value = value };
    public static ChangeResult<T> NotFound() => new() { IsNotFound = true };
    public static ChangeResult<T> Invalid(string error) => new() { Error = error };
    public static ChangeResult<T> Refused(string rule, string message, IReadOnlyList<string>? conflictsWith = null) =>
        new() { Conflict = new ConflictBody(rule, message, conflictsWith ?? []) };
}
