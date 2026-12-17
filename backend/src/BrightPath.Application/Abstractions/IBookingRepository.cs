using BrightPath.Application.Bookings;

namespace BrightPath.Application.Abstractions;

/// <summary>Data operations the booking use cases need. Times in and out are local (+07:00) instants.</summary>
public interface IBookingRepository
{
    Task<(bool Student, bool Tutor, bool Room)> ExistAsync(long studentId, string tutorId, string roomId);
    Task<bool> RoomExistsAsync(string roomId);
    Task<bool> BookingExistsAsync(string id);

    Task<BookingRecord> GetAsync(string id);
    /// <summary>Loads a booking and locks it and its lesson for the rest of the transaction.</summary>
    Task<BookingRecord?> FindForUpdateAsync(string id);
    Task<List<BookingRecord>> ListByDateAsync(DateTimeOffset from, DateTimeOffset to);
    Task<List<ChangeRecord>> ListChangesAsync(string bookingId);

    /// <summary>The scheduled, current lesson in exactly this slot (locked), if any.</summary>
    Task<long?> FindScheduledLessonForUpdateAsync(string tutorId, string roomId, DateTimeOffset start, DateTimeOffset end);
    Task<int> CountActiveBookingsAsync(long lessonId);
    Task LockTutorAsync(string tutorId);
    Task<int> CountScheduledLessonsOnDayAsync(string tutorId, DateOnly localDay);

    /// <exception cref="RuleViolationException">R-ROOM when the room or tutor is already in use.</exception>
    Task<long> InsertLessonAsync(string tutorId, string roomId, DateTimeOffset start, DateTimeOffset end);
    Task CancelLessonAsync(long lessonId);

    /// <exception cref="RuleViolationException">R-STUDENT when the student is already in this lesson.</exception>
    Task<string> InsertBookingAsync(long lessonId, DateTimeOffset start, DateTimeOffset end, long studentId, string? note);
    /// <exception cref="RuleViolationException">R-STUDENT when the student already has a lesson then.</exception>
    Task MoveBookingAsync(string id, long lessonId, DateTimeOffset start, DateTimeOffset end);
    Task MarkCancelledAsync(string id, DateTimeOffset at, string cancelledBy, bool late);

    Task InsertChangeAsync(string bookingId, string kind, DateTimeOffset at, string actor, string? reason,
        string? beforeJson, string afterJson, bool afterCutoff);

    Task<List<string>> FindConflictingBookingIdsAsync(ClashKind clash, string? roomId, string? tutorId, long studentId,
        DateTimeOffset start, DateTimeOffset end, string? exceptBookingId);
}
