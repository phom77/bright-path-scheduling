using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using BrightPath.Api.Bookings;
using BrightPath.Api.Database;
using BrightPath.Api.Seed;
using Dapper;
using Npgsql;

namespace BrightPath.Api.Tests;

/// <summary>Criteria 9-10: move, cancel and the change history, on the real export at the pinned now.</summary>
public class BookingChangeApiTests : IClassFixture<ApiFactory>, IAsyncLifetime
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-03-05T17:00:00+07:00");

    private readonly ApiFactory _factory;
    private NpgsqlDataSource _db = null!;
    private HttpClient _client = null!;
    private Dictionary<string, long> _students = null!;

    public BookingChangeApiTests(ApiFactory factory) => _factory = factory;

    public async Task InitializeAsync()
    {
        var cs = Environment.GetEnvironmentVariable("ConnectionStrings__TestDb")
            ?? throw new InvalidOperationException("ConnectionStrings__TestDb is not set; run tests with `make test`.");
        _db = NpgsqlDataSource.Create(cs);
        await new DatabaseInitializer(_db).ResetAsync();
        await new SeedLoader(_db).LoadAsync(Environment.GetEnvironmentVariable("Seed__Path") ?? "/src/data/seed", Now);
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
        int duration = 60) =>
        _client.PostAsJsonAsync("/bookings", new
        {
            studentId = _students[student],
            tutorId = tutor,
            roomId = room,
            startsAt,
            durationMin = duration,
            actor = "front desk",
        });

    private Task<HttpResponseMessage> Move(string id, string startsAt, string? roomId = null, int? duration = null,
        string? actor = "front desk") =>
        _client.PostAsJsonAsync($"/bookings/{id}/move", new { startsAt, roomId, durationMin = duration, actor, reason = "family asked" });

    private Task<HttpResponseMessage> Cancel(string id, string? by, string? actor = "front desk") =>
        _client.PostAsJsonAsync($"/bookings/{id}/cancel", new { cancelledBy = by, actor, reason = "illness" });

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<JsonElement> AssertRefused(HttpResponseMessage r, string rule)
    {
        Assert.Equal(HttpStatusCode.Conflict, r.StatusCode);
        var body = await Json(r);
        Assert.Equal(rule, body.GetProperty("rule").GetString());
        return body;
    }

    private async Task<List<JsonElement>> Changes(string id) =>
        (await _client.GetFromJsonAsync<List<JsonElement>>($"/bookings/{id}/changes"))!;

    private Task<int> ChangeCount() => Scalar<int>("SELECT count(*)::int FROM booking_change");

    [Fact]
    public async Task R_CANCEL_family_cancelling_within_4h_is_late_and_the_room_is_freed()
    {
        var booked = await Json(await Book("Do Van Kien", "T2", "R4", "2026-03-05T19:00:00+07:00"));
        var id = booked.GetProperty("id").GetString()!;

        var r = await Cancel(id, "family");

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var body = await Json(r);
        Assert.True(body.GetProperty("lateCancellation").GetBoolean());
        Assert.Equal("cancelled", body.GetProperty("status").GetString());
        Assert.Equal("cancelled", await Scalar<string>("SELECT status FROM lesson WHERE id = @l",
            new { l = booked.GetProperty("lessonId").GetInt64() }));
        var again = await Book("Vu Ha My", "T3", "R4", "2026-03-05T19:00:00+07:00");
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);

        var change = (await Changes(id)).Last();
        Assert.Equal("cancelled", change.GetProperty("kind").GetString());
        Assert.True(change.GetProperty("after").GetProperty("lateCancellation").GetBoolean());
        Assert.Equal("booked", change.GetProperty("before").GetProperty("status").GetString());
    }

    [Fact]
    public async Task R_CANCEL_centre_cancelling_within_4h_is_not_late()
    {
        var id = (await Json(await Book("Do Van Kien", "T2", "R4", "2026-03-05T19:00:00+07:00"))).GetProperty("id").GetString()!;

        var body = await Json(await Cancel(id, "centre"));

        Assert.False(body.GetProperty("lateCancellation").GetBoolean());
        Assert.False(await Scalar<bool>("SELECT late_cancellation FROM booking WHERE id = @id", new { id }));
        Assert.Equal("centre", await Scalar<string>("SELECT cancelled_by FROM booking WHERE id = @id", new { id }));
    }

    [Fact]
    public async Task R_CUTOFF_cancelling_a_Fri_booking_is_after_cutoff_and_a_Sat_one_is_not()
    {
        var fri = await Json(await Cancel("L019", "family"));
        var sat = await Json(await Cancel("L029", "family"));

        Assert.True(fri.GetProperty("afterCutoff").GetBoolean());
        Assert.False(sat.GetProperty("afterCutoff").GetBoolean());
        Assert.False(fri.GetProperty("lateCancellation").GetBoolean());
        Assert.True((await Changes("L019")).Single().GetProperty("afterCutoff").GetBoolean());
        Assert.False((await Changes("L029")).Single().GetProperty("afterCutoff").GetBoolean());
    }

    [Fact]
    public async Task Cancelling_one_of_an_exam_pair_keeps_the_lesson_scheduled()
    {
        const string slot = "2026-03-07T17:00:00+07:00";
        var a = await Json(await Book("Do Van Kien", "T2", "R5", slot));
        await Book("Tran Bao Long", "T2", "R5", slot);

        await Cancel(a.GetProperty("id").GetString()!, "centre");

        Assert.Equal("scheduled", await Scalar<string>("SELECT status FROM lesson WHERE id = @l",
            new { l = a.GetProperty("lessonId").GetInt64() }));
    }

    [Fact]
    public async Task Cancel_twice_or_cancel_or_move_a_legacy_booking_is_NOT_ACTIVE()
    {
        Assert.Equal(HttpStatusCode.OK, (await Cancel("L029", "centre")).StatusCode);
        await AssertRefused(await Cancel("L029", "centre"), "NOT-ACTIVE");
        await AssertRefused(await Move("L029", "2026-03-07T13:00:00+07:00"), "NOT-ACTIVE");
        await AssertRefused(await Cancel("L001", "centre"), "NOT-ACTIVE");
        await AssertRefused(await Move("L001", "2026-03-07T13:00:00+07:00"), "NOT-ACTIVE");
    }

    [Fact]
    public async Task Unknown_booking_is_404_and_malformed_input_is_400()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Cancel("L999", "centre")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Move("L999", "2026-03-07T13:00:00+07:00")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/bookings/L999/changes")).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await Cancel("L029", "tutor")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Cancel("L029", "centre", actor: " ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Move("L029", "2026-03-07T13:00:00+07:00", actor: "")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Move("L029", "2026-03-07T13:00:00+07:00", duration: 45)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await Move("L029", "2026-03-07T13:00:00+07:00", roomId: "R9")).StatusCode);
    }

    [Fact]
    public async Task Move_to_a_free_Sat_slot_keeps_old_and_new_in_the_change_and_frees_the_old_slot()
    {
        var oldLesson = await Scalar<long>("SELECT lesson_id FROM booking WHERE id = 'L029'");

        var r = await Move("L029", "2026-03-07T13:00:00+07:00", "R4");

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        var body = await Json(r);
        Assert.Equal("2026-03-07T13:00:00+07:00", body.GetProperty("startsAt").GetString());
        Assert.Equal("R4", body.GetProperty("roomId").GetString());
        Assert.NotEqual(oldLesson, body.GetProperty("lessonId").GetInt64());
        Assert.False(body.GetProperty("afterCutoff").GetBoolean());

        var change = (await Changes("L029")).Single();
        Assert.Equal("moved", change.GetProperty("kind").GetString());
        Assert.Equal("family asked", change.GetProperty("reason").GetString());
        Assert.Equal("2026-03-07T11:00:00+07:00", change.GetProperty("before").GetProperty("startsAt").GetString());
        Assert.Equal("R2", change.GetProperty("before").GetProperty("roomId").GetString());
        Assert.Equal("2026-03-07T13:00:00+07:00", change.GetProperty("after").GetProperty("startsAt").GetString());
        Assert.Equal("R4", change.GetProperty("after").GetProperty("roomId").GetString());

        Assert.Equal("cancelled", await Scalar<string>("SELECT status FROM lesson WHERE id = @l", new { l = oldLesson }));
        Assert.Equal(HttpStatusCode.Created, (await Book("Do Van Kien", "T2", "R2", "2026-03-07T11:00:00+07:00")).StatusCode);
    }

    [Fact]
    public async Task R_ROOM_move_into_an_occupied_room_is_refused_and_nothing_changes()
    {
        var oldLesson = await Scalar<long>("SELECT lesson_id FROM booking WHERE id = 'L029'");
        var changes = await ChangeCount();

        var body = await AssertRefused(await Move("L029", "2026-03-07T15:00:00+07:00", "R1"), "R-ROOM");

        Assert.Equal(["L030"], body.GetProperty("conflictsWith").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal("scheduled", await Scalar<string>("SELECT status FROM lesson WHERE id = @l", new { l = oldLesson }));
        Assert.Equal(oldLesson, await Scalar<long>("SELECT lesson_id FROM booking WHERE id = 'L029'"));
        Assert.Equal("2026-03-07T11:00:00+07:00", (await Scalar<DateTime>("SELECT starts_at FROM booking WHERE id = 'L029'"))
            .ToUniversalTime().AddHours(7).ToString("yyyy-MM-dd'T'HH:mm:ss'+07:00'"));
        Assert.Equal(changes, await ChangeCount());
    }

    [Fact]
    public async Task Move_by_30_minutes_in_the_same_room_does_not_clash_with_itself()
    {
        var r = await Move("L030", "2026-03-07T15:30:00+07:00");

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.Equal("R1", (await Json(r)).GetProperty("roomId").GetString());
    }

    [Fact]
    public async Task R_CUTOFF_move_from_Sat_to_Fri_or_Fri_to_Sat_is_after_cutoff()
    {
        var toFri = await Json(await Move("L029", "2026-03-06T16:00:00+07:00"));
        var toSat = await Json(await Move("L023", "2026-03-07T13:00:00+07:00"));

        Assert.True(toFri.GetProperty("afterCutoff").GetBoolean());
        Assert.True(toSat.GetProperty("afterCutoff").GetBoolean());
        Assert.True((await Changes("L023")).Single().GetProperty("afterCutoff").GetBoolean());
    }

    [Fact]
    public async Task Moving_one_student_out_of_an_exam_pair_leaves_the_other_untouched()
    {
        const string slot = "2026-03-07T17:00:00+07:00";
        var a = await Json(await Book("Do Van Kien", "T2", "R5", slot));
        var b = await Json(await Book("Tran Bao Long", "T2", "R5", slot));
        var pairLesson = a.GetProperty("lessonId").GetInt64();

        var r = await Move(a.GetProperty("id").GetString()!, "2026-03-07T18:30:00+07:00");

        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        Assert.NotEqual(pairLesson, (await Json(r)).GetProperty("lessonId").GetInt64());
        Assert.Equal("scheduled", await Scalar<string>("SELECT status FROM lesson WHERE id = @l", new { l = pairLesson }));
        Assert.Equal(pairLesson, await Scalar<long>("SELECT lesson_id FROM booking WHERE id = @id",
            new { id = b.GetProperty("id").GetString() }));
        Assert.Equal("booked", await Scalar<string>("SELECT status FROM booking WHERE id = @id",
            new { id = b.GetProperty("id").GetString() }));
    }

    [Fact]
    public async Task R_LOAD_moving_a_T1_Sat_booking_to_Fri_6_Mar_is_refused()
    {
        var changes = await ChangeCount();

        await AssertRefused(await Move("L030", "2026-03-06T14:30:00+07:00"), "R-LOAD");

        Assert.Equal("scheduled", await Scalar<string>("SELECT l.status FROM lesson l JOIN booking b ON b.lesson_id = l.id WHERE b.id = 'L030'"));
        Assert.Equal(changes, await ChangeCount());
    }

    [Fact]
    public async Task R_PAST_and_R_OPEN_apply_to_the_new_time()
    {
        await AssertRefused(await Move("L029", "2026-03-05T10:00:00+07:00"), "R-PAST");
        await AssertRefused(await Move("L029", "2026-03-09T11:00:00+07:00"), "R-OPEN");
    }

    [Fact]
    public async Task Changes_are_ordered_booked_then_moved_and_the_booked_entry_is_untouched()
    {
        var booked = await Json(await Book("Do Van Kien", "T2", "R4", "2026-03-07T13:00:00+07:00"));
        var id = booked.GetProperty("id").GetString()!;
        Assert.Equal(HttpStatusCode.OK, (await Move(id, "2026-03-07T14:30:00+07:00")).StatusCode);

        var list = await Changes(id);

        Assert.Equal(["booked", "moved"], list.Select(c => c.GetProperty("kind").GetString()));
        Assert.Equal(JsonValueKind.Null, list[0].GetProperty("before").ValueKind);
        Assert.Equal("2026-03-07T13:00:00+07:00", list[0].GetProperty("after").GetProperty("startsAt").GetString());
        Assert.Equal("2026-03-05T17:00:00+07:00", list[0].GetProperty("changedAt").GetString());
        Assert.Equal("front desk", list[1].GetProperty("actor").GetString());
    }
}
