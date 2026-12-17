using BrightPath.Application.Bookings.Contracts;

namespace BrightPath.Application.Bookings;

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
