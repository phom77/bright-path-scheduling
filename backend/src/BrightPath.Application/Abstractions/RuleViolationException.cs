namespace BrightPath.Application.Abstractions;

/// <summary>Which resource clashed when the store refused a write.</summary>
public enum ClashKind { Room, Tutor, Student }

/// <summary>
/// Thrown by the store when a "must never be broken" rule (R-ROOM, R-STUDENT) rejects a write.
/// The transaction is unusable afterwards: dispose it, then look up the clashing bookings.
/// </summary>
public class RuleViolationException(string rule, string message, ClashKind clash) : Exception(message)
{
    public string Rule { get; } = rule;
    public ClashKind Clash { get; } = clash;
}
