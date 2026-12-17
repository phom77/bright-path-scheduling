using System.Text.Json;
using BrightPath.Api.Clock;
using Dapper;
using Npgsql;

namespace BrightPath.Api.Bookings;

/// <summary>Booking rules that need the clock or a count (R-PAST, R-OPEN, R-LOAD, R-PAIR); the rest come from constraints.</summary>
public class BookingService(NpgsqlDataSource db, TimeProvider clock)
{
    private static readonly TimeSpan Offset = PinnedTimeProvider.LocalOffset;
    private const int MaxLessonsPerTutorDay = 6;
    private const int MaxBookingsPerLesson = 2;

    private class Row
    {
        public string Id { get; set; } = "";
        public long LessonId { get; set; }
        public long StudentId { get; set; }
        public string StudentName { get; set; } = "";
        public string TutorId { get; set; } = "";
        public string RoomId { get; set; } = "";
        public DateTime StartsAt { get; set; }
        public DateTime EndsAt { get; set; }
        public string Status { get; set; } = "";
        public bool Legacy { get; set; }
        public string? Note { get; set; }
    }

    private const string RowSql =
        "SELECT b.id, b.lesson_id AS lessonid, b.student_id AS studentid, s.name AS studentname, " +
        "l.tutor_id AS tutorid, l.room_id AS roomid, b.starts_at AS startsat, b.ends_at AS endsat, " +
        "b.status, b.legacy, b.note " +
        "FROM booking b JOIN lesson l ON l.id = b.lesson_id JOIN student s ON s.id = b.student_id ";

    private static DateTimeOffset Local(DateTime utc) =>
        new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToOffset(Offset);

    public async Task<List<StudentDto>> ListStudentsAsync()
    {
        await using var conn = await db.OpenConnectionAsync();
        return (await conn.QueryAsync<StudentDto>("SELECT id, name FROM student ORDER BY name, id")).ToList();
    }

    public async Task<List<BookingListItem>> ListByDateAsync(DateOnly date)
    {
        var from = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), Offset).ToUniversalTime();
        await using var conn = await db.OpenConnectionAsync();
        var rows = await conn.QueryAsync<Row>(
            RowSql + "WHERE b.starts_at >= @from AND b.starts_at < @to ORDER BY b.starts_at, b.id",
            new { from, to = from.AddDays(1) });
        return rows.Select(r => new BookingListItem(r.Id, r.LessonId, r.StudentName, r.TutorId, r.RoomId,
            Local(r.StartsAt), Local(r.EndsAt), r.Status, r.Legacy, r.Note)).ToList();
    }

    public async Task<CreateBookingResult> CreateAsync(CreateBookingRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Actor)) return CreateBookingResult.Invalid("actor is required.");
        if (req.DurationMin is not (60 or 90)) return CreateBookingResult.Invalid("durationMin must be 60 or 90.");
        if (string.IsNullOrWhiteSpace(req.TutorId) || string.IsNullOrWhiteSpace(req.RoomId))
            return CreateBookingResult.Invalid("tutorId and roomId are required.");

        var start = req.StartsAt.ToOffset(Offset);
        var end = start.AddMinutes(req.DurationMin);
        var now = clock.GetUtcNow();

        await using var conn = await db.OpenConnectionAsync();
        var known = await conn.QuerySingleAsync<(bool Student, bool Tutor, bool Room)>(
            "SELECT EXISTS (SELECT 1 FROM student WHERE id = @s), EXISTS (SELECT 1 FROM tutor WHERE id = @t), " +
            "EXISTS (SELECT 1 FROM room WHERE id = @r)",
            new { s = req.StudentId, t = req.TutorId, r = req.RoomId });
        if (!known.Student) return CreateBookingResult.Invalid("Unknown studentId.");
        if (!known.Tutor) return CreateBookingResult.Invalid("Unknown tutorId.");
        if (!known.Room) return CreateBookingResult.Invalid("Unknown roomId.");

        // R-PAST
        if (start <= now) return CreateBookingResult.Refused("R-PAST", "The lesson must start in the future.");

        // R-OPEN
        if (!IsOpen(start, req.DurationMin))
            return CreateBookingResult.Refused("R-OPEN", OpenMessage);

        var startUtc = start.ToUniversalTime();
        var endUtc = end.ToUniversalTime();
        string? constraint = null;
        try
        {
            await using var tx = await conn.BeginTransactionAsync();

            var (lessonId, refusal) = await JoinOrCreateLessonAsync(conn, tx, req.TutorId, req.RoomId, start, end);
            if (refusal is not null) return CreateBookingResult.Refused(refusal.Rule, refusal.Message);

            var bookingId = await conn.ExecuteScalarAsync<string>(
                "INSERT INTO booking (lesson_id, starts_at, ends_at, student_id, note) " +
                "VALUES (@l, @s, @e, @st, @note) RETURNING id",
                new { l = lessonId, s = startUtc, e = endUtc, st = req.StudentId, note = req.Note }, tx);

            var row = await conn.QuerySingleAsync<Row>(RowSql + "WHERE b.id = @id", new { id = bookingId }, tx);
            var afterCutoff = Cutoff.IsAfterCutoff(now, start);
            await InsertChangeAsync(conn, tx, bookingId!, "booked", now, req.Actor, null, null, Snapshot(row), afterCutoff);

            await tx.CommitAsync();
            return CreateBookingResult.Created(ToDto(row, afterCutoff));
        }
        catch (PostgresException ex) when (IsRuleConstraint(ex))
        {
            constraint = ex.ConstraintName;
        }

        // The transaction is rolled back; look up what clashed.
        var conflict = await ConflictFromConstraintAsync(conn, constraint, req.RoomId, req.TutorId, req.StudentId,
            startUtc, endUtc, null);
        return CreateBookingResult.Refused(conflict.Rule, conflict.Message, conflict.ConflictsWith);
    }

    public async Task<ChangeResult<BookingDto>> MoveAsync(string id, MoveBookingRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Actor)) return ChangeResult<BookingDto>.Invalid("actor is required.");
        if (req.StartsAt == default) return ChangeResult<BookingDto>.Invalid("startsAt is required.");
        if (req.DurationMin is { } d && d is not (60 or 90))
            return ChangeResult<BookingDto>.Invalid("durationMin must be 60 or 90.");

        var now = clock.GetUtcNow();
        var newStart = req.StartsAt.ToOffset(Offset);

        await using var conn = await db.OpenConnectionAsync();
        string? constraint = null;
        string roomId = "";
        Row? old = null;
        DateTimeOffset newStartUtc = default, newEndUtc = default;
        try
        {
            await using var tx = await conn.BeginTransactionAsync();

            old = await conn.QuerySingleOrDefaultAsync<Row>(
                RowSql + "WHERE b.id = @id FOR UPDATE OF b, l", new { id }, tx);
            if (old is null) return ChangeResult<BookingDto>.NotFound();

            var oldStart = Local(old.StartsAt);
            var duration = req.DurationMin ?? (int)(old.EndsAt - old.StartsAt).TotalMinutes;
            roomId = string.IsNullOrWhiteSpace(req.RoomId) ? old.RoomId : req.RoomId;
            if (!await conn.ExecuteScalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM room WHERE id = @r)", new { r = roomId }, tx))
                return ChangeResult<BookingDto>.Invalid("Unknown roomId.");
            var newEnd = newStart.AddMinutes(duration);
            if (old.Status != "booked" || old.Legacy)
                return ChangeResult<BookingDto>.Refused("NOT-ACTIVE", "Only an active, current booking can be moved.");
            if (oldStart <= now) return ChangeResult<BookingDto>.Refused("R-PAST", "The lesson has already started.");
            if (newStart == oldStart && roomId == old.RoomId && newEnd == Local(old.EndsAt))
                return ChangeResult<BookingDto>.Invalid("The new time and room are the same as the current ones.");
            if (newStart <= now) return ChangeResult<BookingDto>.Refused("R-PAST", "The lesson must start in the future.");
            if (!IsOpen(newStart, duration)) return ChangeResult<BookingDto>.Refused("R-OPEN", OpenMessage);

            newStartUtc = newStart.ToUniversalTime();
            newEndUtc = newEnd.ToUniversalTime();

            // Free the old slot first (so a short shift in the same room does not clash with itself),
            // but only if this booking is the lesson's last active one. The lesson row is never edited in place.
            var active = await conn.ExecuteScalarAsync<int>(
                "SELECT count(*)::int FROM booking WHERE lesson_id = @l AND status <> 'cancelled'",
                new { l = old.LessonId }, tx);
            if (active == 1)
                await conn.ExecuteAsync("UPDATE lesson SET status = 'cancelled' WHERE id = @l", new { l = old.LessonId }, tx);

            var (lessonId, refusal) = await JoinOrCreateLessonAsync(conn, tx, old.TutorId, roomId, newStart, newEnd);
            if (refusal is not null) return ChangeResult<BookingDto>.Refused(refusal.Rule, refusal.Message);

            await conn.ExecuteAsync(
                "UPDATE booking SET lesson_id = @l, starts_at = @s, ends_at = @e WHERE id = @id",
                new { l = lessonId, s = newStartUtc, e = newEndUtc, id }, tx);

            var row = await conn.QuerySingleAsync<Row>(RowSql + "WHERE b.id = @id", new { id }, tx);
            var afterCutoff = Cutoff.IsAfterCutoff(now, oldStart) || Cutoff.IsAfterCutoff(now, newStart);
            await InsertChangeAsync(conn, tx, id, "moved", now, req.Actor, req.Reason, Snapshot(old), Snapshot(row), afterCutoff);

            await tx.CommitAsync();
            return ChangeResult<BookingDto>.Ok(ToDto(row, afterCutoff));
        }
        catch (PostgresException ex) when (IsRuleConstraint(ex))
        {
            constraint = ex.ConstraintName;
        }

        var conflict = await ConflictFromConstraintAsync(conn, constraint, roomId, old!.TutorId, old.StudentId,
            newStartUtc, newEndUtc, id);
        return ChangeResult<BookingDto>.Refused(conflict.Rule, conflict.Message, conflict.ConflictsWith);
    }

    public async Task<ChangeResult<CancelledBookingDto>> CancelAsync(string id, CancelBookingRequest req)
    {
        if (req.CancelledBy is not ("family" or "centre"))
            return ChangeResult<CancelledBookingDto>.Invalid("cancelledBy must be 'family' or 'centre'.");
        if (string.IsNullOrWhiteSpace(req.Actor)) return ChangeResult<CancelledBookingDto>.Invalid("actor is required.");

        var now = clock.GetUtcNow();
        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        var old = await conn.QuerySingleOrDefaultAsync<Row>(
            RowSql + "WHERE b.id = @id FOR UPDATE OF b, l", new { id }, tx);
        if (old is null) return ChangeResult<CancelledBookingDto>.NotFound();
        if (old.Status != "booked" || old.Legacy)
            return ChangeResult<CancelledBookingDto>.Refused("NOT-ACTIVE", "Only an active, current booking can be cancelled.");
        var start = Local(old.StartsAt);
        if (start <= now) return ChangeResult<CancelledBookingDto>.Refused("R-PAST", "The lesson has already started.");

        // R-CANCEL
        var late = req.CancelledBy == "family" && start - now < TimeSpan.FromHours(4);
        await conn.ExecuteAsync(
            "UPDATE booking SET status = 'cancelled', cancelled_at = @now, cancelled_by = @by, late_cancellation = @late " +
            "WHERE id = @id",
            new { now, by = req.CancelledBy, late, id }, tx);
        var remaining = await conn.ExecuteScalarAsync<int>(
            "SELECT count(*)::int FROM booking WHERE lesson_id = @l AND status <> 'cancelled'",
            new { l = old.LessonId }, tx);
        if (remaining == 0)
            await conn.ExecuteAsync("UPDATE lesson SET status = 'cancelled' WHERE id = @l", new { l = old.LessonId }, tx);

        var row = await conn.QuerySingleAsync<Row>(RowSql + "WHERE b.id = @id", new { id }, tx);
        var afterCutoff = Cutoff.IsAfterCutoff(now, start);
        var after = Snapshot(row);
        after["cancelledBy"] = req.CancelledBy;
        after["lateCancellation"] = late;
        await InsertChangeAsync(conn, tx, id, "cancelled", now, req.Actor, req.Reason, Snapshot(old), after, afterCutoff);

        await tx.CommitAsync();
        var dto = ToDto(row, afterCutoff);
        return ChangeResult<CancelledBookingDto>.Ok(new CancelledBookingDto(dto.Id, dto.LessonId, dto.StudentId,
            dto.StudentName, dto.TutorId, dto.RoomId, dto.StartsAt, dto.EndsAt, dto.Status, dto.AfterCutoff, late));
    }

    public async Task<List<BookingChangeDto>?> ListChangesAsync(string id)
    {
        await using var conn = await db.OpenConnectionAsync();
        if (!await conn.ExecuteScalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM booking WHERE id = @id)", new { id }))
            return null;
        var rows = await conn.QueryAsync<(string Kind, DateTime ChangedAt, string Actor, string? Reason,
            string? Before, string After, bool AfterCutoff)>(
            "SELECT kind, changed_at AS changedat, actor, reason, before::text AS before, after::text AS after, " +
            "after_cutoff AS aftercutoff FROM booking_change WHERE booking_id = @id ORDER BY id", new { id });
        return rows.Select(r => new BookingChangeDto(r.Kind, Local(r.ChangedAt), r.Actor, r.Reason,
            r.Before is null ? null : JsonSerializer.Deserialize<JsonElement>(r.Before),
            JsonSerializer.Deserialize<JsonElement>(r.After), r.AfterCutoff)).ToList();
    }

    private const string OpenMessage = "The centre is open Tuesday to Sunday, 09:00 to 21:00.";

    /// <summary>R-OPEN on a local start time.</summary>
    private static bool IsOpen(DateTimeOffset localStart, int durationMin)
    {
        var startMinute = (int)localStart.TimeOfDay.TotalMinutes;
        return localStart.DayOfWeek != DayOfWeek.Monday && startMinute >= 9 * 60 && startMinute + durationMin <= 21 * 60;
    }

    private static bool IsRuleConstraint(PostgresException ex) =>
        ex.SqlState == PostgresErrorCodes.ExclusionViolation
        || (ex.SqlState == PostgresErrorCodes.UniqueViolation && ex.ConstraintName == "booking_lesson_student_key");

    private static BookingDto ToDto(Row row, bool afterCutoff) =>
        new(row.Id, row.LessonId, row.StudentId, row.StudentName, row.TutorId, row.RoomId,
            Local(row.StartsAt), Local(row.EndsAt), row.Status, afterCutoff);

    private static Dictionary<string, object?> Snapshot(Row row) => new()
    {
        ["id"] = row.Id,
        ["studentId"] = row.StudentId,
        ["tutorId"] = row.TutorId,
        ["roomId"] = row.RoomId,
        ["startsAt"] = Local(row.StartsAt),
        ["endsAt"] = Local(row.EndsAt),
        ["status"] = row.Status,
    };

    private static Task InsertChangeAsync(NpgsqlConnection conn, NpgsqlTransaction tx, string bookingId, string kind,
        DateTimeOffset now, string actor, string? reason, object? before, object after, bool afterCutoff) =>
        conn.ExecuteAsync(
            "INSERT INTO booking_change (booking_id, kind, changed_at, actor, reason, before, after, after_cutoff) " +
            "VALUES (@id, @kind, @now, @actor, @reason, @before::jsonb, @after::jsonb, @cutoff)",
            new
            {
                id = bookingId,
                kind,
                now,
                actor,
                reason,
                before = before is null ? null : JsonSerializer.Serialize(before),
                after = JsonSerializer.Serialize(after),
                cutoff = afterCutoff,
            }, tx);

    /// <summary>R-PAIR when joining a scheduled lesson in the slot, else R-LOAD and a new lesson.</summary>
    private static async Task<(long? LessonId, ConflictBody? Refusal)> JoinOrCreateLessonAsync(
        NpgsqlConnection conn, NpgsqlTransaction tx, string tutorId, string roomId,
        DateTimeOffset localStart, DateTimeOffset localEnd)
    {
        var startUtc = localStart.ToUniversalTime();
        var endUtc = localEnd.ToUniversalTime();
        var lessonId = await conn.QuerySingleOrDefaultAsync<long?>(
            "SELECT id FROM lesson WHERE tutor_id = @t AND room_id = @r AND starts_at = @s AND ends_at = @e " +
            "AND status = 'scheduled' AND NOT legacy FOR UPDATE",
            new { t = tutorId, r = roomId, s = startUtc, e = endUtc }, tx);

        if (lessonId is { } existing)
        {
            // R-PAIR
            var active = await conn.ExecuteScalarAsync<int>(
                "SELECT count(*)::int FROM booking WHERE lesson_id = @l AND status <> 'cancelled'",
                new { l = existing }, tx);
            return active >= MaxBookingsPerLesson
                ? (null, new ConflictBody("R-PAIR", "This lesson already has 2 students.", []))
                : (existing, null);
        }

        // R-LOAD
        await conn.ExecuteAsync("SELECT id FROM tutor WHERE id = @t FOR UPDATE", new { t = tutorId }, tx);
        var dayStart = new DateTimeOffset(localStart.Date, Offset).ToUniversalTime();
        var count = await conn.ExecuteScalarAsync<int>(
            "SELECT count(*)::int FROM lesson WHERE tutor_id = @t AND status = 'scheduled' " +
            "AND starts_at >= @from AND starts_at < @to",
            new { t = tutorId, from = dayStart, to = dayStart.AddDays(1) }, tx);
        if (count >= MaxLessonsPerTutorDay)
            return (null, new ConflictBody("R-LOAD", "The tutor already has 6 lessons that day.", []));

        lessonId = await conn.ExecuteScalarAsync<long>(
            "INSERT INTO lesson (tutor_id, room_id, starts_at, ends_at) VALUES (@t, @r, @s, @e) RETURNING id",
            new { t = tutorId, r = roomId, s = startUtc, e = endUtc }, tx);
        return (lessonId, null);
    }

    /// <summary>Maps a violated constraint to R-ROOM / R-STUDENT and lists the clashing bookings (after rollback).</summary>
    private static async Task<ConflictBody> ConflictFromConstraintAsync(NpgsqlConnection conn, string? constraint,
        string? roomId, string? tutorId, long studentId, DateTimeOffset startUtc, DateTimeOffset endUtc, string? selfId)
    {
        var (rule, message, sql) = constraint switch
        {
            "lesson_room_no_overlap" => ("R-ROOM", "The room is already in use at that time.",
                "l.room_id = @room"),
            "lesson_tutor_no_overlap" => ("R-ROOM", "The tutor is already teaching at that time.",
                "l.tutor_id = @tutor"),
            _ => ("R-STUDENT", "The student already has a lesson at that time.",
                "b.student_id = @student"),
        };
        var conflicts = await conn.QueryAsync<string>(
            "SELECT b.id FROM booking b JOIN lesson l ON l.id = b.lesson_id " +
            "WHERE b.status <> 'cancelled' AND NOT b.legacy AND l.status = 'scheduled' AND " + sql +
            " AND (@self::text IS NULL OR b.id <> @self) AND b.starts_at < @e AND b.ends_at > @s ORDER BY b.id",
            new { room = roomId, tutor = tutorId, student = studentId, s = startUtc, e = endUtc, self = selfId });
        return new ConflictBody(rule, message, conflicts.ToList());
    }
}
