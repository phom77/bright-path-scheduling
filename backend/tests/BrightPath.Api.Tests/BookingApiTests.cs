using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BrightPath.Api.Bookings;
using BrightPath.Api.Database;
using BrightPath.Api.Seed;
using Dapper;
using Npgsql;

namespace BrightPath.Api.Tests;

/// <summary>Criteria 5-8 through the HTTP API, on the real export loaded at the pinned now.</summary>
public class BookingApiTests : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-03-05T17:00:00+07:00");

    private readonly ApiFactory _factory;
    private NpgsqlDataSource _db = null!;
    private HttpClient _client = null!;
    private Dictionary<string, long> _students = null!;

    public BookingApiTests(ApiFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__TestDb")
            ?? throw new InvalidOperationException("ConnectionStrings__TestDb is not set; run tests with `make test`.");
        _db = NpgsqlDataSource.Create(cs);
        await new DatabaseInitializer(_db).ResetAsync();
        await new SeedLoader(_db).LoadAsync(Environment.GetEnvironmentVariable("Seed__Path") ?? "/src/data/seed", Now);
        // The DB is already seeded, so the app's startup seeding is skipped.
        _client = _factory.CreateClient();
        var students = await _client.GetFromJsonAsync<List<StudentDto>>("/students");
        _students = students!.ToDictionary(s => s.Name, s => s.Id);
    }

    public async Task DisposeAsync() => await _db.DisposeAsync();

    private async Task<T> Scalar<T>(string sql, object? args = null)
    {
        await using var conn = await _db.OpenConnectionAsync();
        return await conn.ExecuteScalarAsync<T>(sql, args) ?? throw new InvalidOperationException("no row");
    }

    private Task<HttpResponseMessage> Book(string student, string tutor, string room, string startsAt,
        int duration = 60, string? actor = "front desk") =>
        _client.PostAsJsonAsync("/bookings", new
        {
            studentId = _students[student],
            tutorId = tutor,
            roomId = room,
            startsAt,
            durationMin = duration,
            actor,
        });

    private static async Task<JsonElement> Json(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<JsonElement>());

    private async Task<(int Bookings, int Lessons, int Changes)> Counts() =>
        (await Scalar<int>("SELECT count(*)::int FROM booking"),
         await Scalar<int>("SELECT count(*)::int FROM lesson"),
         await Scalar<int>("SELECT count(*)::int FROM booking_change"));

    private static async Task<JsonElement> AssertRefused(HttpResponseMessage r, string rule)
    {
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        var body = await Json(r);
        Assert.Equal(rule, body.GetProperty("rule").GetString());
        return body;
    }

    [Fact]
    public async Task Students_are_listed_by_name()
    {
        var list = await _client.GetFromJsonAsync<List<StudentDto>>("/students");
        Assert.Equal(list!.Select(s => s.Name).Order(StringComparer.Ordinal), list!.Select(s => s.Name));
        Assert.Contains(list!, s => s.Name == "Le Minh Chau");
    }

    [Fact]
    public async Task Booking_on_a_free_slot_returns_201_L035_and_records_a_change()
    {
        var r = await Book("Do Van Kien", "T2", "R4", "2026-03-07T13:00:00+07:00");

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.Equal("/bookings/L035", r.Headers.Location!.OriginalString);
        var body = await Json(r);
        Assert.Equal("L035", body.GetProperty("id").GetString());
        Assert.Equal("2026-03-07T13:00:00+07:00", body.GetProperty("startsAt").GetString());
        Assert.Equal("2026-03-07T14:00:00+07:00", body.GetProperty("endsAt").GetString());
        Assert.Equal("booked", await Scalar<string>("SELECT kind FROM booking_change WHERE booking_id = 'L035'"));
        Assert.Equal("front desk", await Scalar<string>("SELECT actor FROM booking_change WHERE booking_id = 'L035'"));
        Assert.False(await Scalar<bool>("SELECT after_cutoff FROM booking_change WHERE booking_id = 'L035'"));
        var day = await _client.GetFromJsonAsync<List<JsonElement>>("/bookings?date=2026-03-07");
        Assert.Contains(day!, b => b.GetProperty("id").GetString() == "L035");
    }

    [Fact]
    public async Task R_CUTOFF_booking_for_Fri_6_Mar_is_after_cutoff()
    {
        var r = await Book("Do Van Kien", "T2", "R4", "2026-03-06T11:00:00+07:00");

        Assert.Equal(HttpStatusCode.Created, r.StatusCode);
        Assert.True((await Json(r)).GetProperty("afterCutoff").GetBoolean());
        Assert.True(await Scalar<bool>("SELECT after_cutoff FROM booking_change WHERE booking_id = 'L035'"));
    }

    [Fact]
    public async Task R_LOAD_seventh_lesson_for_T1_on_Fri_6_Mar_is_refused_but_T2_is_allowed()
    {
        var before = await Counts();

        await AssertRefused(await Book("Vu Ha My", "T1", "R4", "2026-03-06T14:30:00+07:00"), "R-LOAD");
        Assert.Equal(before, await Counts());

        var control = await Book("Vu Ha My", "T2", "R4", "2026-03-06T11:00:00+07:00");
        Assert.Equal(HttpStatusCode.Created, control.StatusCode);
    }

    [Fact]
    public async Task R_STUDENT_Le_Minh_Chau_cannot_be_in_two_places_and_nothing_is_written()
    {
        var before = await Counts();

        var body = await AssertRefused(await Book("Le Minh Chau", "T3", "R4", "2026-03-06T09:00:00+07:00"), "R-STUDENT");

        Assert.Equal(["L019"], body.GetProperty("conflictsWith").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(before, await Counts());
    }

    [Fact]
    public async Task R_ROOM_room_used_by_another_tutor_is_refused_with_the_occupying_booking()
    {
        var before = await Counts();

        var body = await AssertRefused(await Book("Tran Bao Long", "T3", "R1", "2026-03-06T09:00:00+07:00"), "R-ROOM");

        Assert.Equal(["L018"], body.GetProperty("conflictsWith").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(before, await Counts());
    }

    [Fact]
    public async Task R_PAIR_second_student_joins_the_lesson_and_a_third_is_refused()
    {
        const string slot = "2026-03-07T17:00:00+07:00";
        var a = await Json(await Book("Do Van Kien", "T2", "R5", slot));
        var b = await Json(await Book("Tran Bao Long", "T2", "R5", slot));

        Assert.Equal(a.GetProperty("lessonId").GetInt64(), b.GetProperty("lessonId").GetInt64());
        await AssertRefused(await Book("Vu Ha My", "T2", "R5", slot), "R-PAIR");
        Assert.Equal(1, await Scalar<int>("SELECT count(*)::int FROM lesson WHERE starts_at = @s::timestamptz AND tutor_id = 'T2'",
            new { s = slot }));
    }

    [Theory]
    [InlineData("2026-03-09T11:00:00+07:00", 60)] // Monday
    [InlineData("2026-03-07T20:30:00+07:00", 90)] // ends 22:00
    [InlineData("2026-03-07T08:30:00+07:00", 60)] // opens 09:00
    public async Task R_OPEN_outside_opening_hours_is_refused(string startsAt, int duration)
    {
        await AssertRefused(await Book("Do Van Kien", "T2", "R4", startsAt, duration), "R-OPEN");
    }

    [Fact]
    public async Task R_PAST_start_before_now_is_refused()
    {
        await AssertRefused(await Book("Do Van Kien", "T2", "R4", "2026-03-05T10:00:00+07:00"), "R-PAST");
    }

    [Fact]
    public async Task Malformed_input_returns_400()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await Book("Do Van Kien", "T2", "R4", "2026-03-07T13:00:00+07:00", actor: " ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Book("Do Van Kien", "T2", "R4", "2026-03-07T13:00:00+07:00", 45)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Book("Do Van Kien", "T9", "R4", "2026-03-07T13:00:00+07:00")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Book("Do Van Kien", "T2", "R9", "2026-03-07T13:00:00+07:00")).StatusCode);
        var unknownStudent = await _client.PostAsJsonAsync("/bookings", new
        {
            studentId = 999999,
            tutorId = "T2",
            roomId = "R4",
            startsAt = "2026-03-07T13:00:00+07:00",
            durationMin = 60,
            actor = "x",
        });
        Assert.Equal(HttpStatusCode.BadRequest, unknownStudent.StatusCode);
    }

    [Fact]
    public async Task Bookings_for_a_date_are_ordered_and_include_legacy_and_cancelled()
    {
        var list = await _client.GetFromJsonAsync<List<BookingListItem>>("/bookings?date=2026-03-05");

        Assert.Equal(["L013", "L014", "L015", "L016", "L017"], list!.Select(b => b.Id));
        Assert.All(list!, b => Assert.True(b.Legacy));
        Assert.Equal("cancelled", list!.Single(b => b.Id == "L017").Status);
    }
}
