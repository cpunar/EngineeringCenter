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

// Periodic maintenance plans of the vendor. Management creates and edits; management and team leads open visits.
[Authorize(Roles = "VendorManagement,VendorIT,TeamLead")]
[RequireModule("plans")]
[ApiController]
[Route("api/maintenance-plans")]
public class MaintenancePlansController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly PeriodicMaintenanceService _plans;
    private readonly TicketService _tickets;
    private readonly ITenantProvider _tenant;
    public MaintenancePlansController(AppDbContext db, PeriodicMaintenanceService plans, TicketService tickets, ITenantProvider tenant) { _db = db; _plans = plans; _tickets = tickets; _tenant = tenant; }
    private string? Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? filter)
    {
        if (await _plans.RunAsync(_tenant.OrganizationId!.Value, Today) > 0) await _db.SaveChangesAsync();
        var today = Today;
        var rows = await _db.MaintenancePlans.Include(p => p.VendorClient).OrderBy(p => p.NextDueDate).ToListAsync();
        var ids = rows.Select(r => r.Id).ToList();
        var openVisits = await _db.Tickets.Where(t => t.MaintenancePlanId != null && ids.Contains(t.MaintenancePlanId.Value) && t.Status >= TicketStatus.Requested && t.Status <= TicketStatus.Installed)
            .Select(t => new { PlanId = t.MaintenancePlanId!.Value, t.Id, t.Number, Status = (int)t.Status }).ToListAsync();
        var list = rows.Select(p =>
        {
            var visit = openVisits.FirstOrDefault(v => v.PlanId == p.Id);
            return new
            {
                p.Id, p.VendorClientId, ClientName = p.VendorClient.Name, p.DeviceDescription, p.DeviceSerial, p.DeviceLocation, p.IntervalMonths, p.NextDueDate, p.LastDoneDate, p.ReminderLeadDays, p.Notes, p.IsActive,
                Linked = p.HospitalDeviceId != null, IsLate = p.IsActive && PlanSchedule.IsLate(p.NextDueDate, today), IsDueSoon = p.IsActive && PlanSchedule.IsDueSoon(p.NextDueDate, today, p.ReminderLeadDays),
                OpenVisit = visit == null ? null : new { visit.Id, visit.Number, visit.Status }
            };
        });
        list = filter switch { "late" => list.Where(x => x.IsLate), "soon" => list.Where(x => x.IsDueSoon), _ => list };
        return Ok(list.ToList());
    }

    [Authorize(Roles = "VendorManagement")]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SavePlanRequest dto)
    {
        var client = await _db.VendorClients.FirstOrDefaultAsync(c => c.Id == dto.VendorClientId);
        if (client == null) return NotFound("Client not found.");
        var (plan, err) = await _plans.CreateAsync(client, new NewPlan { DeviceInternalId = dto.DeviceInternalId, DeviceDescription = dto.DeviceDescription, DeviceSerial = dto.DeviceSerial,
            DeviceLocation = dto.DeviceLocation, IntervalMonths = dto.IntervalMonths, NextDueDate = dto.NextDueDate, ReminderLeadDays = dto.ReminderLeadDays, Notes = dto.Notes }, Me);
        if (err != null) return BadRequest(err);
        await _db.SaveChangesAsync();
        return Ok(new { plan!.Id });
    }

    [Authorize(Roles = "VendorManagement")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] SavePlanRequest dto)
    {
        var p = await _db.MaintenancePlans.FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return NotFound("Plan not found.");
        if (dto.IntervalMonths < 1 || dto.IntervalMonths > 24) return BadRequest("The interval must be between 1 and 24 months.");
        if (dto.ReminderLeadDays < 0 || dto.ReminderLeadDays > 90) return BadRequest("The reminder lead must be between 0 and 90 days.");
        // the client and the linked device never change; the schedule, notes and description do
        _db.Audit(Me, "plan.update", nameof(MaintenancePlan), p.DeviceDescription, $"every {p.IntervalMonths}->{dto.IntervalMonths}; due {p.NextDueDate:yyyy-MM-dd}->{dto.NextDueDate:yyyy-MM-dd}; active={dto.IsActive}");
        p.IntervalMonths = dto.IntervalMonths; p.ReminderLeadDays = dto.ReminderLeadDays; p.Notes = dto.Notes; p.IsActive = dto.IsActive;
        if (dto.NextDueDate != p.NextDueDate) { p.NextDueDate = dto.NextDueDate; p.ReminderSentForDue = null; p.LateNotifiedForDue = null; }
        if (p.HospitalDeviceId == null)
        {
            if (!string.IsNullOrWhiteSpace(dto.DeviceDescription)) p.DeviceDescription = dto.DeviceDescription.Trim();
            p.DeviceSerial = dto.DeviceSerial; p.DeviceLocation = dto.DeviceLocation;
        }
        await _db.SaveChangesAsync();
        return Ok();
    }

    [Authorize(Roles = "VendorManagement,TeamLead")]
    [HttpPost("{id:int}/open-visit")]
    public async Task<IActionResult> OpenVisit(int id)
    {
        var p = await _db.MaintenancePlans.Include(x => x.VendorClient).FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return NotFound("Plan not found.");
        var (t, err) = await _plans.OpenVisitAsync(p, _tickets, Me);
        if (err != null) return BadRequest(err);
        _db.Audit(Me, "plan.visit", nameof(MaintenancePlan), p.DeviceDescription, $"ticket={t!.Number}");
        await _db.SaveChangesAsync();
        return Ok(new { t.Id, t.Number });
    }
}
