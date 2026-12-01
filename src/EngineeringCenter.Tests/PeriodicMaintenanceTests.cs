using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using EngineeringCenter.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EngineeringCenter.Tests;

public class PeriodicMaintenanceTests
{
    private static AppDbContext Make(string db, int? org) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(db).Options, new FakeTenant { OrganizationId = org });
    private static readonly DateOnly Today = new(2026, 12, 1);

    // Org 1 vendor (manager, team lead, engineer); org 2 hospital with an admin and a device; org 3 another hospital.
    private static void Seed(string name, ClientKind kind = ClientKind.Contract)
    {
        using var db = Make(name, null);
        db.Organizations.AddRange(new Organization { Id = 1, Name = "V", Type = OrganizationType.Vendor }, new Organization { Id = 2, Name = "H", Type = OrganizationType.Hospital }, new Organization { Id = 3, Name = "H2", Type = OrganizationType.Hospital });
        db.Users.AddRange(
            new User { Id = 1, Username = "mgr", PasswordHash = "x", Role = UserRole.VendorManagement, OrganizationId = 1 },
            new User { Id = 2, Username = "lead", PasswordHash = "x", Role = UserRole.TeamLead, OrganizationId = 1 },
            new User { Id = 3, Username = "hadmin", PasswordHash = "x", Role = UserRole.Admin, OrganizationId = 2 });
        db.Departments.Add(new Department { Id = 1, OrganizationId = 2, NameAr = "ICU", Code = "ICU" });
        db.DeviceTypes.Add(new DeviceType { Id = 1, OrganizationId = 2, Code = "VENT", NameAr = "Ventilator" });
        db.Brands.Add(new Brand { Id = 1, OrganizationId = 2, Name = "B" });
        db.Devices.AddRange(new Device { Id = 10, OrganizationId = 2, InternalId = "MEQ-1", DepartmentId = 1, DeviceTypeId = 1, BrandId = 1, Model = "M", DeviceState = DeviceState.InService },
                            new Device { Id = 30, OrganizationId = 3, InternalId = "X-1", DepartmentId = 1, DeviceTypeId = 1, BrandId = 1, Model = "M" });
        db.JobTypes.Add(new JobType { Id = 1, OrganizationId = 1, Name = "pm", TimeLimitMinutes = 240 });
        db.VendorClients.Add(new VendorClient { Id = 1, OrganizationId = 1, Name = "H client", Kind = kind, HospitalOrganizationId = kind == ClientKind.OffPlatform ? null : 2, ActivationRule = ActivationRule.LetterRequired, FirstTicketConfirmed = false });
        db.SaveChanges();
    }

    private static async Task<(AppDbContext db, PeriodicMaintenanceService svc, MaintenancePlan plan)> OpenPlan(string name, DateOnly due, string? deviceId = "MEQ-1", ClientKind kind = ClientKind.Contract)
    {
        Seed(name, kind);
        var db = Make(name, 1);
        var svc = new PeriodicMaintenanceService(db);
        var (plan, err) = await svc.CreateAsync(await db.VendorClients.FirstAsync(), new NewPlan { DeviceInternalId = deviceId, DeviceDescription = "monitor", IntervalMonths = 3, NextDueDate = due, ReminderLeadDays = 14 }, "mgr");
        Assert.Null(err);
        await db.SaveChangesAsync();
        return (db, svc, plan!);
    }

    [Fact]
    public void The_next_due_date_keeps_the_rhythm_or_restarts_from_a_very_late_visit()
    {
        Assert.Equal(new DateOnly(2027, 3, 1), PlanSchedule.NextDue(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 10), 3));   // a little late: still due Mar 1
        Assert.Equal(new DateOnly(2027, 5, 20), PlanSchedule.NextDue(new DateOnly(2026, 6, 1), new DateOnly(2027, 2, 20), 3));    // months late: three months from the visit
    }

    [Fact]
    public async Task A_reminder_goes_out_once_when_the_due_date_is_within_the_lead_time()
    {
        var (db, svc, _) = await OpenPlan(nameof(A_reminder_goes_out_once_when_the_due_date_is_within_the_lead_time), Today.AddDays(10));
        Assert.Equal(0, await svc.RunAsync(1, Today.AddDays(-20)));                      // too early
        Assert.Equal(1, await svc.RunAsync(1, Today)); await db.SaveChangesAsync();
        Assert.Equal(0, await svc.RunAsync(1, Today.AddDays(1)));                        // not twice for the same due date
        Assert.Equal(2, db.Notifications.IgnoreQueryFilters().Count(n => n.OrganizationId == 1));   // manager and team lead
        Assert.Equal(1, db.Notifications.IgnoreQueryFilters().Count(n => n.OrganizationId == 2));   // the contracted hospital's admin
    }

    [Fact]
    public async Task A_late_plan_is_flagged_and_alerted_once()
    {
        var (db, svc, plan) = await OpenPlan(nameof(A_late_plan_is_flagged_and_alerted_once), Today.AddDays(-3));
        Assert.True(PlanSchedule.IsLate(plan.NextDueDate, Today));
        Assert.Equal(1, await svc.RunAsync(1, Today)); await db.SaveChangesAsync();
        Assert.Equal(0, await svc.RunAsync(1, Today.AddDays(5)));
        Assert.True(db.Notifications.IgnoreQueryFilters().Any(n => n.Title.Contains("متأخرة")));
    }

    [Fact]
    public async Task Changing_the_due_date_allows_a_new_reminder()
    {
        var (db, svc, plan) = await OpenPlan(nameof(Changing_the_due_date_allows_a_new_reminder), Today.AddDays(5));
        await svc.RunAsync(1, Today); await db.SaveChangesAsync();
        plan.NextDueDate = Today.AddDays(8); plan.ReminderSentForDue = null; plan.LateNotifiedForDue = null; await db.SaveChangesAsync();
        Assert.Equal(1, await svc.RunAsync(1, Today));
    }

    [Fact]
    public async Task An_inactive_plan_sends_nothing()
    {
        var (db, svc, plan) = await OpenPlan(nameof(An_inactive_plan_sends_nothing), Today.AddDays(-3));
        plan.IsActive = false; await db.SaveChangesAsync();
        Assert.Equal(0, await svc.RunAsync(1, Today));
    }

    [Fact]
    public async Task Opening_a_visit_creates_an_active_ticket_and_only_one_at_a_time()
    {
        var (db, svc, plan) = await OpenPlan(nameof(Opening_a_visit_creates_an_active_ticket_and_only_one_at_a_time), Today);
        var tickets = new TicketService(db);
        var (t, err) = await svc.OpenVisitAsync(plan, tickets, "mgr");
        Assert.Null(err); await db.SaveChangesAsync();
        Assert.Equal(TicketStatus.Requested, t!.Status);                                  // no letter or first-ticket step for a contracted visit
        Assert.Equal(plan.Id, t.MaintenancePlanId);
        Assert.Equal(DeviceState.InService, db.Devices.IgnoreQueryFilters().Single(d => d.Id == 10).DeviceState);   // a routine visit does not make the device faulty
        var (_, err2) = await svc.OpenVisitAsync(plan, tickets, "mgr");
        Assert.NotNull(err2);
    }

    [Fact]
    public async Task Closing_the_visit_moves_the_plan_to_its_next_due_date()
    {
        var (db, svc, plan) = await OpenPlan(nameof(Closing_the_visit_moves_the_plan_to_its_next_due_date), Today);
        var tickets = new TicketService(db);
        var (t, _) = await svc.OpenVisitAsync(plan, tickets, "mgr"); await db.SaveChangesAsync();
        db.Users.IgnoreQueryFilters().First(u => u.Id == 2).Role = UserRole.FieldEngineer; db.Users.IgnoreQueryFilters().First(u => u.Id == 2).Username = "eng"; await db.SaveChangesAsync();
        Assert.Null(await tickets.AssignAsync(t!, "eng", "mgr"));
        Assert.Null(await tickets.AddReportAsync(t!, ReportKind.Inspection, "ok", "eng", null));
        Assert.Null(await tickets.MoveAsync(t!, TicketStatus.Repaired, null, "eng"));
        Assert.Null(await tickets.AddReportAsync(t!, ReportKind.Installation, "running", "eng", null));
        Assert.Null(await tickets.MoveAsync(t!, TicketStatus.Closed, null, "mgr")); await db.SaveChangesAsync();
        var p = await db.MaintenancePlans.FirstAsync();
        Assert.NotNull(p.LastDoneDate);
        Assert.True(p.NextDueDate > p.LastDoneDate);
        Assert.True(db.AuditLogs.Any(a => a.Action == "plan.advance"));
    }

    [Fact]
    public async Task A_hospital_device_can_be_chosen_only_by_contract_and_only_from_that_hospital()
    {
        var name = nameof(A_hospital_device_can_be_chosen_only_by_contract_and_only_from_that_hospital);
        var (db, svc, _) = await OpenPlan(name, Today);
        var client = await db.VendorClients.FirstAsync();
        var (p1, e1) = await svc.CreateAsync(client, new NewPlan { DeviceInternalId = "X-1", NextDueDate = Today }, "mgr");     // belongs to hospital 3
        Assert.Null(p1); Assert.NotNull(e1);
        client.Kind = ClientKind.PerCall;
        var (p2, e2) = await svc.CreateAsync(client, new NewPlan { DeviceInternalId = "MEQ-1", NextDueDate = Today }, "mgr");   // not a contract client
        Assert.Null(p2); Assert.NotNull(e2);
    }

    [Fact]
    public async Task An_off_platform_client_can_have_a_plan_with_a_typed_device()
    {
        var (_, _, plan) = await OpenPlan(nameof(An_off_platform_client_can_have_a_plan_with_a_typed_device), Today, deviceId: null, kind: ClientKind.OffPlatform);
        Assert.Null(plan.HospitalDeviceId); Assert.Equal("monitor", plan.DeviceDescription);
    }

    [Fact]
    public async Task The_interval_must_be_sensible()
    {
        var name = nameof(The_interval_must_be_sensible);
        Seed(name); using var db = Make(name, 1);
        var (p, e) = await new PeriodicMaintenanceService(db).CreateAsync(await db.VendorClients.FirstAsync(), new NewPlan { DeviceDescription = "x", IntervalMonths = 0, NextDueDate = Today }, "mgr");
        Assert.Null(p); Assert.NotNull(e);
    }

    [Fact]
    public async Task Another_organization_cannot_see_the_plans()
    {
        var name = nameof(Another_organization_cannot_see_the_plans);
        var (_, _, _) = await OpenPlan(name, Today);
        using var other = Make(name, 3);
        Assert.Empty(other.MaintenancePlans);
    }
}
