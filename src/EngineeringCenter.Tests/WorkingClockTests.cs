using EngineeringCenter.Application.Entities;
using EngineeringCenter.Infrastructure.Services;
using Xunit;

namespace EngineeringCenter.Tests;

public class WorkingClockTests
{
    // 08:00-16:00 local, Sunday to Thursday, local time = UTC (offset 0) to keep the numbers simple
    private static readonly VendorSettings S = new() { WorkStartMinute = 480, WorkEndMinute = 960, WorkDays = 0b0011111, UtcOffsetMinutes = 0 };
    private static DateTime At(string s) => DateTime.SpecifyKind(DateTime.Parse(s), DateTimeKind.Utc);

    [Fact]
    public void Inside_the_working_day_the_minutes_just_add_up()
        => Assert.Equal(At("2026-12-06 12:00"), WorkingClock.AddWorkingMinutes(At("2026-12-06 10:00"), 120, S));   // Sunday

    [Fact]
    public void The_time_left_after_closing_continues_the_next_working_day()
        => Assert.Equal(At("2026-12-07 09:00"), WorkingClock.AddWorkingMinutes(At("2026-12-06 15:00"), 120, S));   // 1h Sunday + 1h Monday

    [Fact]
    public void Friday_and_Saturday_are_skipped()
        => Assert.Equal(At("2026-12-13 09:00"), WorkingClock.AddWorkingMinutes(At("2026-12-10 15:00"), 120, S));   // Thursday 15:00 -> Sunday 09:00

    [Fact]
    public void Starting_outside_working_hours_waits_for_the_next_opening()
        => Assert.Equal(At("2026-12-13 09:00"), WorkingClock.AddWorkingMinutes(At("2026-12-11 12:00"), 60, S));    // Friday -> Sunday 08:00 + 1h

    [Fact]
    public void Working_minutes_between_ignores_nights_and_days_off()
    {
        Assert.Equal(120, WorkingClock.WorkingMinutesBetween(At("2026-12-06 15:00"), At("2026-12-07 09:00"), S));
        Assert.Equal(120, WorkingClock.WorkingMinutesBetween(At("2026-12-10 15:00"), At("2026-12-13 09:00"), S));
        Assert.Equal(0, WorkingClock.WorkingMinutesBetween(At("2026-12-11 09:00"), At("2026-12-12 17:00"), S));
    }

    [Fact]
    public void The_offset_moves_the_working_day()
    {
        var s = new VendorSettings { WorkStartMinute = 480, WorkEndMinute = 960, WorkDays = 0b0011111, UtcOffsetMinutes = 120 };   // local = UTC+2
        Assert.Equal(At("2026-12-06 08:00"), WorkingClock.AddWorkingMinutes(At("2026-12-06 03:00"), 120, s));   // opens 06:00 UTC, +2h
    }
}
