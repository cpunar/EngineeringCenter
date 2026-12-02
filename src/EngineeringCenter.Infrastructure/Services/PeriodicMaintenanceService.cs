using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EngineeringCenter.Infrastructure.Services;

public class NewPlan
{
    public string? DeviceInternalId { get; set; }       // a contracted hospital's device, by its internal id
    public string? DeviceDescription { get; set; }
    public string? DeviceSerial { get; set; }
    public string? DeviceLocation { get; set; }
    public int IntervalMonths { get; set; } = 3;
    public DateOnly NextDueDate { get; set; }
    public int ReminderLeadDays { get; set; } = 14;
    public string? Notes { get; set; }
}

// Periodic (for example quarterly) visits. Like the other services it only STAGES changes; the caller saves once.
// RunAsync is called by the daily worker and also when the plans screen is opened.
public class PeriodicMaintenanceService
{
    private readonly AppDbContext _db;
    public PeriodicMaintenanceService(AppDbContext db) { _db = db; }

    public async Task<(MaintenancePlan? plan, string? error)> CreateAsync(VendorClient client, NewPlan input, string? actor)
    {
        if (!client.IsActive) return (null, "This client is not active.");
        if (input.IntervalMonths < 1 || input.IntervalMonths > 24) return (null, "The interval must be between 1 and 24 months.");
        if (input.ReminderLeadDays < 0 || input.ReminderLeadDays > 90) return (null, "The reminder lead must be between 0 and 90 days.");
        var plan = new MaintenancePlan
        {
            OrganizationId = client.OrganizationId, VendorClient = client, VendorClientId = client.Id, IntervalMonths = input.IntervalMonths,
            NextDueDate = input.NextDueDate, ReminderLeadDays = input.ReminderLeadDays, Notes = input.Notes,
            DeviceDescription = input.DeviceDescription?.Trim() ?? "", DeviceSerial = input.DeviceSerial, DeviceLocation = input.DeviceLocation
        };

        // Only a contracted, linked hospital's device can be tied to the plan, and only by the id the contract gives the vendor.
        if (!string.IsNullOrWhiteSpace(input.DeviceInternalId))
        {
            if (client.Kind != ClientKind.Contract || client.HospitalOrganizationId == null) return (null, "A hospital device can be chosen only for a client linked by contract.");
            var hosp = client.HospitalOrganizationId.Value; var id = input.DeviceInternalId.Trim();
            var d = await _db.Devices.IgnoreQueryFilters().Where(x => x.OrganizationId == hosp && x.InternalId == id)
                .Select(x => new { x.Id, x.DepartmentId, Type = x.DeviceType.NameAr, Brand = x.Brand.Name, x.Model, x.Serial, Dept = x.Department.NameAr,
                    Building = x.Building != null ? x.Building.NameAr : null, Room = x.Room != null ? x.Room.Name : null }).FirstOrDefaultAsync();
            if (d == null) return (null, "No device with this id in the hospital.");
            plan.HospitalDeviceId = d.Id; plan.HospitalDepartmentId = d.DepartmentId;
            plan.DeviceDescription = $"{d.Type} {d.Brand} {d.Model}".Trim(); plan.DeviceSerial = d.Serial;
            plan.DeviceLocation = string.Join(" / ", new[] { d.Dept, d.Building, d.Room }.Where(x => !string.IsNullOrWhiteSpace(x)));
        }
        if (string.IsNullOrWhiteSpace(plan.DeviceDescription)) return (null, "Describe the device.");
        _db.MaintenancePlans.Add(plan);
        _db.AuditLogs.Add(new AuditLog { OrganizationId = client.OrganizationId, ActorUsername = actor, Action = "plan.create", EntityType = nameof(MaintenancePlan), EntityId = plan.DeviceDescription,
            Details = $"client={client.Name}; every {plan.IntervalMonths} months; first due {plan.NextDueDate:yyyy-MM-dd}" });
        return (plan, null);
    }

    // Reminders and late alerts, each sent once per due date.
    public async Task<int> RunAsync(int vendorOrgId, DateOnly today)
    {
        var plans = await _db.MaintenancePlans.IgnoreQueryFilters().Include(p => p.VendorClient)
            .Where(p => p.OrganizationId == vendorOrgId && p.IsActive && p.VendorClient.IsActive).ToListAsync();
        var sent = 0;
        foreach (var p in plans)
        {
            if (PlanSchedule.IsLate(p.NextDueDate, today))
            {
                if (p.LateNotifiedForDue == p.NextDueDate) continue;
                p.LateNotifiedForDue = p.NextDueDate; p.ReminderSentForDue = p.NextDueDate;
                await NotifyAsync(p, $"صيانة دورية متأخرة: {p.DeviceDescription}", $"{p.VendorClient.Name} — كان الموعد {p.NextDueDate:yyyy-MM-dd}");
                sent++;
            }
            else if (PlanSchedule.IsDueSoon(p.NextDueDate, today, p.ReminderLeadDays) && p.ReminderSentForDue != p.NextDueDate)
            {
                p.ReminderSentForDue = p.NextDueDate;
                await NotifyAsync(p, $"صيانة دورية قريبة: {p.DeviceDescription}", $"{p.VendorClient.Name} — الموعد {p.NextDueDate:yyyy-MM-dd}");
                sent++;
            }
        }
        return sent;
    }

    private async Task NotifyAsync(MaintenancePlan p, string title, string body)
    {
        var org = p.OrganizationId!.Value;
        var vendorUsers = await _db.Users.IgnoreQueryFilters().Where(u => u.OrganizationId == org && u.IsActive && (u.Role == UserRole.VendorManagement || u.Role == UserRole.TeamLead)).Select(u => u.Id).ToListAsync();
        foreach (var id in vendorUsers) _db.Notifications.Add(new Notification { OrganizationId = org, UserId = id, Title = title, Body = body, LinkPath = "/plans" });

        var hosp = p.VendorClient.HospitalOrganizationId;
        if (hosp == null || p.HospitalDeviceId == null) return;
        var deptEngineers = p.HospitalDepartmentId == null ? new List<int>() :
            await _db.UserDepartments.IgnoreQueryFilters().Where(ud => ud.User.OrganizationId == hosp && ud.DepartmentId == p.HospitalDepartmentId).Select(ud => ud.UserId).ToListAsync();
        var staff = await _db.Users.IgnoreQueryFilters().Where(u => u.OrganizationId == hosp && u.IsActive && (u.Role == UserRole.Admin || u.Role == UserRole.Manager || (u.Role == UserRole.Engineer && deptEngineers.Contains(u.Id)))).Select(u => u.Id).ToListAsync();
        foreach (var id in staff) _db.Notifications.Add(new Notification { OrganizationId = hosp, UserId = id, Title = title, Body = body, LinkPath = "/vendor-tickets" });
    }

    // A visit is an ordinary ticket (activated at once), so it follows the same flow and reports.
    public async Task<(Ticket? ticket, string? error)> OpenVisitAsync(MaintenancePlan plan, TicketService tickets, string? actor)
    {
        var open = await _db.Tickets.IgnoreQueryFilters().AnyAsync(t => t.OrganizationId == plan.OrganizationId && t.MaintenancePlanId == plan.Id
            && (t.Status == TicketStatus.Requested || t.Status == TicketStatus.Assigned || t.Status == TicketStatus.Inspected || t.Status == TicketStatus.WaitingForPart || t.Status == TicketStatus.Repaired || t.Status == TicketStatus.Installed));
        if (open) return (null, "There is already an open visit for this plan.");
        if (!plan.IsActive) return (null, "The plan is not active.");
        var client = plan.VendorClient ?? await _db.VendorClients.IgnoreQueryFilters().FirstAsync(c => c.Id == plan.VendorClientId && c.OrganizationId == plan.OrganizationId);
        var (t, err) = await tickets.CreateAsync(client, new NewTicket
        {
            Title = $"زيارة صيانة دورية — {plan.DeviceDescription}", Description = plan.Notes, MaintenancePlanId = plan.Id,
            HospitalDeviceId = plan.HospitalDeviceId, DeviceDescription = plan.DeviceDescription, DeviceSerial = plan.DeviceSerial, DeviceLocation = plan.DeviceLocation
        }, actor);
        return (t, err);
    }
}
