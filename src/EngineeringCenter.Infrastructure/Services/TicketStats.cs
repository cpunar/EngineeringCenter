using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Infrastructure.Services;

public record TicketStatRow(TicketStatus Status, TicketCoverage Coverage, string Client, string? Assigned, DateTime? DueAt, DateTime? ActivatedAt, DateTime? ClosedAt, DateTime CreatedAt, bool IsPeriodic);
public record CountItem(string Name, int Count);
public record StatusItem(int Status, int Count);
public record TicketStatsResult(
    int Open, int AwaitingLetter, int AwaitingApproval, int Overdue, int WaitingForPart, int Unassigned, int PeriodicOpen,
    List<StatusItem> ByStatus, List<CountItem> ByClient, List<StatusItem> ByCoverage, List<CountItem> Workload, List<CountItem> ClosedPerMonth,
    double? AvgResolutionHours, int? OnTimePercent, int ClosedInWindow);

// Pure calculations behind the vendor dashboard (kept apart from the database so they can be tested).
public static class TicketStats
{
    private static bool IsOpen(TicketStatus s) => s >= TicketStatus.Requested && s <= TicketStatus.Installed;

    public static TicketStatsResult Compute(IEnumerable<TicketStatRow> input, DateTime now, int monthsBack = 6)
    {
        var rows = input.ToList();
        var open = rows.Where(r => IsOpen(r.Status)).ToList();
        var windowStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-(monthsBack - 1));
        var closed = rows.Where(r => r.Status == TicketStatus.Closed && r.ClosedAt != null && r.ClosedAt >= windowStart).ToList();

        var months = Enumerable.Range(0, monthsBack).Select(i => windowStart.AddMonths(i))
            .Select(m => new CountItem(m.ToString("yyyy-MM"), closed.Count(c => c.ClosedAt!.Value.Year == m.Year && c.ClosedAt.Value.Month == m.Month))).ToList();

        var durations = closed.Where(c => c.ActivatedAt != null).Select(c => (c.ClosedAt!.Value - c.ActivatedAt!.Value).TotalHours).ToList();
        var timed = closed.Where(c => c.DueAt != null).ToList();

        return new TicketStatsResult(
            Open: open.Count,
            AwaitingLetter: rows.Count(r => r.Status == TicketStatus.AwaitingLetter),
            AwaitingApproval: rows.Count(r => r.Status == TicketStatus.AwaitingApproval),
            Overdue: open.Count(r => r.DueAt != null && now > r.DueAt),
            WaitingForPart: open.Count(r => r.Status == TicketStatus.WaitingForPart),
            Unassigned: open.Count(r => r.Status == TicketStatus.Requested),
            PeriodicOpen: open.Count(r => r.IsPeriodic),
            ByStatus: open.GroupBy(r => (int)r.Status).OrderBy(g => g.Key).Select(g => new StatusItem(g.Key, g.Count())).ToList(),
            ByClient: open.GroupBy(r => r.Client).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Take(8).Select(g => new CountItem(g.Key, g.Count())).ToList(),
            ByCoverage: open.GroupBy(r => (int)r.Coverage).OrderBy(g => g.Key).Select(g => new StatusItem(g.Key, g.Count())).ToList(),
            Workload: open.Where(r => r.Assigned != null).GroupBy(r => r.Assigned!).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Take(10).Select(g => new CountItem(g.Key, g.Count())).ToList(),
            ClosedPerMonth: months,
            AvgResolutionHours: durations.Count == 0 ? null : Math.Round(durations.Average(), 1),
            OnTimePercent: timed.Count == 0 ? null : (int)Math.Round(100.0 * timed.Count(c => c.ClosedAt <= c.DueAt) / timed.Count),
            ClosedInWindow: closed.Count);
    }
}
