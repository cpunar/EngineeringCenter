using EngineeringCenter.Application.Entities;

namespace EngineeringCenter.Infrastructure.Services;

// Working-hours arithmetic for the overdue clock. All inputs and outputs are UTC; the vendor's
// working hours are read in its own local time (UtcOffsetMinutes).
public static class WorkingClock
{
    private static bool IsWorkDay(DateTime local, VendorSettings s) => (s.WorkDays & (1 << (int)local.DayOfWeek)) != 0;
    private static bool Valid(VendorSettings s) => s.WorkDays != 0 && s.WorkEndMinute > s.WorkStartMinute;

    // The first moment at or after `local` that falls inside working hours.
    private static DateTime NextOpen(DateTime local, VendorSettings s)
    {
        for (var i = 0; i < 15; i++)
        {
            if (IsWorkDay(local, s))
            {
                var start = local.Date.AddMinutes(s.WorkStartMinute);
                var end = local.Date.AddMinutes(s.WorkEndMinute);
                if (local < start) return start;
                if (local < end) return local;
            }
            local = local.Date.AddDays(1);
        }
        return local;
    }

    public static DateTime AddWorkingMinutes(DateTime utcStart, int minutes, VendorSettings s)
    {
        if (minutes <= 0) return utcStart;
        if (!Valid(s)) return utcStart.AddMinutes(minutes);                // no valid hours: plain clock time
        var local = NextOpen(utcStart.AddMinutes(s.UtcOffsetMinutes), s);
        double remaining = minutes;
        for (var guard = 0; guard < 4000; guard++)
        {
            var end = local.Date.AddMinutes(s.WorkEndMinute);
            var room = (end - local).TotalMinutes;
            if (remaining <= room) return local.AddMinutes(remaining).AddMinutes(-s.UtcOffsetMinutes);
            remaining -= room;
            local = NextOpen(local.Date.AddDays(1), s);
        }
        return utcStart.AddMinutes(minutes);
    }

    // Working minutes between two UTC moments (0 if b is not after a).
    public static int WorkingMinutesBetween(DateTime utcA, DateTime utcB, VendorSettings s)
    {
        if (utcB <= utcA) return 0;
        if (!Valid(s)) return (int)(utcB - utcA).TotalMinutes;
        var a = utcA.AddMinutes(s.UtcOffsetMinutes); var b = utcB.AddMinutes(s.UtcOffsetMinutes);
        double total = 0;
        for (var day = a.Date; day <= b.Date; day = day.AddDays(1))
        {
            if (!IsWorkDay(day, s)) continue;
            var from = day.AddMinutes(s.WorkStartMinute); var to = day.AddMinutes(s.WorkEndMinute);
            if (from < a) from = a;
            if (to > b) to = b;
            if (to > from) total += (to - from).TotalMinutes;
        }
        return (int)Math.Round(total);
    }
}
