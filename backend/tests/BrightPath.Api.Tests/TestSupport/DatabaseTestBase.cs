using BrightPath.Infrastructure.Persistence;
using Dapper;
using Npgsql;

namespace BrightPath.Api.Tests.TestSupport;

/// <summary>Resets the test database to a fresh schema before each test.</summary>
public abstract class DatabaseTestBase : IAsyncLifetime
{
    private NpgsqlDataSource _db = null!;

    protected NpgsqlConnection Conn { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__TestDb")
            ?? throw new InvalidOperationException("ConnectionStrings__TestDb is not set; run tests with `make test`.");
        _db = NpgsqlDataSource.Create(cs);
        await new DatabaseInitializer(_db).ResetAsync();
        Conn = await _db.OpenConnectionAsync();
        await Conn.ExecuteAsync("INSERT INTO tutor (id, name, subject) VALUES ('T1','Tutor One','Maths'), ('T2','Tutor Two','English')");
        await Conn.ExecuteAsync("INSERT INTO student (name) VALUES ('Student A'), ('Student B')");
    }

    public async Task DisposeAsync()
    {
        await Conn.DisposeAsync();
        await _db.DisposeAsync();
    }

    protected static string At(int hour, int minute = 0) => $"2026-03-10T{hour:00}:{minute:00}:00+07:00";

    protected Task<long> InsertLesson(string tutor, string room, string start, string end,
        string status = "scheduled", bool legacy = false) =>
        Conn.ExecuteScalarAsync<long>(
            "INSERT INTO lesson (tutor_id, room_id, starts_at, ends_at, status, legacy) " +
            "VALUES (@tutor, @room, @start::timestamptz, @end::timestamptz, @status, @legacy) RETURNING id",
            new { tutor, room, start, end, status, legacy });

    protected Task<string> InsertBooking(long lessonId, long studentId, bool legacy = false) =>
        Conn.ExecuteScalarAsync<string>(
            "INSERT INTO booking (lesson_id, starts_at, ends_at, student_id, legacy) " +
            "SELECT id, starts_at, ends_at, @studentId, @legacy FROM lesson WHERE id = @lessonId RETURNING id",
            new { lessonId, studentId, legacy })!;

    protected static async Task<PostgresException> Rejects(Task action) =>
        await Assert.ThrowsAsync<PostgresException>(() => action);
}
