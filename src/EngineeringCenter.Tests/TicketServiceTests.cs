using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using EngineeringCenter.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EngineeringCenter.Tests;

public class TicketServiceTests
{
    private static AppDbContext Make(string db, int? org) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(db).Options, new FakeTenant { OrganizationId = org });

    // Org 1 = vendor (a manager, a team lead, an engineer, a keeper), org 2 = hospital with a device, org 3 = another hospital.
    private static void Seed(string name, ActivationRule rule = ActivationRule.Automatic, bool firstConfirmed = true, ClientKind kind = ClientKind.Contract)
    {
        using var db = Make(name, null);
        db.Organizations.AddRange(new Organization { Id = 1, Name = "V", Type = OrganizationType.Vendor }, new Organization { Id = 2, Name = "H", Type = OrganizationType.Hospital }, new Organization { Id = 3, Name = "H2", Type = OrganizationType.Hospital });
        db.Users.AddRange(
            new User { Id = 1, Username = "mgr", PasswordHash = "x", Role = UserRole.VendorManagement, OrganizationId = 1 },
            new User { Id = 2, Username = "eng", PasswordHash = "x", Role = UserRole.FieldEngineer, OrganizationId = 1 },
            new User { Id = 3, Username = "hadmin", PasswordHash = "x", Role = UserRole.Admin, OrganizationId = 2 });
        db.Departments.Add(new Department { Id = 1, OrganizationId = 2, NameAr = "ICU", Code = "ICU" });
        db.Devices.Add(new Device { Id = 10, OrganizationId = 2, InternalId = "MEQ-1", DepartmentId = 1, DeviceTypeId = 1, BrandId = 1, Model = "M", DeviceState = DeviceState.InService });
        db.DeviceTypes.Add(new DeviceType { Id = 1, OrganizationId = 2, Code = "VENT", NameAr = "Ventilator" });
        db.Brands.Add(new Brand { Id = 1, OrganizationId = 2, Name = "B" });
        db.JobTypes.Add(new JobType { Id = 1, OrganizationId = 1, Name = "repair", TimeLimitMinutes = 120 });
        db.VendorClients.Add(new VendorClient { Id = 1, OrganizationId = 1, Name = "H client", Kind = kind, HospitalOrganizationId = 2, ActivationRule = rule, FirstTicketConfirmed = firstConfirmed, LetterExpiryDays = 14,
            ContractStart = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30)), ContractEnd = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)) });
        db.SaveChanges();
    }

    private static async Task<(AppDbContext db, TicketService svc, Ticket t)> Open(string name, ActivationRule rule = ActivationRule.Automatic, bool firstConfirmed = true, int? device = 10)
    {
        Seed(name, rule, firstConfirmed);
        var db = Make(name, 1);
        var svc = new TicketService(db);
        var client = await db.VendorClients.FirstAsync();
        var (t, err) = await svc.CreateAsync(client, new NewTicket { Title = "broken", HospitalDeviceId = device }, "mgr");
        Assert.Null(err);
        await db.SaveChangesAsync();
        return (db, svc, (await db.Tickets.Include(x => x.VendorClient).FirstAsync()));
    }

    private static async Task Walk(TicketService svc, AppDbContext db, Ticket t)
    {
        Assert.Null(await svc.AssignAsync(t, "eng", "mgr")); await db.SaveChangesAsync();
        Assert.Null(await svc.AddReportAsync(t, ReportKind.Inspection, "found a burnt board", "eng", null)); await db.SaveChangesAsync();
        Assert.Null(await svc.MoveAsync(t, TicketStatus.Repaired, null, "eng")); await db.SaveChangesAsync();
    }

    [Fact]
    public async Task Automatic_rule_activates_at_once_and_starts_the_clock()
    {
        var (db, _, t) = await Open(nameof(Automatic_rule_activates_at_once_and_starts_the_clock));
        Assert.Equal(TicketStatus.Requested, t.Status);
        Assert.NotNull(t.ActivatedAt); Assert.NotNull(t.DueAt);
        Assert.Equal(TicketCoverage.UnderContract, t.Coverage);
        Assert.True(db.TicketEvents.Any(e => e.Action == "activated"));
        Assert.True(db.AuditLogs.Any(a => a.Action == "ticket.create"));
    }

    [Fact]
    public async Task Letter_rule_waits_for_the_letter_and_the_clock_starts_when_it_arrives()
    {
        var (db, svc, t) = await Open(nameof(Letter_rule_waits_for_the_letter_and_the_clock_starts_when_it_arrives), ActivationRule.LetterRequired);
        Assert.Equal(TicketStatus.AwaitingLetter, t.Status);
        Assert.Null(t.ActivatedAt); Assert.Null(t.DueAt); Assert.NotNull(t.LetterDeadline);
        Assert.NotNull(await svc.RecordLetterAsync(t, "  ", null, null, "mgr"));              // number required
        Assert.Null(await svc.RecordLetterAsync(t, "L-77", DateTime.UtcNow, null, "mgr")); await db.SaveChangesAsync();
        Assert.Equal(TicketStatus.Requested, t.Status);
        Assert.NotNull(t.ActivatedAt); Assert.NotNull(t.DueAt); Assert.Equal("L-77", t.LetterNumber);
    }

    [Fact]
    public async Task A_letter_that_does_not_arrive_in_time_expires_the_ticket()
    {
        var (db, svc, t) = await Open(nameof(A_letter_that_does_not_arrive_in_time_expires_the_ticket), ActivationRule.LetterRequired);
        t.LetterDeadline = DateTime.UtcNow.AddDays(-1); await db.SaveChangesAsync();
        Assert.Equal(1, await svc.ExpireStaleAsync(1)); await db.SaveChangesAsync();
        Assert.Equal(TicketStatus.Expired, (await db.Tickets.FirstAsync()).Status);
    }

    [Fact]
    public async Task Manager_approval_rule_and_decline_need_a_reason()
    {
        var (db, svc, t) = await Open(nameof(Manager_approval_rule_and_decline_need_a_reason), ActivationRule.ManagerApproval);
        Assert.Equal(TicketStatus.AwaitingApproval, t.Status);
        Assert.NotNull(await svc.DeclineAsync(t, " ", "mgr"));
        Assert.Null(await svc.ApproveAsync(t, "mgr")); await db.SaveChangesAsync();
        Assert.Equal(TicketStatus.Requested, t.Status);
    }

    [Fact]
    public async Task The_first_ticket_of_a_client_needs_one_confirmation_and_the_next_do_not()
    {
        var (db, svc, t) = await Open(nameof(The_first_ticket_of_a_client_needs_one_confirmation_and_the_next_do_not), ActivationRule.Automatic, firstConfirmed: false);
        Assert.Equal(TicketStatus.AwaitingApproval, t.Status);
        Assert.Null(await svc.ApproveAsync(t, "mgr")); await db.SaveChangesAsync();
        Assert.Equal(TicketStatus.Requested, t.Status);
        var client = await db.VendorClients.FirstAsync(); Assert.True(client.FirstTicketConfirmed);
        var (second, _) = await svc.CreateAsync(client, new NewTicket { Title = "again" }, "mgr");
        Assert.Equal(TicketStatus.Requested, second!.Status);
    }

    [Fact]
    public async Task Changing_the_rule_later_does_not_change_a_ticket_already_created()
    {
        var (db, svc, t) = await Open(nameof(Changing_the_rule_later_does_not_change_a_ticket_already_created), ActivationRule.LetterRequired);
        var client = await db.VendorClients.FirstAsync(); client.ActivationRule = ActivationRule.Automatic; await db.SaveChangesAsync();
        Assert.Equal(ActivationRule.LetterRequired, t.RuleUsed);
        Assert.Equal(TicketStatus.AwaitingLetter, t.Status);
        var (next, _) = await svc.CreateAsync(client, new NewTicket { Title = "new" }, "mgr");
        Assert.Equal(TicketStatus.Requested, next!.Status);        // only the new ticket follows the new rule
    }

    [Fact]
    public async Task The_status_cannot_skip_steps_and_closing_needs_the_second_report()
    {
        var (db, svc, t) = await Open(nameof(The_status_cannot_skip_steps_and_closing_needs_the_second_report));
        Assert.NotNull(await svc.AddReportAsync(t, ReportKind.Inspection, "x", "eng", null));   // not assigned yet
        Assert.NotNull(await svc.MoveAsync(t, TicketStatus.Repaired, null, "eng"));
        await Walk(svc, db, t);
        Assert.NotNull(await svc.MoveAsync(t, TicketStatus.Closed, null, "mgr"));                // repaired is not installed
        Assert.Null(await svc.AddReportAsync(t, ReportKind.Installation, "running", "eng", null)); await db.SaveChangesAsync();
        Assert.Equal(TicketStatus.Installed, t.Status);
        Assert.Null(await svc.MoveAsync(t, TicketStatus.Closed, null, "mgr")); await db.SaveChangesAsync();
        Assert.Equal(TicketStatus.Closed, t.Status); Assert.NotNull(t.ClosedAt);
    }

    [Fact]
    public async Task Every_step_is_in_the_history_and_audited()
    {
        var (db, svc, t) = await Open(nameof(Every_step_is_in_the_history_and_audited));
        await Walk(svc, db, t);
        var actions = db.TicketEvents.Select(e => e.Action).ToList();
        Assert.Contains("assigned", actions); Assert.Contains("status", actions);
        Assert.True(db.AuditLogs.Count(a => a.Action == "ticket.status") >= 2);
        Assert.Equal(1, db.TicketReports.Count());
    }

    [Fact]
    public async Task The_clock_pauses_while_waiting_for_a_part_and_resumes_after()
    {
        var (db, svc, t) = await Open(nameof(The_clock_pauses_while_waiting_for_a_part_and_resumes_after));
        Assert.Null(await svc.AssignAsync(t, "eng", "mgr"));
        Assert.Null(await svc.AddReportAsync(t, ReportKind.Inspection, "needs a board", "eng", null)); await db.SaveChangesAsync();
        Assert.Null(await svc.MoveAsync(t, TicketStatus.WaitingForPart, "out of stock", "eng")); await db.SaveChangesAsync();
        Assert.Null(t.DueAt);                                                 // paused
        Assert.False(TicketService.IsOverdue(t, DateTime.UtcNow.AddYears(1)));
        Assert.Null(await svc.MoveAsync(t, TicketStatus.Inspected, "part received", "eng")); await db.SaveChangesAsync();
        Assert.NotNull(t.DueAt);                                              // running again
    }

    [Fact]
    public async Task Waiting_for_the_client_pauses_too()
    {
        var (db, svc, t) = await Open(nameof(Waiting_for_the_client_pauses_too));
        Assert.Null(await svc.SetWaitingForClientAsync(t, true, "no access", "mgr")); await db.SaveChangesAsync();
        Assert.Null(t.DueAt);
        Assert.Null(await svc.SetWaitingForClientAsync(t, false, null, "mgr")); await db.SaveChangesAsync();
        Assert.NotNull(t.DueAt);
    }

    [Fact]
    public async Task A_ticket_past_its_due_time_is_overdue()
    {
        var (_, _, t) = await Open(nameof(A_ticket_past_its_due_time_is_overdue));
        Assert.False(TicketService.IsOverdue(t, DateTime.UtcNow));
        Assert.True(TicketService.IsOverdue(t, t.DueAt!.Value.AddMinutes(1)));
    }

    [Fact]
    public async Task Part_unavailable_puts_the_ticket_in_waiting_for_part()
    {
        var (db, svc, t) = await Open(nameof(Part_unavailable_puts_the_ticket_in_waiting_for_part));
        await svc.AssignAsync(t, "eng", "mgr"); await svc.AddReportAsync(t, ReportKind.Inspection, "x", "eng", null); await db.SaveChangesAsync();
        await svc.OnPartUnavailableAsync(t.Number, 1, "eng"); await db.SaveChangesAsync();
        Assert.Equal(TicketStatus.WaitingForPart, t.Status);
        await svc.OnPartIssuedAsync(t.Number, 1, "keeper"); await db.SaveChangesAsync();
        Assert.Equal(TicketStatus.Inspected, t.Status);
    }

    [Fact]
    public async Task Ticket_status_drives_the_hospital_device_state_and_is_audited_on_the_hospital_side()
    {
        var name = nameof(Ticket_status_drives_the_hospital_device_state_and_is_audited_on_the_hospital_side);
        var (db, svc, t) = await Open(name);
        Assert.Equal(DeviceState.Faulty, db.Devices.IgnoreQueryFilters().Single().DeviceState);
        await Walk(svc, db, t);
        Assert.Equal(DeviceState.OutForMaintenance, db.Devices.IgnoreQueryFilters().Single().DeviceState);
        await svc.AddReportAsync(t, ReportKind.Installation, "ok", "eng", null); await svc.MoveAsync(t, TicketStatus.Closed, null, "mgr"); await db.SaveChangesAsync();
        Assert.Equal(DeviceState.InService, db.Devices.IgnoreQueryFilters().Single().DeviceState);
        Assert.True(db.AuditLogs.IgnoreQueryFilters().Any(a => a.OrganizationId == 2 && a.Action == "device.state.ticket"));
    }

    [Fact]
    public async Task The_vendor_cannot_open_a_ticket_for_a_device_of_another_hospital()
    {
        var name = nameof(The_vendor_cannot_open_a_ticket_for_a_device_of_another_hospital);
        Seed(name);
        using (var s = Make(name, null)) { s.Devices.Add(new Device { Id = 30, OrganizationId = 3, InternalId = "X-1", DepartmentId = 1, DeviceTypeId = 1, BrandId = 1, Model = "M" }); s.SaveChanges(); }
        using var db = Make(name, 1);
        var (t, err) = await new TicketService(db).CreateAsync(await db.VendorClients.FirstAsync(), new NewTicket { Title = "x", HospitalDeviceId = 30 }, "mgr");
        Assert.Null(t); Assert.NotNull(err);
    }

    [Fact]
    public async Task The_vendor_ticket_snapshot_holds_only_what_it_needs()
    {
        var (_, _, t) = await Open(nameof(The_vendor_ticket_snapshot_holds_only_what_it_needs));
        Assert.Contains("M", t.DeviceDescription);
        Assert.Equal(2, t.HospitalOrganizationId); Assert.Equal(10, t.HospitalDeviceId);
    }

    [Fact]
    public async Task Another_vendor_cannot_see_the_tickets_or_clients()
    {
        var name = nameof(Another_vendor_cannot_see_the_tickets_or_clients);
        var (_, _, _) = await Open(name);
        using var other = Make(name, 3);
        Assert.Empty(other.Tickets); Assert.Empty(other.VendorClients); Assert.Empty(other.TicketEvents); Assert.Empty(other.JobTypes);
    }
}
