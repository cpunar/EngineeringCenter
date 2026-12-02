using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Api.Dtos;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Application.Tenancy;
using EngineeringCenter.Infrastructure.Persistence;
using EngineeringCenter.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EngineeringCenter.Api.Controllers;

// Vendor service tickets. A field engineer sees his own, a team lead his team's, the rest see all.
[Authorize(Roles = "VendorManagement,VendorIT,TeamLead,FieldEngineer")]
[RequireModule("tickets")]
[ApiController]
[Route("api/tickets")]
public class TicketsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly TicketService _svc;
    private readonly ITenantProvider _tenant;
    public TicketsController(AppDbContext db, TicketService svc, ITenantProvider tenant) { _db = db; _svc = svc; _tenant = tenant; }
    private string? Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    private bool IsEngineer => User.IsInRole("FieldEngineer");
    private bool IsLead => User.IsInRole("TeamLead");
    private string WebRoot => Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");

    private async Task<IQueryable<Ticket>> ScopeAsync(IQueryable<Ticket> q)
    {
        if (IsEngineer) return q.Where(t => t.AssignedToUsername == Me);
        if (IsLead)
        {
            var myId = await _db.Users.Where(u => u.Username == Me).Select(u => (int?)u.Id).FirstOrDefaultAsync();
            var members = await _db.Teams.Where(t => t.LeadUserId == myId).SelectMany(t => t.Members).Select(m => m.User.Username).ToListAsync();
            return q.Where(t => t.AssignedToUsername == null || members.Contains(t.AssignedToUsername) || t.AssignedToUsername == Me);
        }
        return q;
    }

    private IQueryable<Ticket> One(int id) => _db.Tickets.Include(t => t.VendorClient).Where(t => t.Id == id);
    private async Task<Ticket?> LoadAsync(int id) => await (await ScopeAsync(One(id))).FirstOrDefaultAsync();
    // an engineer may work only on tickets assigned to him
    private bool CanWork(Ticket t) => !IsEngineer || t.AssignedToUsername == Me;

    private static object Row(Ticket t, DateTime now) => new
    {
        t.Id, t.Number, Status = (int)t.Status, Coverage = (int)t.Coverage, t.Title, ClientName = t.VendorClient.Name, t.AssignedToUsername, t.DueAt,
        IsOverdue = TicketService.IsOverdue(t, now), t.IsWaitingForClient, t.DelayNote, t.DeviceDescription, t.DeviceSerial, t.DeviceLocation, t.CreatedAt, t.ActivatedAt, t.LetterDeadline,
        t.RequestedByHospital, IsPeriodic = t.MaintenancePlanId != null, t.NeedsFirstConfirmation, Rule = (int)t.RuleUsed
    };

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? status, [FromQuery] int? clientId, [FromQuery] bool overdueOnly = false, [FromQuery] string? q = null)
    {
        if (await _svc.ExpireStaleAsync(_tenant.OrganizationId!.Value) > 0) await _db.SaveChangesAsync();
        var query = await ScopeAsync(_db.Tickets.Include(t => t.VendorClient).AsQueryable());
        if (status != null) query = query.Where(t => (int)t.Status == status);
        if (clientId != null) query = query.Where(t => t.VendorClientId == clientId);
        if (!string.IsNullOrWhiteSpace(q)) query = query.Where(t => t.Number.Contains(q) || t.Title.Contains(q) || (t.DeviceDescription != null && t.DeviceDescription.Contains(q)));
        var rows = await query.OrderByDescending(t => t.CreatedAt).Take(300).ToListAsync();
        var now = DateTime.UtcNow;
        var list = rows.Select(t => Row(t, now));
        if (overdueOnly) list = rows.Where(t => TicketService.IsOverdue(t, now)).Select(t => Row(t, now));
        return Ok(list.ToList());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Get(int id)
    {
        var t = await LoadAsync(id);
        if (t == null) return NotFound("Ticket not found.");
        var events = await _db.TicketEvents.Where(e => e.TicketId == id).OrderBy(e => e.At).ThenBy(e => e.Id)
            .Select(e => new { e.At, e.ByUsername, e.Action, From = (int?)e.FromStatus, To = (int?)e.ToStatus, e.Note }).ToListAsync();
        var reports = await _db.TicketReports.Where(r => r.TicketId == id).OrderBy(r => r.At).Select(r => new { r.Id, Kind = (int)r.Kind, r.Text, r.ByUsername, r.At }).ToListAsync();
        var parts = await _db.PartRequests.Where(p => p.TicketNumber == t.Number).OrderBy(p => p.CreatedAt)
            .Select(p => new { p.Id, PartName = p.Part.Name, p.Quantity, Status = (int)p.Status }).ToListAsync();
        return Ok(new { Ticket = Row(t, DateTime.UtcNow), t.Description, t.LetterNumber, t.LetterDate, t.LetterScanPath, t.RequestedByUsername, t.RemainingMinutes, t.TimeLimitMinutes, Events = events, Reports = reports, Parts = parts });
    }

    [Authorize(Roles = "VendorManagement,TeamLead")]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateTicketRequest dto)
    {
        var client = await _db.VendorClients.FirstOrDefaultAsync(c => c.Id == dto.VendorClientId);
        if (client == null) return NotFound("Client not found.");
        var (t, err) = await _svc.CreateAsync(client, new NewTicket { Title = dto.Title, Description = dto.Description, JobTypeId = dto.JobTypeId, HospitalDeviceId = dto.HospitalDeviceId,
            DeviceDescription = dto.DeviceDescription, DeviceSerial = dto.DeviceSerial, DeviceLocation = dto.DeviceLocation }, Me);
        if (err != null) return BadRequest(err);
        await _db.SaveChangesAsync();
        return Ok(new { t!.Id, t.Number, Status = (int)t.Status });
    }

    private async Task<IActionResult> Do(int id, Func<Ticket, Task<string?>> action, bool engineerAllowed = false)
    {
        var t = await LoadAsync(id);
        if (t == null) return NotFound("Ticket not found.");
        if (IsEngineer && !(engineerAllowed && CanWork(t))) return Forbid();
        var err = await action(t);
        if (err != null) return BadRequest(err);
        await _db.SaveChangesAsync();
        return Ok();
    }

    [Authorize(Roles = "VendorManagement")]
    [HttpPost("{id:int}/approve")]
    public Task<IActionResult> Approve(int id) => Do(id, t => _svc.ApproveAsync(t, Me));

    [Authorize(Roles = "VendorManagement")]
    [HttpPost("{id:int}/decline")]
    public Task<IActionResult> Decline(int id, [FromBody] DeclineTicketRequest dto) => Do(id, t => _svc.DeclineAsync(t, dto.Reason, Me));

    [Authorize(Roles = "VendorManagement")]
    [HttpPost("{id:int}/letter")]
    public async Task<IActionResult> Letter(int id, [FromForm] string number, [FromForm] DateTime? date, IFormFile? file)
    {
        string? path = null;
        if (file != null && file.Length > 0)
        {
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!new[] { ".pdf", ".jpg", ".jpeg", ".png" }.Contains(ext)) return BadRequest("The letter scan must be a PDF or an image.");
            if (file.Length > 10 * 1024 * 1024) return BadRequest("The file is too large (10 MB max).");
            var org = _tenant.OrganizationId!.Value;
            var folder = Path.Combine(WebRoot, "uploads", $"vendor-{org}", "letters");
            Directory.CreateDirectory(folder);
            var name = $"{Guid.NewGuid():N}{ext}";
            await using (var fs = System.IO.File.Create(Path.Combine(folder, name))) await file.CopyToAsync(fs);
            path = $"/uploads/vendor-{org}/letters/{name}";
        }
        return await Do(id, t => _svc.RecordLetterAsync(t, number, date, path, Me));
    }

    [Authorize(Roles = "VendorManagement,TeamLead")]
    [HttpPost("{id:int}/assign")]
    public Task<IActionResult> Assign(int id, [FromBody] AssignTicketRequest dto) => Do(id, t => _svc.AssignAsync(t, dto.Username, Me));

    [HttpPost("{id:int}/inspection")]
    public Task<IActionResult> Inspection(int id, [FromBody] TicketTextRequest dto) => Do(id, t => _svc.AddReportAsync(t, ReportKind.Inspection, dto.Text ?? "", Me, WebRoot), engineerAllowed: true);

    [HttpPost("{id:int}/installation")]
    public Task<IActionResult> Installation(int id, [FromBody] TicketTextRequest dto) => Do(id, t => _svc.AddReportAsync(t, ReportKind.Installation, dto.Text ?? "", Me, WebRoot), engineerAllowed: true);

    // waiting for part, repaired, closed (closing is for the office, and needs the second report)
    [HttpPost("{id:int}/status")]
    public Task<IActionResult> Status(int id, [FromBody] TicketMoveRequest dto)
    {
        var to = (TicketStatus)dto.Status;
        if (to != TicketStatus.WaitingForPart && to != TicketStatus.Repaired && to != TicketStatus.Closed) return Task.FromResult<IActionResult>(BadRequest("This status can't be set directly."));
        if (to == TicketStatus.Closed && IsEngineer) return Task.FromResult<IActionResult>(Forbid());
        return Do(id, t => _svc.MoveAsync(t, to, dto.Note, Me), engineerAllowed: true);
    }

    [HttpPost("{id:int}/client-wait")]
    public Task<IActionResult> ClientWait(int id, [FromBody] TicketWaitRequest dto) => Do(id, t => _svc.SetWaitingForClientAsync(t, dto.Waiting, dto.Note, Me), engineerAllowed: true);

    [HttpPost("{id:int}/delay-note")]
    public Task<IActionResult> DelayNote(int id, [FromBody] TicketTextRequest dto) => Do(id, t => _svc.SetDelayNoteAsync(t, dto.Text, Me), engineerAllowed: true);

    [HttpGet("engineers")]
    [Authorize(Roles = "VendorManagement,TeamLead")]
    public async Task<IActionResult> Engineers() =>
        Ok(await _db.Users.Where(u => u.IsActive && u.Role == UserRole.FieldEngineer).OrderBy(u => u.FullName ?? u.Username).Select(u => new { u.Username, u.FullName }).ToListAsync());
}
