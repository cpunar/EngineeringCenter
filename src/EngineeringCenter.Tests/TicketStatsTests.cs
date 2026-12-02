using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Services;
using Xunit;

namespace EngineeringCenter.Tests;

public class TicketStatsTests
{
    private static readonly DateTime Now = new(2026, 12, 15, 10, 0, 0, DateTimeKind.Utc);
    private static TicketStatRow Open(TicketStatus s = TicketStatus.Requested, string client = "A", string? by = null, DateTime? due = null, TicketCoverage cov = TicketCoverage.OutOfContract, bool periodic = false) =>
        new(s, cov, client, by, due, Now.AddDays(-2), null, Now.AddDays(-2), periodic);
    private static TicketStatRow Closed(DateTime closedAt, double hoursToClose = 5, DateTime? due = null) =>
        new(TicketStatus.Closed, TicketCoverage.UnderContract, "A", "eng", due, closedAt.AddHours(-hoursToClose), closedAt, closedAt.AddHours(-hoursToClose), false);

    [Fact]
    public void Counts_open_overdue_waiting_and_unassigned()
    {
        var r = TicketStats.Compute(new[]
        {
            Open(TicketStatus.Requested, due: Now.AddHours(5)),
            Open(TicketStatus.Assigned, by: "eng", due: Now.AddHours(-1)),                    // overdue
            Open(TicketStatus.WaitingForPart, by: "eng", due: null),                          // paused: never overdue
            new TicketStatRow(TicketStatus.AwaitingLetter, TicketCoverage.OutOfContract, "A", null, null, null, null, Now, false),
            new TicketStatRow(TicketStatus.AwaitingApproval, TicketCoverage.OutOfContract, "A", null, null, null, null, Now, false),
            new TicketStatRow(TicketStatus.Declined, TicketCoverage.OutOfContract, "A", null, null, null, Now, Now, false)
        }, Now);
        Assert.Equal(3, r.Open); Assert.Equal(1, r.Overdue); Assert.Equal(1, r.WaitingForPart); Assert.Equal(1, r.Unassigned);
        Assert.Equal(1, r.AwaitingLetter); Assert.Equal(1, r.AwaitingApproval);
    }

    [Fact]
    public void Groups_by_client_and_workload_and_counts_periodic()
    {
        var r = TicketStats.Compute(new[]
        {
            Open(client: "A", by: "x"), Open(client: "A", by: "x"), Open(client: "B", by: "y", periodic: true), Open(client: "B")
        }, Now);
        Assert.Equal(new[] { "A", "B" }, r.ByClient.Select(c => c.Name).ToArray());
        Assert.Equal(2, r.Workload.Single(w => w.Name == "x").Count);
        Assert.DoesNotContain(r.Workload, w => w.Name == "");                                  // unassigned tickets are not a person's workload
        Assert.Equal(1, r.PeriodicOpen);
    }

    [Fact]
    public void Closed_per_month_has_every_month_of_the_window_even_with_zero()
    {
        var r = TicketStats.Compute(new[] { Closed(new DateTime(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc)), Closed(new DateTime(2026, 10, 3, 0, 0, 0, DateTimeKind.Utc)), Closed(new DateTime(2026, 10, 9, 0, 0, 0, DateTimeKind.Utc)) }, Now);
        Assert.Equal(6, r.ClosedPerMonth.Count);
        Assert.Equal("2026-07", r.ClosedPerMonth.First().Name); Assert.Equal("2026-12", r.ClosedPerMonth.Last().Name);
        Assert.Equal(2, r.ClosedPerMonth.Single(m => m.Name == "2026-10").Count);
        Assert.Equal(0, r.ClosedPerMonth.Single(m => m.Name == "2026-11").Count);
        Assert.Equal(3, r.ClosedInWindow);
    }

    [Fact]
    public void Average_resolution_time_and_on_time_percent()
    {
        var c1 = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc); var c2 = new DateTime(2026, 12, 4, 12, 0, 0, DateTimeKind.Utc);
        var r = TicketStats.Compute(new[] { Closed(c1, 4, due: c1.AddHours(1)), Closed(c2, 8, due: c2.AddHours(-1)) }, Now);
        Assert.Equal(6.0, r.AvgResolutionHours);
        Assert.Equal(50, r.OnTimePercent);                                                     // one on time, one late
    }

    [Fact]
    public void No_closed_tickets_means_no_averages()
    {
        var r = TicketStats.Compute(new[] { Open() }, Now);
        Assert.Null(r.AvgResolutionHours); Assert.Null(r.OnTimePercent);
    }

    [Fact]
    public void Tickets_closed_before_the_window_are_ignored()
    {
        var r = TicketStats.Compute(new[] { Closed(new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc)) }, Now);
        Assert.Equal(0, r.ClosedInWindow);
    }
}
