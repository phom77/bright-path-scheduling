using System.Text.Json;
using BrightPath.Application.Abstractions;
using BrightPath.Application.Bookings.Contracts;
using BrightPath.Domain;

namespace BrightPath.Application.Bookings;

/// <summary>
/// Booking use cases. Holds the order of the rules that need the clock or a count (R-PAST, R-OPEN, R-LOAD, R-PAIR);
/// R-ROOM and R-STUDENT come back from the store as a <see cref="RuleViolationException"/>.
/// </summary>
public class BookingService(IUnitOfWork uow, TimeProvider clock)
{
    private const string OpenMessage = "The centre is open Tuesday to Sunday, 09:00 to 21:00.";

    public async Task<List<BookingListItem>> ListByDateAsync(DateOnly date)
    {
        var from = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), LocalTime.Offset);
        await using var tx = await uow.BeginAsync();
        var rows = await tx.ListByDateAsync(from, from.AddDays(1));
        return rows.Select(r => new BookingListItem(r.Id, r.LessonId, r.StudentName, r.TutorId, r.RoomId,
            r.StartsAt, r.EndsAt, r.Status, r.Legacy, r.Note)).ToList();
    }

    public async Task<CreateBookingResult> CreateAsync(CreateBookingRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Actor)) return CreateBookingResult.Invalid("actor is required.");
        if (!BookingRules.IsAllowedDuration(req.DurationMin)) return CreateBookingResult.Invalid("durationMin must be 60 or 90.");
        if (string.IsNullOrWhiteSpace(req.TutorId) || string.IsNullOrWhiteSpace(req.RoomId))
            return CreateBookingResult.Invalid("tutorId and roomId are required.");

        var start = req.StartsAt.ToOffset(LocalTime.Offset);
        var end = start.AddMinutes(req.DurationMin);
        var now = clock.GetUtcNow();

        RuleViolationException violation;
        try
        {
            await using var tx = await uow.BeginAsync();
            var known = await tx.ExistAsync(req.StudentId, req.TutorId, req.RoomId);
            if (!known.Student) return CreateBookingResult.Invalid("Unknown studentId.");
            if (!known.Tutor) return CreateBookingResult.Invalid("Unknown tutorId.");
            if (!known.Room) return CreateBookingResult.Invalid("Unknown roomId.");

            if (start <= now) return CreateBookingResult.Refused(RuleIds.Past, "The lesson must start in the future.");
            if (!BookingRules.IsOpen(start, req.DurationMin)) return CreateBookingResult.Refused(RuleIds.Open, OpenMessage);

            var (lessonId, refusal) = await JoinOrCreateLessonAsync(tx, req.TutorId, req.RoomId, start, end);
            if (refusal is not null) return CreateBookingResult.Refused(refusal.Rule, refusal.Message);

            var bookingId = await tx.InsertBookingAsync(lessonId!.Value, start, end, req.StudentId, req.Note);
            var row = await tx.GetAsync(bookingId);
            var afterCutoff = BookingRules.IsAfterCutoff(now, start);
            await tx.InsertChangeAsync(bookingId, ChangeKind.Booked, now, req.Actor, null, null,
                JsonSerializer.Serialize(Snapshot(row)), afterCutoff);

            await tx.CommitAsync();
            return CreateBookingResult.Created(ToDto(row, afterCutoff));
        }
        catch (RuleViolationException ex)
        {
            violation = ex;
        }

        var conflicts = await FindConflictsAsync(violation, req.RoomId, req.TutorId, req.StudentId, start, end, null);
        return CreateBookingResult.Refused(violation.Rule, violation.Message, conflicts);
    }

    public async Task<ChangeResult<BookingDto>> MoveAsync(string id, MoveBookingRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Actor)) return ChangeResult<BookingDto>.Invalid("actor is required.");
        if (req.StartsAt == default) return ChangeResult<BookingDto>.Invalid("startsAt is required.");
        if (req.DurationMin is { } d && !BookingRules.IsAllowedDuration(d))
            return ChangeResult<BookingDto>.Invalid("durationMin must be 60 or 90.");

        var now = clock.GetUtcNow();
        var newStart = req.StartsAt.ToOffset(LocalTime.Offset);

        string roomId = "", tutorId = "";
        long studentId = 0;
        var newEnd = newStart;
        RuleViolationException violation;
        try
        {
            await using var tx = await uow.BeginAsync();

            var old = await tx.FindForUpdateAsync(id);
            if (old is null) return ChangeResult<BookingDto>.NotFound();

            var duration = req.DurationMin ?? (int)(old.EndsAt - old.StartsAt).TotalMinutes;
            roomId = string.IsNullOrWhiteSpace(req.RoomId) ? old.RoomId : req.RoomId;
            tutorId = old.TutorId;
            studentId = old.StudentId;
            if (!await tx.RoomExistsAsync(roomId)) return ChangeResult<BookingDto>.Invalid("Unknown roomId.");
            newEnd = newStart.AddMinutes(duration);
            if (old.Status != BookingStatus.Booked || old.Legacy)
                return ChangeResult<BookingDto>.Refused(RuleIds.NotActive, "Only an active, current booking can be moved.");
            if (old.StartsAt <= now) return ChangeResult<BookingDto>.Refused(RuleIds.Past, "The lesson has already started.");
            if (newStart == old.StartsAt && roomId == old.RoomId && newEnd == old.EndsAt)
                return ChangeResult<BookingDto>.Invalid("The new time and room are the same as the current ones.");
            if (newStart <= now) return ChangeResult<BookingDto>.Refused(RuleIds.Past, "The lesson must start in the future.");
            if (!BookingRules.IsOpen(newStart, duration)) return ChangeResult<BookingDto>.Refused(RuleIds.Open, OpenMessage);

            // Free the old slot first (so a short shift in the same room does not clash with itself),
            // but only if this booking is the lesson's last active one. The lesson row is never edited in place.
            if (await tx.CountActiveBookingsAsync(old.LessonId) == 1) await tx.CancelLessonAsync(old.LessonId);

            var (lessonId, refusal) = await JoinOrCreateLessonAsync(tx, old.TutorId, roomId, newStart, newEnd);
            if (refusal is not null) return ChangeResult<BookingDto>.Refused(refusal.Rule, refusal.Message);

            await tx.MoveBookingAsync(id, lessonId!.Value, newStart, newEnd);

            var row = await tx.GetAsync(id);
            var afterCutoff = BookingRules.IsAfterCutoff(now, old.StartsAt) || BookingRules.IsAfterCutoff(now, newStart);
            await tx.InsertChangeAsync(id, ChangeKind.Moved, now, req.Actor, req.Reason,
                JsonSerializer.Serialize(Snapshot(old)), JsonSerializer.Serialize(Snapshot(row)), afterCutoff);

            await tx.CommitAsync();
            return ChangeResult<BookingDto>.Ok(ToDto(row, afterCutoff));
        }
        catch (RuleViolationException ex)
        {
            violation = ex;
        }

        var conflicts = await FindConflictsAsync(violation, roomId, tutorId, studentId, newStart, newEnd, id);
        return ChangeResult<BookingDto>.Refused(violation.Rule, violation.Message, conflicts);
    }

    public async Task<ChangeResult<CancelledBookingDto>> CancelAsync(string id, CancelBookingRequest req)
    {
        if (!CancelledBy.IsValid(req.CancelledBy))
            return ChangeResult<CancelledBookingDto>.Invalid("cancelledBy must be 'family' or 'centre'.");
        if (string.IsNullOrWhiteSpace(req.Actor)) return ChangeResult<CancelledBookingDto>.Invalid("actor is required.");

        var now = clock.GetUtcNow();
        await using var tx = await uow.BeginAsync();

        var old = await tx.FindForUpdateAsync(id);
        if (old is null) return ChangeResult<CancelledBookingDto>.NotFound();
        if (old.Status != BookingStatus.Booked || old.Legacy)
            return ChangeResult<CancelledBookingDto>.Refused(RuleIds.NotActive, "Only an active, current booking can be cancelled.");
        var start = old.StartsAt;
        if (start <= now) return ChangeResult<CancelledBookingDto>.Refused(RuleIds.Past, "The lesson has already started.");

        // R-CANCEL
        var late = BookingRules.IsLateCancellation(req.CancelledBy!, start, now);
        await tx.MarkCancelledAsync(id, now, req.CancelledBy!, late);
        if (await tx.CountActiveBookingsAsync(old.LessonId) == 0) await tx.CancelLessonAsync(old.LessonId);

        var row = await tx.GetAsync(id);
        var afterCutoff = BookingRules.IsAfterCutoff(now, start);
        var after = Snapshot(row);
        after["cancelledBy"] = req.CancelledBy;
        after["lateCancellation"] = late;
        await tx.InsertChangeAsync(id, ChangeKind.Cancelled, now, req.Actor, req.Reason,
            JsonSerializer.Serialize(Snapshot(old)), JsonSerializer.Serialize(after), afterCutoff);

        await tx.CommitAsync();
        var dto = ToDto(row, afterCutoff);
        return ChangeResult<CancelledBookingDto>.Ok(new CancelledBookingDto(dto.Id, dto.LessonId, dto.StudentId,
            dto.StudentName, dto.TutorId, dto.RoomId, dto.StartsAt, dto.EndsAt, dto.Status, dto.AfterCutoff, late));
    }

    public async Task<List<BookingChangeDto>?> ListChangesAsync(string id)
    {
        await using var tx = await uow.BeginAsync();
        if (!await tx.BookingExistsAsync(id)) return null;
        var rows = await tx.ListChangesAsync(id);
        return rows.Select(r => new BookingChangeDto(r.Kind, r.ChangedAt, r.Actor, r.Reason,
            r.BeforeJson is null ? null : JsonSerializer.Deserialize<JsonElement>(r.BeforeJson),
            JsonSerializer.Deserialize<JsonElement>(r.AfterJson), r.AfterCutoff)).ToList();
    }

    private static BookingDto ToDto(BookingRecord row, bool afterCutoff) =>
        new(row.Id, row.LessonId, row.StudentId, row.StudentName, row.TutorId, row.RoomId,
            row.StartsAt, row.EndsAt, row.Status, afterCutoff);

    private static Dictionary<string, object?> Snapshot(BookingRecord row) => new()
    {
        ["id"] = row.Id,
        ["studentId"] = row.StudentId,
        ["tutorId"] = row.TutorId,
        ["roomId"] = row.RoomId,
        ["startsAt"] = row.StartsAt,
        ["endsAt"] = row.EndsAt,
        ["status"] = row.Status,
    };

    /// <summary>R-PAIR when joining a scheduled lesson in the slot, else R-LOAD and a new lesson.</summary>
    private static async Task<(long? LessonId, ConflictBody? Refusal)> JoinOrCreateLessonAsync(
        IBookingRepository repo, string tutorId, string roomId, DateTimeOffset localStart, DateTimeOffset localEnd)
    {
        if (await repo.FindScheduledLessonForUpdateAsync(tutorId, roomId, localStart, localEnd) is { } existing)
        {
            // R-PAIR
            return await repo.CountActiveBookingsAsync(existing) >= BookingRules.MaxStudentsPerLesson
                ? (null, new ConflictBody(RuleIds.Pair, "This lesson already has 2 students.", []))
                : (existing, null);
        }

        // R-LOAD
        await repo.LockTutorAsync(tutorId);
        var count = await repo.CountScheduledLessonsOnDayAsync(tutorId, DateOnly.FromDateTime(localStart.Date));
        if (count >= BookingRules.MaxLessonsPerTutorDay)
            return (null, new ConflictBody(RuleIds.Load, "The tutor already has 6 lessons that day.", []));

        return (await repo.InsertLessonAsync(tutorId, roomId, localStart, localEnd), null);
    }

    /// <summary>Lists the clashing bookings in a fresh transaction (the failed one is rolled back).</summary>
    private async Task<List<string>> FindConflictsAsync(RuleViolationException violation, string? roomId, string? tutorId,
        long studentId, DateTimeOffset start, DateTimeOffset end, string? exceptBookingId)
    {
        await using var tx = await uow.BeginAsync();
        return await tx.FindConflictingBookingIdsAsync(violation.Clash, roomId, tutorId, studentId, start, end, exceptBookingId);
    }
}
