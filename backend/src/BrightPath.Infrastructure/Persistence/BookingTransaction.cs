using BrightPath.Application.Abstractions;
using BrightPath.Application.Bookings;
using BrightPath.Domain;
using Dapper;
using Npgsql;

namespace BrightPath.Infrastructure.Persistence;

/// <summary>The booking repository over one open connection and transaction (Dapper).</summary>
internal sealed class BookingTransaction(NpgsqlConnection conn, NpgsqlTransaction tx) : IBookingTransaction
{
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
        new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)).ToOffset(LocalTime.Offset);

    private static BookingRecord ToRecord(Row r) => new(r.Id, r.LessonId, r.StudentId, r.StudentName, r.TutorId,
        r.RoomId, Local(r.StartsAt), Local(r.EndsAt), r.Status, r.Legacy, r.Note);

    public Task CommitAsync() => tx.CommitAsync();

    public async ValueTask DisposeAsync()
    {
        await tx.DisposeAsync();
        await conn.DisposeAsync();
    }

    public async Task<(bool Student, bool Tutor, bool Room)> ExistAsync(long studentId, string tutorId, string roomId) =>
        await conn.QuerySingleAsync<(bool Student, bool Tutor, bool Room)>(
            "SELECT EXISTS (SELECT 1 FROM student WHERE id = @s), EXISTS (SELECT 1 FROM tutor WHERE id = @t), " +
            "EXISTS (SELECT 1 FROM room WHERE id = @r)",
            new { s = studentId, t = tutorId, r = roomId }, tx);

    public Task<bool> RoomExistsAsync(string roomId) =>
        conn.ExecuteScalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM room WHERE id = @r)", new { r = roomId }, tx);

    public Task<bool> BookingExistsAsync(string id) =>
        conn.ExecuteScalarAsync<bool>("SELECT EXISTS (SELECT 1 FROM booking WHERE id = @id)", new { id }, tx);

    public async Task<BookingRecord> GetAsync(string id) =>
        ToRecord(await conn.QuerySingleAsync<Row>(RowSql + "WHERE b.id = @id", new { id }, tx));

    public async Task<BookingRecord?> FindForUpdateAsync(string id)
    {
        var row = await conn.QuerySingleOrDefaultAsync<Row>(RowSql + "WHERE b.id = @id FOR UPDATE OF b, l", new { id }, tx);
        return row is null ? null : ToRecord(row);
    }

    public async Task<List<BookingRecord>> ListByDateAsync(DateTimeOffset from, DateTimeOffset to)
    {
        var rows = await conn.QueryAsync<Row>(
            RowSql + "WHERE b.starts_at >= @from AND b.starts_at < @to ORDER BY b.starts_at, b.id",
            new { from = from.ToUniversalTime(), to = to.ToUniversalTime() }, tx);
        return rows.Select(ToRecord).ToList();
    }

    public async Task<List<ChangeRecord>> ListChangesAsync(string bookingId)
    {
        var rows = await conn.QueryAsync<(string Kind, DateTime ChangedAt, string Actor, string? Reason,
            string? Before, string After, bool AfterCutoff)>(
            "SELECT kind, changed_at AS changedat, actor, reason, before::text AS before, after::text AS after, " +
            "after_cutoff AS aftercutoff FROM booking_change WHERE booking_id = @id ORDER BY id",
            new { id = bookingId }, tx);
        return rows.Select(r => new ChangeRecord(r.Kind, Local(r.ChangedAt), r.Actor, r.Reason, r.Before, r.After, r.AfterCutoff))
            .ToList();
    }

    public Task<long?> FindScheduledLessonForUpdateAsync(string tutorId, string roomId, DateTimeOffset start, DateTimeOffset end) =>
        conn.QuerySingleOrDefaultAsync<long?>(
            "SELECT id FROM lesson WHERE tutor_id = @t AND room_id = @r AND starts_at = @s AND ends_at = @e " +
            "AND status = 'scheduled' AND NOT legacy FOR UPDATE",
            new { t = tutorId, r = roomId, s = start.ToUniversalTime(), e = end.ToUniversalTime() }, tx);

    public Task<int> CountActiveBookingsAsync(long lessonId) =>
        conn.ExecuteScalarAsync<int>(
            "SELECT count(*)::int FROM booking WHERE lesson_id = @l AND status <> 'cancelled'", new { l = lessonId }, tx);

    public Task LockTutorAsync(string tutorId) =>
        conn.ExecuteAsync("SELECT id FROM tutor WHERE id = @t FOR UPDATE", new { t = tutorId }, tx);

    public Task<int> CountScheduledLessonsOnDayAsync(string tutorId, DateOnly localDay)
    {
        var dayStart = new DateTimeOffset(localDay.ToDateTime(TimeOnly.MinValue), LocalTime.Offset).ToUniversalTime();
        return conn.ExecuteScalarAsync<int>(
            "SELECT count(*)::int FROM lesson WHERE tutor_id = @t AND status = 'scheduled' " +
            "AND starts_at >= @from AND starts_at < @to",
            new { t = tutorId, from = dayStart, to = dayStart.AddDays(1) }, tx);
    }

    public Task<long> InsertLessonAsync(string tutorId, string roomId, DateTimeOffset start, DateTimeOffset end) =>
        Guard(() => conn.ExecuteScalarAsync<long>(
            "INSERT INTO lesson (tutor_id, room_id, starts_at, ends_at) VALUES (@t, @r, @s, @e) RETURNING id",
            new { t = tutorId, r = roomId, s = start.ToUniversalTime(), e = end.ToUniversalTime() }, tx));

    public Task CancelLessonAsync(long lessonId) =>
        conn.ExecuteAsync("UPDATE lesson SET status = 'cancelled' WHERE id = @l", new { l = lessonId }, tx);

    public Task<string> InsertBookingAsync(long lessonId, DateTimeOffset start, DateTimeOffset end, long studentId, string? note) =>
        Guard(async () => (await conn.ExecuteScalarAsync<string>(
            "INSERT INTO booking (lesson_id, starts_at, ends_at, student_id, note) " +
            "VALUES (@l, @s, @e, @st, @note) RETURNING id",
            new { l = lessonId, s = start.ToUniversalTime(), e = end.ToUniversalTime(), st = studentId, note }, tx))!);

    public Task MoveBookingAsync(string id, long lessonId, DateTimeOffset start, DateTimeOffset end) =>
        Guard(() => conn.ExecuteAsync(
            "UPDATE booking SET lesson_id = @l, starts_at = @s, ends_at = @e WHERE id = @id",
            new { l = lessonId, s = start.ToUniversalTime(), e = end.ToUniversalTime(), id }, tx));

    public Task MarkCancelledAsync(string id, DateTimeOffset at, string cancelledBy, bool late) =>
        conn.ExecuteAsync(
            "UPDATE booking SET status = 'cancelled', cancelled_at = @now, cancelled_by = @by, late_cancellation = @late " +
            "WHERE id = @id",
            new { now = at.ToUniversalTime(), by = cancelledBy, late, id }, tx);

    public Task InsertChangeAsync(string bookingId, string kind, DateTimeOffset at, string actor, string? reason,
        string? beforeJson, string afterJson, bool afterCutoff) =>
        conn.ExecuteAsync(
            "INSERT INTO booking_change (booking_id, kind, changed_at, actor, reason, before, after, after_cutoff) " +
            "VALUES (@id, @kind, @now, @actor, @reason, @before::jsonb, @after::jsonb, @cutoff)",
            new
            {
                id = bookingId,
                kind,
                now = at.ToUniversalTime(),
                actor,
                reason,
                before = beforeJson,
                after = afterJson,
                cutoff = afterCutoff,
            }, tx);

    public async Task<List<string>> FindConflictingBookingIdsAsync(ClashKind clash, string? roomId, string? tutorId,
        long studentId, DateTimeOffset start, DateTimeOffset end, string? exceptBookingId)
    {
        var filter = clash switch
        {
            ClashKind.Room => "l.room_id = @room",
            ClashKind.Tutor => "l.tutor_id = @tutor",
            _ => "b.student_id = @student",
        };
        var ids = await conn.QueryAsync<string>(
            "SELECT b.id FROM booking b JOIN lesson l ON l.id = b.lesson_id " +
            "WHERE b.status <> 'cancelled' AND NOT b.legacy AND l.status = 'scheduled' AND " + filter +
            " AND (@self::text IS NULL OR b.id <> @self) AND b.starts_at < @e AND b.ends_at > @s ORDER BY b.id",
            new { room = roomId, tutor = tutorId, student = studentId, s = start.ToUniversalTime(), e = end.ToUniversalTime(), self = exceptBookingId },
            tx);
        return ids.ToList();
    }

    /// <summary>Turns the schema's R-ROOM / R-STUDENT constraint errors into a <see cref="RuleViolationException"/>.</summary>
    private static async Task<T> Guard<T>(Func<Task<T>> write)
    {
        try
        {
            return await write();
        }
        catch (PostgresException ex) when (ConstraintRules.IsRuleViolation(ex))
        {
            throw ConstraintRules.ToViolation(ex);
        }
    }
}
