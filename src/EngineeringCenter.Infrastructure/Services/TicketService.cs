using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Net;

namespace EngineeringCenter.Infrastructure.Services;

public class NewTicket
{
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public int? JobTypeId { get; set; }
    public int? HospitalDeviceId { get; set; }          // only for linked hospitals
    public string? DeviceDescription { get; set; }      // free text for off-platform clients
    public string? DeviceSerial { get; set; }
    public string? DeviceLocation { get; set; }
    public bool RequestedByHospital { get; set; }
    public int? MaintenancePlanId { get; set; }         // a periodic visit: contracted, so it needs no activation step
}

// All ticket rules live here. Methods only STAGE changes (ticket, history, audit, notifications,
// the hospital's device state and documents); the caller commits with ONE SaveChangesAsync.
// The service works from both sides (vendor staff and hospital staff), so every query that crosses
// organizations filters explicitly on the ticket's organization instead of relying on the tenant filter.
public class TicketService
{
    private readonly AppDbContext _db;
    public TicketService(AppDbContext db) { _db = db; }

    private static readonly TicketStatus[] Open =
        { TicketStatus.Requested, TicketStatus.Assigned, TicketStatus.Inspected, TicketStatus.WaitingForPart, TicketStatus.Repaired, TicketStatus.Installed };
    public static bool IsOpen(TicketStatus s) => Open.Contains(s);

    private static readonly Dictionary<TicketStatus, TicketStatus[]> Allowed = new()
    {
        [TicketStatus.Requested] = new[] { TicketStatus.Assigned },
        [TicketStatus.Assigned] = new[] { TicketStatus.Inspected },
        [TicketStatus.Inspected] = new[] { TicketStatus.WaitingForPart, TicketStatus.Repaired },
        [TicketStatus.WaitingForPart] = new[] { TicketStatus.Inspected, TicketStatus.Repaired },
        [TicketStatus.Repaired] = new[] { TicketStatus.Installed },
        [TicketStatus.Installed] = new[] { TicketStatus.Closed },
    };

    public async Task<VendorSettings> SettingsAsync(int vendorOrgId) =>
        await _db.VendorSettings.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.OrganizationId == vendorOrgId) ?? new VendorSettings { OrganizationId = vendorOrgId };

    public static bool IsOverdue(Ticket t, DateTime now) => IsOpen(t.Status) && t.DueAt != null && now > t.DueAt;

    private void Log(Ticket t, string? by, string action, TicketStatus? from, TicketStatus? to, string? note) =>
        _db.TicketEvents.Add(new TicketEvent { OrganizationId = t.OrganizationId, Ticket = t, ByUsername = by, Action = action, FromStatus = from, ToStatus = to, Note = note });

    private void AuditFor(int orgId, string? actor, string action, Ticket t, string? details) =>
        _db.AuditLogs.Add(new AuditLog { OrganizationId = orgId, ActorUsername = actor, Action = action, EntityType = nameof(Ticket), EntityId = t.Number, Details = details });

    // ---------------------------------------------------------------- notifications
    private async Task NotifyVendorAsync(Ticket t, string title, string? body, params UserRole[] roles)
    {
        var ids = await _db.Users.IgnoreQueryFilters().Where(u => u.OrganizationId == t.OrganizationId && u.IsActive && roles.Contains(u.Role)).Select(u => u.Id).ToListAsync();
        foreach (var id in ids) _db.Notifications.Add(new Notification { OrganizationId = t.OrganizationId, UserId = id, Title = title, Body = body, LinkPath = "/tickets" });
    }
    private async Task NotifyUserAsync(Ticket t, string username, string title, string? body)
    {
        var id = await _db.Users.IgnoreQueryFilters().Where(u => u.OrganizationId == t.OrganizationId && u.Username == username && u.IsActive).Select(u => (int?)u.Id).FirstOrDefaultAsync();
        if (id != null) _db.Notifications.Add(new Notification { OrganizationId = t.OrganizationId, UserId = id.Value, Title = title, Body = body, LinkPath = "/tickets" });
    }
    // Hospital staff who care: its admins and the engineers of the device's department.
    private async Task NotifyHospitalAsync(Ticket t, string title, string? body)
    {
        if (t.HospitalOrganizationId == null) return;
        var org = t.HospitalOrganizationId.Value;
        var deptEngineers = t.HospitalDepartmentId == null ? new List<int>() :
            await _db.UserDepartments.IgnoreQueryFilters().Where(ud => ud.User.OrganizationId == org && ud.DepartmentId == t.HospitalDepartmentId).Select(ud => ud.UserId).ToListAsync();
        var ids = await _db.Users.IgnoreQueryFilters()
            .Where(u => u.OrganizationId == org && u.IsActive && (u.Role == UserRole.Admin || u.Role == UserRole.Manager || (u.Role == UserRole.Engineer && deptEngineers.Contains(u.Id)))).Select(u => u.Id).ToListAsync();
        foreach (var id in ids) _db.Notifications.Add(new Notification { OrganizationId = org, UserId = id, Title = title, Body = body, LinkPath = "/vendor-tickets" });
    }

    // ---------------------------------------------------------------- create
    // `client` must be loaded by the caller (checking it belongs to the right vendor).
    public async Task<(Ticket? ticket, string? error)> CreateAsync(VendorClient client, NewTicket input, string? actor)
    {
        if (string.IsNullOrWhiteSpace(input.Title)) return (null, "Write what the problem is.");
        if (!client.IsActive) return (null, "This client is not active.");
        var vendorOrg = client.OrganizationId!.Value;
        var now = DateTime.UtcNow;

        // job type and its time limit
        var jobId = input.JobTypeId ?? client.DefaultJobTypeId;
        var job = jobId == null ? null : await _db.JobTypes.IgnoreQueryFilters().FirstOrDefaultAsync(j => j.Id == jobId && j.OrganizationId == vendorOrg && j.IsActive);
        if (input.JobTypeId != null && job == null) return (null, "Job type not found.");
        job ??= await _db.JobTypes.IgnoreQueryFilters().Where(j => j.OrganizationId == vendorOrg && j.IsActive).OrderBy(j => j.Id).FirstOrDefaultAsync();

        var t = new Ticket
        {
            OrganizationId = vendorOrg, VendorClient = client, VendorClientId = client.Id, JobTypeId = job?.Id,
            TimeLimitMinutes = job?.TimeLimitMinutes ?? 480, Title = input.Title.Trim(), Description = input.Description?.Trim(),
            RequestedByUsername = actor ?? "", RequestedByHospital = input.RequestedByHospital, CreatedAt = now, MaintenancePlanId = input.MaintenancePlanId,
            RuleUsed = client.ActivationRule, NeedsFirstConfirmation = !client.FirstTicketConfirmed,
            DeviceDescription = input.DeviceDescription, DeviceSerial = input.DeviceSerial, DeviceLocation = input.DeviceLocation
        };

        // a linked hospital's device: the vendor gets a snapshot of what the ticket needs, nothing more
        var coverage = TicketCoverage.OutOfContract;
        if (input.HospitalDeviceId != null)
        {
            if (client.HospitalOrganizationId == null) return (null, "This client is not linked to a hospital.");
            var hosp = client.HospitalOrganizationId.Value;
            var d = await _db.Devices.IgnoreQueryFilters().Where(x => x.Id == input.HospitalDeviceId && x.OrganizationId == hosp)
                .Select(x => new { x.Id, x.DepartmentId, Type = x.DeviceType.NameAr, Brand = x.Brand.Name, x.Model, x.Serial, Dept = x.Department.NameAr,
                    Building = x.Building != null ? x.Building.NameAr : null, Room = x.Room != null ? x.Room.Name : null, x.WarrantyEnd }).FirstOrDefaultAsync();
            if (d == null) return (null, "Device not found.");
            t.HospitalOrganizationId = hosp; t.HospitalDeviceId = d.Id; t.HospitalDepartmentId = d.DepartmentId;
            t.DeviceDescription = $"{d.Type} {d.Brand} {d.Model}".Trim();
            t.DeviceSerial = d.Serial;
            t.DeviceLocation = string.Join(" / ", new[] { d.Dept, d.Building, d.Room }.Where(x => !string.IsNullOrWhiteSpace(x)));
            var today = DateOnly.FromDateTime(now);
            if (d.WarrantyEnd != null && d.WarrantyEnd >= today) coverage = TicketCoverage.Warranty;
        }
        else if (client.HospitalOrganizationId != null) t.HospitalOrganizationId = client.HospitalOrganizationId;
        if (coverage == TicketCoverage.OutOfContract && client.Kind == ClientKind.Contract)
        {
            var today = DateOnly.FromDateTime(now);
            if ((client.ContractStart == null || client.ContractStart <= today) && (client.ContractEnd == null || client.ContractEnd >= today)) coverage = TicketCoverage.UnderContract;
        }
        t.Coverage = coverage;

        var max = await _db.Tickets.IgnoreQueryFilters().Where(x => x.OrganizationId == vendorOrg).MaxAsync(x => (int?)x.Seq) ?? 0;
        t.Seq = max + 1; t.Number = $"T-{t.Seq:000000}";
        _db.Tickets.Add(t);

        // activation: a periodic visit starts at once; otherwise the first ticket of a client needs one confirmation, then the client's rule applies
        if (input.MaintenancePlanId != null) { t.NeedsFirstConfirmation = false; await ActivateAsync(t, actor, "periodic visit"); }
        else if (t.NeedsFirstConfirmation) await ToAwaitingApprovalAsync(t, actor, "first ticket of this client");
        else if (client.ActivationRule == ActivationRule.Automatic) await ActivateAsync(t, actor, "automatic");
        else if (client.ActivationRule == ActivationRule.LetterRequired) await AwaitLetterAsync(t, actor);
        else await ToAwaitingApprovalAsync(t, actor, "manager approval rule");

        AuditFor(vendorOrg, actor, "ticket.create", t, $"client={client.Name}; rule={client.ActivationRule}; status={t.Status}");
        return (t, null);
    }

    private async Task ToAwaitingApprovalAsync(Ticket t, string? by, string why)
    {
        t.Status = TicketStatus.AwaitingApproval;
        Log(t, by, "created", null, t.Status, why);
        await NotifyVendorAsync(t, $"تذكرة بانتظار الموافقة {t.Number}", t.Title, UserRole.VendorManagement);
        await NotifyHospitalAsync(t, $"تم استلام طلبكم {t.Number}", "بانتظار موافقة الشركة");
    }

    private async Task AwaitLetterAsync(Ticket t, string? by)
    {
        t.Status = TicketStatus.AwaitingLetter;
        t.LetterDeadline = DateTime.UtcNow.AddDays(Math.Max(1, t.VendorClient.LetterExpiryDays));
        Log(t, by, "awaiting-letter", null, t.Status, $"deadline {t.LetterDeadline:yyyy-MM-dd}");
        await NotifyVendorAsync(t, $"تذكرة بانتظار خطاب {t.Number}", t.Title, UserRole.VendorManagement);
    }

    // The clock starts here, not when the ticket was created.
    private async Task ActivateAsync(Ticket t, string? by, string how)
    {
        TicketStatus? from = t.Id == 0 ? null : t.Status;   // a ticket that is not saved yet has no previous status
        var settings = await SettingsAsync(t.OrganizationId!.Value);
        var now = DateTime.UtcNow;
        t.Status = TicketStatus.Requested; t.ActivatedAt = now; t.LetterDeadline = null;
        t.RemainingMinutes = t.TimeLimitMinutes;
        t.DueAt = WorkingClock.AddWorkingMinutes(now, t.TimeLimitMinutes, settings);
        Log(t, by, "activated", from, t.Status, how);
        await NotifyVendorAsync(t, $"تذكرة جديدة {t.Number}", t.Title, UserRole.VendorManagement, UserRole.TeamLead);
        await NotifyHospitalAsync(t, $"تم تفعيل طلبكم {t.Number}", "تم قبول الطلب وبدأ العمل عليه");
        await ApplyDeviceStateAsync(t, by);
    }

    // ---------------------------------------------------------------- activation decisions
    public async Task<string?> ApproveAsync(Ticket t, string? by)
    {
        if (t.Status != TicketStatus.AwaitingApproval) return "This ticket is not waiting for approval.";
        var wasFirst = t.NeedsFirstConfirmation;
        if (wasFirst) { t.VendorClient.FirstTicketConfirmed = true; t.NeedsFirstConfirmation = false; }
        if (wasFirst && t.RuleUsed == ActivationRule.LetterRequired) { await AwaitLetterAsync(t, by); Log(t, by, "approved", TicketStatus.AwaitingApproval, t.Status, "first-ticket confirmation"); }
        else await ActivateAsync(t, by, wasFirst ? "approved (first ticket)" : "approved");
        AuditFor(t.OrganizationId!.Value, by, "ticket.approve", t, null);
        return null;
    }

    public async Task<string?> RecordLetterAsync(Ticket t, string number, DateTime? date, string? scanPath, string? by)
    {
        if (t.Status != TicketStatus.AwaitingLetter) return "This ticket is not waiting for a letter.";
        if (string.IsNullOrWhiteSpace(number)) return "Enter the letter number.";
        t.LetterNumber = number.Trim(); t.LetterDate = date; t.LetterScanPath = scanPath;
        await ActivateAsync(t, by, $"letter {t.LetterNumber}");
        AuditFor(t.OrganizationId!.Value, by, "ticket.letter", t, $"letter={t.LetterNumber}");
        return null;
    }

    public async Task<string?> DeclineAsync(Ticket t, string? reason, string? by)
    {
        if (t.Status != TicketStatus.AwaitingLetter && t.Status != TicketStatus.AwaitingApproval) return "Only a ticket that is not yet active can be declined.";
        if (string.IsNullOrWhiteSpace(reason)) return "Write the reason.";
        var from = t.Status; t.Status = TicketStatus.Declined; t.ClosedAt = DateTime.UtcNow;
        Log(t, by, "declined", from, t.Status, reason.Trim());
        AuditFor(t.OrganizationId!.Value, by, "ticket.decline", t, reason.Trim());
        await NotifyHospitalAsync(t, $"تم رفض طلبكم {t.Number}", reason.Trim());
        return null;
    }

    // Letters that did not arrive in time: the ticket expires. Run before listing tickets.
    public async Task<int> ExpireStaleAsync(int vendorOrgId)
    {
        var now = DateTime.UtcNow;
        var stale = await _db.Tickets.IgnoreQueryFilters().Include(t => t.VendorClient)
            .Where(t => t.OrganizationId == vendorOrgId && t.Status == TicketStatus.AwaitingLetter && t.LetterDeadline != null && t.LetterDeadline < now).ToListAsync();
        foreach (var t in stale)
        {
            t.Status = TicketStatus.Expired; t.ClosedAt = now;
            Log(t, "system", "expired", TicketStatus.AwaitingLetter, t.Status, "the letter did not arrive in time");
            AuditFor(vendorOrgId, "system", "ticket.expire", t, null);
            await NotifyHospitalAsync(t, $"انتهت مهلة الطلب {t.Number}", "لم يصل الخطاب في الوقت المحدد");
        }
        return stale.Count;
    }

    // ---------------------------------------------------------------- work flow
    public async Task<string?> AssignAsync(Ticket t, string username, string? by)
    {
        if (t.Status != TicketStatus.Requested && t.Status != TicketStatus.Assigned) return "A ticket can be assigned only before the inspection.";
        var eng = await _db.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.OrganizationId == t.OrganizationId && u.Username == username && u.IsActive && u.Role == UserRole.FieldEngineer);
        if (eng == null) return "Choose an active field engineer.";
        var from = t.Status; t.AssignedToUsername = eng.Username; t.Status = TicketStatus.Assigned;
        Log(t, by, "assigned", from, t.Status, eng.Username);
        AuditFor(t.OrganizationId!.Value, by, "ticket.assign", t, eng.Username);
        await NotifyUserAsync(t, eng.Username, $"تذكرة مسندة إليك {t.Number}", t.Title);
        await NotifyHospitalAsync(t, $"تم تعيين مهندس لطلبكم {t.Number}", $"المهندس: {eng.FullName ?? eng.Username}");
        await ApplyDeviceStateAsync(t, by);
        return null;
    }

    // Writing a report moves the ticket on: inspection report -> Inspected, installation report -> Installed.
    public async Task<string?> AddReportAsync(Ticket t, ReportKind kind, string text, string? by, string? webRoot)
    {
        if (string.IsNullOrWhiteSpace(text)) return "Write the report.";
        if (kind == ReportKind.Inspection && t.Status != TicketStatus.Assigned) return "The inspection report is written after the ticket is assigned.";
        if (kind == ReportKind.Installation && t.Status != TicketStatus.Repaired) return "The installed-and-running report is written after the repair.";
        var report = new TicketReport { OrganizationId = t.OrganizationId, Ticket = t, Kind = kind, Text = text.Trim(), ByUsername = by };
        _db.TicketReports.Add(report);
        AuditFor(t.OrganizationId!.Value, by, "ticket.report", t, kind.ToString());
        await CopyToHospitalAsync(t, report, webRoot);
        return await MoveAsync(t, kind == ReportKind.Inspection ? TicketStatus.Inspected : TicketStatus.Installed, kind == ReportKind.Inspection ? "inspection report" : "installation report", by);
    }

    // Generic status move with the allowed-transition table, closing rule, clock and hospital state.
    public async Task<string?> MoveAsync(Ticket t, TicketStatus to, string? note, string? by)
    {
        if (!Allowed.TryGetValue(t.Status, out var next) || !next.Contains(to)) return $"A ticket can't move from {t.Status} to {to}.";
        if (to == TicketStatus.Closed)
        {
            var hasInstall = _db.TicketReports.Local.Any(r => r.Ticket == t && r.Kind == ReportKind.Installation)
                || await _db.TicketReports.IgnoreQueryFilters().AnyAsync(r => r.TicketId == t.Id && r.Kind == ReportKind.Installation);
            if (!hasInstall) return "Closing needs the installed-and-running report.";
        }
        var from = t.Status; t.Status = to;
        if (to == TicketStatus.Closed) t.ClosedAt = DateTime.UtcNow;
        Log(t, by, "status", from, to, note);
        AuditFor(t.OrganizationId!.Value, by, "ticket.status", t, $"{from} -> {to}");
        await SyncClockAsync(t);
        if (to == TicketStatus.Closed && t.MaintenancePlanId != null) await AdvancePlanAsync(t);
        await ApplyDeviceStateAsync(t, by);
        await NotifyHospitalAsync(t, $"تحديث على طلبكم {t.Number}", StatusText(to) + (string.IsNullOrWhiteSpace(t.DelayNote) ? "" : $" — {t.DelayNote}"));
        if (to == TicketStatus.Installed) await NotifyVendorAsync(t, $"تذكرة جاهزة للإغلاق {t.Number}", t.Title, UserRole.VendorManagement, UserRole.TeamLead);
        return null;
    }

    // A finished periodic visit moves the plan to its next due date.
    private async Task AdvancePlanAsync(Ticket t)
    {
        var plan = await _db.MaintenancePlans.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == t.MaintenancePlanId && p.OrganizationId == t.OrganizationId);
        if (plan == null) return;
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        plan.NextDueDate = PlanSchedule.NextDue(plan.NextDueDate, today, plan.IntervalMonths);
        plan.LastDoneDate = today;
        AuditFor(t.OrganizationId!.Value, t.AssignedToUsername, "plan.advance", t, $"plan={plan.Id}; next={plan.NextDueDate:yyyy-MM-dd}");
    }

    public static string StatusText(TicketStatus s) => s switch
    {
        TicketStatus.Requested => "تم تفعيل الطلب", TicketStatus.Assigned => "تم تعيين مهندس", TicketStatus.Inspected => "تم الفحص وكتابة محضر الفحص",
        TicketStatus.WaitingForPart => "بانتظار قطعة غيار", TicketStatus.Repaired => "تم الإصلاح", TicketStatus.Installed => "تم التركيب والتشغيل",
        TicketStatus.Closed => "تم إغلاق الطلب", TicketStatus.Declined => "تم رفض الطلب", TicketStatus.Expired => "انتهت مهلة الطلب", _ => s.ToString()
    };

    public async Task<string?> SetWaitingForClientAsync(Ticket t, bool waiting, string? note, string? by)
    {
        if (!IsOpen(t.Status)) return "The ticket is not open.";
        if (t.IsWaitingForClient == waiting) return null;
        t.IsWaitingForClient = waiting;
        Log(t, by, waiting ? "waiting-for-client" : "client-replied", t.Status, t.Status, note);
        AuditFor(t.OrganizationId!.Value, by, "ticket.client-wait", t, waiting.ToString());
        await SyncClockAsync(t);
        return null;
    }

    public async Task<string?> SetDelayNoteAsync(Ticket t, string? note, string? by)
    {
        t.DelayNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        Log(t, by, "delay-note", t.Status, t.Status, t.DelayNote);
        AuditFor(t.OrganizationId!.Value, by, "ticket.delay-note", t, t.DelayNote);
        if (t.DelayNote != null) await NotifyHospitalAsync(t, $"ملاحظة تأخير على طلبكم {t.Number}", t.DelayNote);
        return null;
    }

    // The clock pauses while waiting for a part or the client, and resumes with what was left.
    public async Task SyncClockAsync(Ticket t)
    {
        if (!IsOpen(t.Status) || t.ActivatedAt == null) return;
        var paused = t.Status == TicketStatus.WaitingForPart || t.IsWaitingForClient;
        var settings = await SettingsAsync(t.OrganizationId!.Value);
        var now = DateTime.UtcNow;
        if (paused && t.DueAt != null)
        {
            t.RemainingMinutes = WorkingClock.WorkingMinutesBetween(now, t.DueAt.Value, settings);
            t.DueAt = null;
        }
        else if (!paused && t.DueAt == null)
            t.DueAt = WorkingClock.AddWorkingMinutes(now, t.RemainingMinutes, settings);
    }

    // ---------------------------------------------------------------- parts (called by part requests)
    public async Task OnPartUnavailableAsync(string? ticketNumber, int vendorOrgId, string? by)
    {
        var t = await FindOpenAsync(ticketNumber, vendorOrgId);
        if (t == null || t.Status != TicketStatus.Inspected) return;
        await MoveAsync(t, TicketStatus.WaitingForPart, "part out of stock", by);
    }
    public async Task OnPartIssuedAsync(string? ticketNumber, int vendorOrgId, string? by)
    {
        var t = await FindOpenAsync(ticketNumber, vendorOrgId);
        if (t == null || t.Status != TicketStatus.WaitingForPart) return;
        await MoveAsync(t, TicketStatus.Inspected, "part received", by);
    }
    private Task<Ticket?> FindOpenAsync(string? number, int vendorOrgId) =>
        string.IsNullOrWhiteSpace(number) ? Task.FromResult<Ticket?>(null)
            : _db.Tickets.IgnoreQueryFilters().Include(t => t.VendorClient).FirstOrDefaultAsync(t => t.OrganizationId == vendorOrgId && t.Number == number);

    // ---------------------------------------------------------------- the hospital's side effects
    // Ticket status drives the state of the hospital's device (only for a linked device).
    private async Task ApplyDeviceStateAsync(Ticket t, string? by)
    {
        if (t.HospitalDeviceId == null || t.HospitalOrganizationId == null || t.MaintenancePlanId != null) return;   // a routine visit does not make the device faulty
        DeviceState? target = t.Status switch
        {
            TicketStatus.Requested or TicketStatus.Assigned => DeviceState.Faulty,
            TicketStatus.Inspected or TicketStatus.WaitingForPart or TicketStatus.Repaired or TicketStatus.Installed => DeviceState.OutForMaintenance,
            TicketStatus.Closed => DeviceState.InService,
            _ => null
        };
        if (target == null) return;
        var d = await _db.Devices.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == t.HospitalDeviceId && x.OrganizationId == t.HospitalOrganizationId);
        if (d == null || d.DeviceState == DeviceState.OutOfService || d.DeviceState == target) return;
        var old = d.DeviceState; d.DeviceState = target.Value; d.UpdatedAt = DateTime.UtcNow;
        _db.AuditLogs.Add(new AuditLog { OrganizationId = t.HospitalOrganizationId, ActorUsername = by, Action = "device.state.ticket", EntityType = nameof(Device), EntityId = d.InternalId, Details = $"{old} -> {target}; vendor ticket {t.Number}" });
    }

    // Both reports are copied into the hospital's own documents as a plain HTML file.
    private async Task CopyToHospitalAsync(Ticket t, TicketReport r, string? webRoot)
    {
        if (webRoot == null || t.HospitalOrganizationId == null || t.HospitalDeviceId == null) return;
        var org = t.HospitalOrganizationId.Value;
        var d = await _db.Devices.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.Id == t.HospitalDeviceId && x.OrganizationId == org);
        if (d == null) return;
        var type = await _db.DocumentTypes.IgnoreQueryFilters().FirstOrDefaultAsync(x => x.OrganizationId == org && x.Code == "SVC");
        if (type == null) { type = new DocumentType { OrganizationId = org, Code = "SVC", NameAr = "محضر صيانة" }; _db.DocumentTypes.Add(type); }

        var title = r.Kind == ReportKind.Inspection ? "محضر فحص" : "محضر تركيب وتشغيل";
        string E(string? s) => WebUtility.HtmlEncode(s ?? "");
        var html = $"<!doctype html><html lang=\"ar\" dir=\"rtl\"><head><meta charset=\"utf-8\"><title>{E(title)} {E(t.Number)}</title></head><body>" +
                   $"<h2>{E(title)}</h2><p>رقم التذكرة: {E(t.Number)}</p><p>الجهاز: {E(d.InternalId)} — {E(t.DeviceDescription)}</p>" +
                   $"<p>المهندس: {E(r.ByUsername)} — {r.At:yyyy-MM-dd HH:mm} UTC</p><hr><pre style=\"white-space:pre-wrap;font-family:inherit\">{E(r.Text)}</pre></body></html>";
        var folder = Path.Combine(webRoot, "uploads", org.ToString(), d.InternalId);
        Directory.CreateDirectory(folder);
        var fileName = $"{t.Number}-{(r.Kind == ReportKind.Inspection ? "inspection" : "installation")}-{Guid.NewGuid().ToString("N")[..6]}.html";
        await File.WriteAllTextAsync(Path.Combine(folder, fileName), html);

        var doc = new Document
        {
            OrganizationId = org, InternalId = $"DOC-{Guid.NewGuid().ToString()[..8].ToUpper()}", DepartmentId = d.DepartmentId, DeviceId = d.Id,
            DocumentType = type, FilePath = $"/uploads/{org}/{d.InternalId}/{fileName}", OriginalFileName = fileName,
            DisplayNameAr = $"{d.InternalId} - {title} {t.Number}"
        };
        _db.Documents.Add(doc);
        _db.AuditLogs.Add(new AuditLog { OrganizationId = org, ActorUsername = r.ByUsername, Action = "document.from-vendor", EntityType = nameof(Document), EntityId = doc.InternalId, Details = $"{title} {t.Number}" });
    }
}
