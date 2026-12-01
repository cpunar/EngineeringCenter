namespace EngineeringCenter.Infrastructure.Services;

public static class PlanSchedule
{
    // After a visit: the next one is one interval after the previous due date (so the rhythm does not drift).
    // If that is already in the past (a very late visit), count from the day the visit was done instead.
    public static DateOnly NextDue(DateOnly previousDue, DateOnly doneOn, int intervalMonths)
    {
        var months = Math.Max(1, intervalMonths);
        var next = previousDue.AddMonths(months);
        return next <= doneOn ? doneOn.AddMonths(months) : next;
    }

    public static bool IsLate(DateOnly nextDue, DateOnly today) => nextDue < today;
    public static bool IsDueSoon(DateOnly nextDue, DateOnly today, int leadDays) => nextDue >= today && nextDue <= today.AddDays(leadDays);
}
