using BrightPath.Application.Abstractions;
using BrightPath.Application.Seed;
using Dapper;
using Npgsql;

namespace BrightPath.Infrastructure.Seed;

public class PostgresSeedWriter(NpgsqlDataSource db) : ISeedWriter
{
    public async Task WriteAsync(SeedPlan plan)
    {
        await using var conn = await db.OpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        foreach (var t in plan.Tutors)
            await conn.ExecuteAsync("INSERT INTO tutor (id, name, subject) VALUES (@Id, @Name, @Subject)", t, tx);

        var studentIds = new Dictionary<string, long>();
        foreach (var name in plan.Students)
            studentIds[name] = await conn.ExecuteScalarAsync<long>(
                "INSERT INTO student (name) VALUES (@name) RETURNING id", new { name }, tx);

        foreach (var lesson in plan.Lessons)
        {
            var key = lesson.Key;
            var lessonId = await conn.ExecuteScalarAsync<long>(
                "INSERT INTO lesson (tutor_id, room_id, starts_at, ends_at, status, legacy) " +
                "VALUES (@Tutor, @Room, @Start, @End, @status, @legacy) RETURNING id",
                new
                {
                    key.Tutor,
                    key.Room,
                    Start = key.Start.ToUniversalTime(),
                    End = key.End.ToUniversalTime(),
                    status = lesson.Status,
                    legacy = lesson.Legacy,
                }, tx);
            foreach (var r in lesson.Rows)
                await conn.ExecuteAsync(
                    "INSERT INTO booking (id, lesson_id, starts_at, ends_at, student_id, status, cancelled_at, note, legacy) " +
                    "VALUES (@Id, @lessonId, @Start, @End, @studentId, @Status, @CancelledAt, @Note, @legacy)",
                    new
                    {
                        r.Id,
                        lessonId,
                        Start = r.Start.ToUniversalTime(),
                        End = r.End.ToUniversalTime(),
                        studentId = studentIds[r.Student],
                        r.Status,
                        CancelledAt = r.CancelledAt?.ToUniversalTime(),
                        r.Note,
                        legacy = lesson.Legacy,
                    }, tx);
        }

        foreach (var i in plan.Issues)
            await conn.ExecuteAsync(
                "INSERT INTO import_issue (row_id, rule, detail, loaded) VALUES (@RowId, @Rule, @Detail, @Loaded)", i, tx);

        await conn.ExecuteAsync("SELECT setval('booking_number', @highest)", new { highest = plan.HighestBookingNumber }, tx);

        await tx.CommitAsync();
    }
}
