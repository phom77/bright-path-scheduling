namespace BrightPath.Application.Bookings.Contracts;

public record CreateBookingRequest(
    long StudentId, string? TutorId, string? RoomId, DateTimeOffset StartsAt, int DurationMin, string? Actor, string? Note);

public record MoveBookingRequest(
    DateTimeOffset StartsAt, string? RoomId, int? DurationMin, string? Actor, string? Reason);

public record CancelBookingRequest(string? CancelledBy, string? Actor, string? Reason);
