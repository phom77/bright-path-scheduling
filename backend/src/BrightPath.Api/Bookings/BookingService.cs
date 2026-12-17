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
        var startMinute = (int)start.TimeOfDay.TotalMinutes;
        if (start.DayOfWeek == DayOfWeek.Monday || startMinute < 9 * 60 || startMinute + req.DurationMin > 21 * 60)
            return CreateBookingResult.Refused("R-OPEN", "The centre is open Tuesday to Sunday, 09:00 to 21:00.");

        var startUtc = start.ToUniversalTime();
        var endUtc = end.ToUniversalTime();
        string? constraint = null;
        try
        {
            await using var tx = await conn.BeginTransactionAsync();

            var lessonId = await conn.QuerySingleOrDefaultAsync<long?>(
                "SELECT id FROM lesson WHERE tutor_id = @t AND room_id = @r AND starts_at = @s AND ends_at = @e " +
                "AND status = 'scheduled' AND NOT legacy FOR UPDATE",
                new { t = req.TutorId, r = req.RoomId, s = startUtc, e = endUtc }, tx);

            if (lessonId is { } existing)
            {
                // R-PAIR
                var active = await conn.ExecuteScalarAsync<int>(
                    "SELECT count(*)::int FROM booking WHERE lesson_id = @l AND status <> 'cancelled'",
                    new { l = existing }, tx);
                if (active >= MaxBookingsPerLesson)
                    return CreateBookingResult.Refused("R-PAIR", "This lesson already has 2 students.");
            }
            else
            {
                // R-LOAD
                await conn.ExecuteAsync("SELECT id FROM tutor WHERE id = @t FOR UPDATE", new { t = req.TutorId }, tx);
                var dayStart = new DateTimeOffset(start.Date, Offset).ToUniversalTime();
                var count = await conn.ExecuteScalarAsync<int>(
                    "SELECT count(*)::int FROM lesson WHERE tutor_id = @t AND status = 'scheduled' " +
                    "AND starts_at >= @from AND starts_at < @to",
                    new { t = req.TutorId, from = dayStart, to = dayStart.AddDays(1) }, tx);
                if (count >= MaxLessonsPerTutorDay)
                    return CreateBookingResult.Refused("R-LOAD", "The tutor already has 6 lessons that day.");

                lessonId = await conn.ExecuteScalarAsync<long>(
                    "INSERT INTO lesson (tutor_id, room_id, starts_at, ends_at) VALUES (@t, @r, @s, @e) RETURNING id",
                    new { t = req.TutorId, r = req.RoomId, s = startUtc, e = endUtc }, tx);
            }

            var bookingId = await conn.ExecuteScalarAsync<string>(
                "INSERT INTO booking (lesson_id, starts_at, ends_at, student_id, note) " +
                "VALUES (@l, @s, @e, @st, @note) RETURNING id",
                new { l = lessonId, s = startUtc, e = endUtc, st = req.StudentId, note = req.Note }, tx);

            var row = await conn.QuerySingleAsync<Row>(RowSql + "WHERE b.id = @id", new { id = bookingId }, tx);
            var afterCutoff = Cutoff.IsAfterCutoff(now, start);
            var snapshot = JsonSerializer.Serialize(new
            {
                id = row.Id,
                studentId = row.StudentId,
                tutorId = row.TutorId,
                roomId = row.RoomId,
                startsAt = Local(row.StartsAt),
                endsAt = Local(row.EndsAt),
                status = row.Status,
            });
            await conn.ExecuteAsync(
                "INSERT INTO booking_change (booking_id, kind, changed_at, actor, before, after, after_cutoff) " +
                "VALUES (@id, 'booked', @now, @actor, NULL, @after::jsonb, @cutoff)",
                new { id = bookingId, now, actor = req.Actor, after = snapshot, cutoff = afterCutoff }, tx);

            await tx.CommitAsync();
            return CreateBookingResult.Created(new BookingDto(row.Id, row.LessonId, row.StudentId, row.StudentName,
                row.TutorId, row.RoomId, Local(row.StartsAt), Local(row.EndsAt), row.Status, afterCutoff));
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ExclusionViolation
            || (ex.SqlState == PostgresErrorCodes.UniqueViolation && ex.ConstraintName == "booking_lesson_student_key"))
        {
            constraint = ex.ConstraintName;
        }

        // The transaction is rolled back; look up what clashed.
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
            " AND b.starts_at < @e AND b.ends_at > @s ORDER BY b.id",
            new { room = req.RoomId, tutor = req.TutorId, student = req.StudentId, s = startUtc, e = endUtc });
        return CreateBookingResult.Refused(rule, message, conflicts.ToList());
    }
}
