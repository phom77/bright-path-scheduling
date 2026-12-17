using BrightPath.Application.Seed;
using BrightPath.Infrastructure.Persistence;
using BrightPath.Infrastructure.Seed;
using Dapper;
using Npgsql;

namespace BrightPath.Api.Tests.Seed;

/// <summary>Criterion 4: the export loads with the expected counts, issues and next booking id.</summary>
public class SeedLoaderTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-03-05T17:00:00+07:00");

    private NpgsqlDataSource _db = null!;
    private SeedReport _report = null!;

    public async Task InitializeAsync()
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__TestDb")
            ?? throw new InvalidOperationException("ConnectionStrings__TestDb is not set; run tests with `make test`.");
        _db = NpgsqlDataSource.Create(cs);
        await new DatabaseInitializer(_db).ResetAsync();
        var path = Environment.GetEnvironmentVariable("Seed__Path") ?? "/src/data/seed";
        _report = await new SeedImporter(new CsvExportSource(path), new PostgresSeedWriter(_db)).LoadAsync(Now);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private async Task<List<T>> Query<T>(string sql, object? args = null)
    {
        await using var conn = await _db.OpenConnectionAsync();
        return (await conn.QueryAsync<T>(sql, args)).ToList();
    }

    [Fact]
    public void Report_counts_rows_loaded_and_queued()
    {
        Assert.Equal(34, _report.RowsIn);
        Assert.Equal(32, _report.Loaded);
        Assert.Equal(2, _report.Queued);
        Assert.StartsWith("34 rows in = 32 loaded + 2 queued for a decision", _report.ToText());
    }

    [Fact]
    public async Task R_ROOM_clash_L033_L034_is_queued_and_not_loaded()
    {
        Assert.Empty(await Query<string>("SELECT id FROM booking WHERE id IN ('L033','L034')"));
        var issues = await Query<(string RowId, string Rule, bool Loaded)>(
            "SELECT row_id, rule, loaded FROM import_issue WHERE row_id IN ('L033','L034') ORDER BY row_id");
        Assert.Equal([("L033", "R-ROOM", false), ("L034", "R-ROOM", false)], issues);
        Assert.Equal(32, (await Query<int>("SELECT count(*)::int FROM booking")).Single());
    }

    [Fact]
    public async Task R_STUDENT_overlap_L007_L008_is_loaded_as_legacy()
    {
        var rows = await Query<(string Id, bool Legacy)>("SELECT id, legacy FROM booking WHERE id IN ('L007','L008') ORDER BY id");
        Assert.Equal([("L007", true), ("L008", true)], rows);
    }

    [Fact]
    public async Task Issues_are_exactly_the_expected_set()
    {
        var issues = await Query<(string RowId, string Rule, bool Loaded)>(
            "SELECT row_id, rule, loaded FROM import_issue ORDER BY row_id, rule");
        Assert.Equal(
            [
                ("L007", "R-STUDENT", true),
                ("L008", "R-STUDENT", true),
                ("L027", "R-LOAD", true),
                ("L027", "R-OPEN", true),
                ("L032", "R-OPEN", true),
                ("L033", "R-ROOM", false),
                ("L034", "R-ROOM", false),
            ],
            issues);
        Assert.Equal(issues.Count, _report.Issues.Count);
        Assert.Equal(7 + 1, _report.ToText().Split('\n').Length);
    }

    [Fact]
    public async Task Exam_pair_L009_L010_shares_one_lesson()
    {
        var lessons = await Query<long>("SELECT DISTINCT lesson_id FROM booking WHERE id IN ('L009','L010')");
        Assert.Single(lessons);
    }

    [Fact]
    public async Task Legacy_flag_follows_the_pinned_now_and_cancelled_rows_keep_their_data()
    {
        var l17 = (await Query<(string Status, bool Legacy, string? By, bool CancelledAtSet)>(
            "SELECT status, legacy, cancelled_by, cancelled_at IS NOT NULL FROM booking WHERE id = 'L017'")).Single();
        Assert.Equal(("cancelled", true, null, true), l17);
        var l18 = await Query<bool>("SELECT legacy FROM booking WHERE id = 'L018'");
        Assert.False(l18.Single());
        var lesson = await Query<string>("SELECT l.status FROM booking b JOIN lesson l ON l.id = b.lesson_id WHERE b.id = 'L017'");
        Assert.Equal("cancelled", lesson.Single());
    }

    [Fact]
    public async Task Next_booking_id_is_L035()
    {
        var student = (await Query<long>("SELECT id FROM student ORDER BY id LIMIT 1")).Single();
        var lesson = (await Query<long>(
            "INSERT INTO lesson (tutor_id, room_id, starts_at, ends_at) " +
            "VALUES ('T2', 'R5', '2026-03-12T09:00+07', '2026-03-12T10:00+07') RETURNING id")).Single();
        var id = await Query<string>(
            "INSERT INTO booking (lesson_id, starts_at, ends_at, student_id) " +
            "SELECT id, starts_at, ends_at, @student FROM lesson WHERE id = @lesson RETURNING id",
            new { student, lesson });
        Assert.Equal("L035", id.Single());
    }
}
