using BrightPath.Api.Tests.TestSupport;
using Dapper;
using Npgsql;

namespace BrightPath.Api.Tests.Database;

public class SchemaTests : DatabaseTestBase
{
    [Fact]
    public async Task R_ROOM_rejects_overlapping_lessons_in_one_room()
    {
        await InsertLesson("T1", "R1", At(10), At(11));

        var ex = await Rejects(InsertLesson("T2", "R1", At(10, 30), At(11, 30)));

        Assert.Equal(PostgresErrorCodes.ExclusionViolation, ex.SqlState);
        Assert.Equal("lesson_room_no_overlap", ex.ConstraintName);
    }

    [Fact]
    public async Task R_ROOM_rejects_overlapping_lessons_for_one_tutor()
    {
        await InsertLesson("T1", "R1", At(10), At(11));

        var ex = await Rejects(InsertLesson("T1", "R2", At(10, 30), At(11, 30)));

        Assert.Equal(PostgresErrorCodes.ExclusionViolation, ex.SqlState);
        Assert.Equal("lesson_tutor_no_overlap", ex.ConstraintName);
    }

    [Fact]
    public async Task R_STUDENT_rejects_one_student_in_two_overlapping_lessons()
    {
        var l1 = await InsertLesson("T1", "R1", At(10), At(11));
        var l2 = await InsertLesson("T2", "R2", At(10, 30), At(11, 30));
        await InsertBooking(l1, 1);

        var ex = await Rejects(InsertBooking(l2, 1));

        Assert.Equal(PostgresErrorCodes.ExclusionViolation, ex.SqlState);
        Assert.Equal("booking_student_no_overlap", ex.ConstraintName);
    }

    [Fact]
    public async Task R_STUDENT_allows_different_students_in_overlapping_lessons()
    {
        var l1 = await InsertLesson("T1", "R1", At(10), At(11));
        var l2 = await InsertLesson("T2", "R2", At(10, 30), At(11, 30));
        await InsertBooking(l1, 1);

        await InsertBooking(l2, 2);
    }

    [Fact]
    public async Task R_STUDENT_cancelled_booking_frees_the_student()
    {
        var l1 = await InsertLesson("T1", "R1", At(10), At(11));
        var l2 = await InsertLesson("T2", "R2", At(10, 30), At(11, 30));
        var id = await InsertBooking(l1, 1);
        await Conn.ExecuteAsync(
            "UPDATE booking SET status = 'cancelled', cancelled_at = now(), cancelled_by = 'family' WHERE id = @id", new { id });

        await InsertBooking(l2, 1);
    }

    [Fact]
    public async Task R_ROOM_allows_back_to_back_lessons()
    {
        await InsertLesson("T1", "R1", At(10), At(11));

        await InsertLesson("T1", "R1", At(11), At(12));
    }

    [Fact]
    public async Task R_CANCEL_cancelled_lesson_frees_the_room()
    {
        await InsertLesson("T1", "R1", At(10), At(11), status: "cancelled");

        await InsertLesson("T2", "R1", At(10), At(11));
    }

    [Fact]
    public async Task R_ROOM_legacy_lessons_are_exempt_from_overlap_constraints()
    {
        await InsertLesson("T1", "R1", At(10), At(11), legacy: true);

        await InsertLesson("T1", "R1", At(10), At(11), legacy: true);
    }

    [Fact]
    public async Task R_STUDENT_legacy_bookings_are_exempt()
    {
        var l1 = await InsertLesson("T1", "R1", At(10), At(11), legacy: true);
        var l2 = await InsertLesson("T2", "R2", At(10, 30), At(11, 30), legacy: true);
        await InsertBooking(l1, 1, legacy: true);

        await InsertBooking(l2, 1, legacy: true);
    }

    [Theory]
    [InlineData(45)]
    [InlineData(75)]
    [InlineData(120)]
    public async Task Lesson_duration_other_than_60_or_90_is_rejected(int minutes)
    {
        var end = DateTimeOffset.Parse(At(10)).AddMinutes(minutes).ToString("o");

        var ex = await Rejects(InsertLesson("T1", "R1", At(10), end));

        Assert.Equal(PostgresErrorCodes.CheckViolation, ex.SqlState);
    }

    [Fact]
    public async Task Lesson_duration_of_90_minutes_is_accepted()
    {
        await InsertLesson("T1", "R1", At(10), At(11, 30));
    }

    [Fact]
    public async Task Booking_cancelled_without_cancelled_by_is_rejected_unless_legacy()
    {
        var l = await InsertLesson("T1", "R1", At(10), At(11));
        var id = await InsertBooking(l, 1);

        var ex = await Rejects(Conn.ExecuteAsync(
            "UPDATE booking SET status = 'cancelled', cancelled_at = now() WHERE id = @id", new { id }));

        Assert.Equal("booking_cancelled_by_required", ex.ConstraintName);
    }

    [Fact]
    public async Task R_CUTOFF_booking_change_update_raises()
    {
        await InsertChange();

        await Rejects(Conn.ExecuteAsync("UPDATE booking_change SET reason = 'edited'"));
    }

    [Fact]
    public async Task R_CUTOFF_booking_change_delete_raises()
    {
        await InsertChange();

        await Rejects(Conn.ExecuteAsync("DELETE FROM booking_change"));
    }

    [Fact]
    public async Task booking_change_requires_a_non_empty_actor()
    {
        var l = await InsertLesson("T1", "R1", At(10), At(11));
        var id = await InsertBooking(l, 1);

        var ex = await Rejects(Conn.ExecuteAsync(
            "INSERT INTO booking_change (booking_id, kind, changed_at, actor, after, after_cutoff) " +
            "VALUES (@id, 'booked', now(), '  ', '{}', false)", new { id }));

        Assert.Equal(PostgresErrorCodes.CheckViolation, ex.SqlState);
    }

    [Fact]
    public async Task Booking_ids_default_to_L001_style()
    {
        var l = await InsertLesson("T1", "R1", At(10), At(11));

        var first = await InsertBooking(l, 1);
        var second = await InsertBooking(l, 2);

        Assert.Equal("L001", first);
        Assert.Equal("L002", second);
    }

    private async Task InsertChange()
    {
        var l = await InsertLesson("T1", "R1", At(10), At(11));
        var id = await InsertBooking(l, 1);
        await Conn.ExecuteAsync(
            "INSERT INTO booking_change (booking_id, kind, changed_at, actor, after, after_cutoff) " +
            "VALUES (@id, 'booked', now(), 'mai', '{}', false)", new { id });
    }
}
