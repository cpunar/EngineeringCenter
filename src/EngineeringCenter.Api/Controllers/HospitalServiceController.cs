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

// What a hospital sees and does about its vendors' tickets. The tickets live in the vendor's data, so every
// query here filters on the hospital's own organization explicitly, and returns only what the hospital may see.
[Authorize(Roles = "Admin,Engineer,Manager")]
[RequireManagement]
[RequireModule("externalService")]
[ApiController]
[Route("api/hospital-service")]
public class HospitalServiceController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly TicketService _svc;
    private readonly ITenantProvider _tenant;
    public HospitalServiceController(AppDbContext db, TicketService svc, ITenantProvider tenant) { _db = db; _svc = svc; _tenant = tenant; }
    private string? Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    // Small summary for the hospital dashboard.
    [HttpGet("summary")]
    public async Task<IActionResult> Summary()
    {
        var me = _tenant.OrganizationId!.Value;
        var q = await VisibleAsync(me);
        var rows = await q.Select(t => new { t.Status, t.DueAt }).ToListAsync();
        var now = DateTime.UtcNow;
        var open = rows.Where(r => r.Status >= TicketStatus.Requested && r.Status <= TicketStatus.Installed).ToList();
        var links = await _db.VendorHospitalLinks.CountAsync(l => l.HospitalOrganizationId == me && l.Status == LinkStatus.Active);
        var today = DateOnly.FromDateTime(now);
        var lateVisits = await _db.MaintenancePlans.IgnoreQueryFilters().CountAsync(p => p.IsActive && p.HospitalDeviceId != null && p.VendorClient.HospitalOrganizationId == me && p.NextDueDate < today);
        return Ok(new { Linked = links, Open = open.Count, Overdue = open.Count(r => r.DueAt != null && now > r.DueAt), LateVisits = lateVisits });
    }

    [HttpGet("vendors")]
    public async Task<IActionResult> Vendors()
    {
        var me = _tenant.OrganizationId!.Value;
        return Ok(await _db.VendorHospitalLinks.Where(l => l.HospitalOrganizationId == me && l.Status == LinkStatus.Active).Select(l => new
        {
            LinkId = l.Id, Kind = (int)l.Kind, l.ContractStart, l.ContractEnd, VendorName = _db.Organizations.Where(o => o.Id == l.VendorOrganizationId).Select(o => o.Name).FirstOrDefault()
        }).ToListAsync());
    }

    private IQueryable<Ticket> Mine(int me) => _db.Tickets.IgnoreQueryFilters().Where(t => t.HospitalOrganizationId == me);

    // an engineer sees only tickets of devices in his own departments
    private async Task<IQueryable<Ticket>> VisibleAsync(int me)
    {
        var q = Mine(me);
        if ((User.IsInRole("Admin") || User.IsInRole("Manager"))) return q;
        var depts = await _db.UserDepartments.Where(ud => ud.User.Username == Me).Select(ud => ud.DepartmentId).ToListAsync();
        return q.Where(t => t.HospitalDepartmentId != null && depts.Contains(t.HospitalDepartmentId.Value));
    }

    [HttpGet("tickets")]
    public async Task<IActionResult> Tickets()
    {
        var me = _tenant.OrganizationId!.Value;
        var q = await VisibleAsync(me);
        var rows = await q.OrderByDescending(t => t.CreatedAt).Take(200).Select(t => new
        {
            t.Id, t.Number, Status = (int)t.Status, t.Title, t.DeviceDescription, t.DeviceSerial, t.HospitalDeviceId, t.CreatedAt, t.ActivatedAt, t.ClosedAt, Coverage = (int)t.Coverage,
            t.AssignedToUsername, EngineerName = _db.Users.IgnoreQueryFilters().Where(u => u.OrganizationId == t.OrganizationId && u.Username == t.AssignedToUsername).Select(u => u.FullName ?? u.Username).FirstOrDefault(),
            t.DelayNote, t.DueAt, VendorName = _db.Organizations.Where(o => o.Id == t.OrganizationId).Select(o => o.Name).FirstOrDefault(), t.RequestedByHospital
        }).ToListAsync();
        var now = DateTime.UtcNow;
        return Ok(rows.Select(r => new { r.Id, r.Number, r.Status, r.Title, r.DeviceDescription, r.DeviceSerial, r.HospitalDeviceId, r.CreatedAt, r.ActivatedAt, r.ClosedAt, r.Coverage,
            r.EngineerName, r.DelayNote, r.VendorName, r.RequestedByHospital, IsOverdue = r.DueAt != null && now > r.DueAt && r.Status >= 2 && r.Status <= 7 }));
    }

    // the history the hospital may see: status steps only (no internal notes)
    [HttpGet("tickets/{id:int}/history")]
    public async Task<IActionResult> History(int id)
    {
        var me = _tenant.OrganizationId!.Value;
        var q = await VisibleAsync(me);
        if (!await q.AnyAsync(t => t.Id == id)) return NotFound("Ticket not found.");
        return Ok(await _db.TicketEvents.IgnoreQueryFilters().Where(e => e.TicketId == id && e.ToStatus != null && e.FromStatus != e.ToStatus).OrderBy(e => e.At)
            .Select(e => new { e.At, To = (int?)e.ToStatus }).ToListAsync());
    }

    // The vendor's periodic maintenance plans for this hospital's devices.
    [HttpGet("plans")]
    public async Task<IActionResult> Plans()
    {
        var me = _tenant.OrganizationId!.Value;
        var q = _db.MaintenancePlans.IgnoreQueryFilters().Where(p => p.IsActive && p.HospitalDeviceId != null && p.VendorClient.HospitalOrganizationId == me);
        if (!(User.IsInRole("Admin") || User.IsInRole("Manager")))
        {
            var depts = await _db.UserDepartments.Where(ud => ud.User.Username == Me).Select(ud => ud.DepartmentId).ToListAsync();
            q = q.Where(p => p.HospitalDepartmentId != null && depts.Contains(p.HospitalDepartmentId.Value));
        }
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var rows = await q.OrderBy(p => p.NextDueDate).Select(p => new
        {
            p.Id, p.DeviceDescription, p.DeviceSerial, p.IntervalMonths, p.NextDueDate, p.LastDoneDate,
            VendorName = _db.Organizations.Where(o => o.Id == p.OrganizationId).Select(o => o.Name).FirstOrDefault()
        }).ToListAsync();
        return Ok(rows.Select(r => new { r.Id, r.DeviceDescription, r.DeviceSerial, r.IntervalMonths, r.NextDueDate, r.LastDoneDate, r.VendorName, IsLate = r.NextDueDate < today }));
    }

    [HttpPost("tickets")]
    public async Task<IActionResult> Request([FromBody] HospitalTicketRequest dto)
    {
        var me = _tenant.OrganizationId!.Value;
        var link = await _db.VendorHospitalLinks.FirstOrDefaultAsync(l => l.Id == dto.LinkId && l.HospitalOrganizationId == me && l.Status == LinkStatus.Active);
        if (link == null || link.VendorClientId == null) return NotFound("The vendor link was not found or is not active.");
        var client = await _db.VendorClients.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == link.VendorClientId && c.OrganizationId == link.VendorOrganizationId && c.HospitalOrganizationId == me);
        if (client == null) return NotFound("The vendor link was not found or is not active.");

        // the device must be one this person may use (the normal tenant filter and department rules apply on the hospital side)
        var allowed = await AccessRules.AllowedDepartmentIdsAsync(_db, User);
        var dev = await _db.Devices.Where(d => d.Id == dto.DeviceId && (allowed == null || allowed.Contains(d.DepartmentId))).Select(d => d.Id).FirstOrDefaultAsync();
        if (dev == 0) return NotFound("Device not found.");

        var (t, err) = await _svc.CreateAsync(client, new NewTicket { Title = dto.Title, Description = dto.Description, HospitalDeviceId = dev, RequestedByHospital = true }, Me);
        if (err != null) return BadRequest(err);
        await _db.SaveChangesAsync();
        return Ok(new { t!.Id, t.Number, Status = (int)t.Status });
    }
}
