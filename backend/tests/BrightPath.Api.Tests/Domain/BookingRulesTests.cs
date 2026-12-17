using BrightPath.Domain;

namespace BrightPath.Api.Tests.Domain;

public class BookingRulesTests
{
    private static DateTimeOffset Local(string iso) => DateTimeOffset.Parse(iso).ToOffset(LocalTime.Offset);

    [Fact]
    public void R_OPEN_is_closed_on_Monday() =>
        Assert.False(BookingRules.IsOpen(Local("2026-03-09T10:00:00+07:00"), 60));

    [Fact]
    public void R_OPEN_refuses_a_start_before_09_00() =>
        Assert.False(BookingRules.IsOpen(Local("2026-03-10T08:30:00+07:00"), 60));

    [Fact]
    public void R_OPEN_allows_a_lesson_ending_exactly_at_21_00() =>
        Assert.True(BookingRules.IsOpen(Local("2026-03-10T20:00:00+07:00"), 60));

    [Fact]
    public void R_OPEN_refuses_a_lesson_ending_after_21_00() =>
        Assert.False(BookingRules.IsOpen(Local("2026-03-10T20:30:00+07:00"), 60));

    [Fact]
    public void R_CUTOFF_is_not_reached_at_15_59_the_day_before()
    {
        var lesson = Local("2026-03-06T10:00:00+07:00"); // Friday
        Assert.False(BookingRules.IsAfterCutoff(Local("2026-03-05T15:59:00+07:00"), lesson));
    }

    [Fact]
    public void R_CUTOFF_is_reached_at_16_00_the_day_before()
    {
        var lesson = Local("2026-03-06T10:00:00+07:00"); // Friday
        Assert.True(BookingRules.IsAfterCutoff(Local("2026-03-05T16:00:00+07:00"), lesson));
    }

    [Fact]
    public void R_CUTOFF_is_not_reached_two_days_ahead()
    {
        var lesson = Local("2026-03-07T10:00:00+07:00"); // Saturday
        Assert.False(BookingRules.IsAfterCutoff(Local("2026-03-05T17:00:00+07:00"), lesson));
    }

    [Fact]
    public void R_CANCEL_family_under_4_hours_is_late() =>
        Assert.True(BookingRules.IsLateCancellation("family", Local("2026-03-05T20:59:00+07:00"), Local("2026-03-05T17:00:00+07:00")));

    [Fact]
    public void R_CANCEL_family_at_exactly_4_hours_is_not_late() =>
        Assert.False(BookingRules.IsLateCancellation("family", Local("2026-03-05T21:00:00+07:00"), Local("2026-03-05T17:00:00+07:00")));

    [Fact]
    public void R_CANCEL_centre_is_never_late() =>
        Assert.False(BookingRules.IsLateCancellation("centre", Local("2026-03-05T18:00:00+07:00"), Local("2026-03-05T17:00:00+07:00")));
}
