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

// The hospital side of the link to a maintenance vendor: it creates an invitation code (its acceptance);
// the vendor redeems the code (its acceptance). Only then is the link active.
[Authorize(Roles = "Admin,Manager")]
[RequireManagement]
[RequireModule("externalService")]
[ApiController]
[Route("api/hospital-links")]
public class HospitalLinksController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ITenantProvider _tenant;
    public HospitalLinksController(AppDbContext db, ITenantProvider tenant) { _db = db; _tenant = tenant; }
    private string? Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var me = _tenant.OrganizationId!.Value;
        var now = DateTime.UtcNow;
        var rows = await _db.VendorHospitalLinks.Where(l => l.HospitalOrganizationId == me).OrderByDescending(l => l.CreatedAt).Select(l => new
        {
            l.Id, l.Code, Kind = (int)l.Kind, l.ContractStart, l.ContractEnd, Status = (int)l.Status, l.CreatedAt, l.ExpiresAt, Expired = l.Status == LinkStatus.Invited && l.ExpiresAt < now,
            VendorName = _db.Organizations.Where(o => o.Id == l.VendorOrganizationId).Select(o => o.Name).FirstOrDefault()
        }).ToListAsync();
        return Ok(rows);
    }

    [HttpPost]
    public async Task<IActionResult> Invite([FromBody] CreateInviteRequest dto)
    {
        var me = _tenant.OrganizationId!.Value;
        if (dto.Kind != 0 && dto.Kind != 1) return BadRequest("Invalid kind.");
        if (dto.Kind == 0 && (dto.ContractStart == null || dto.ContractEnd == null || dto.ContractEnd < dto.ContractStart)) return BadRequest("A contract needs valid start and end dates.");
        var link = new VendorHospitalLink
        {
            HospitalOrganizationId = me, Kind = (ClientKind)dto.Kind, ContractStart = dto.Kind == 0 ? dto.ContractStart : null, ContractEnd = dto.Kind == 0 ? dto.ContractEnd : null,
            CreatedBy = Me, ExpiresAt = DateTime.UtcNow.AddDays(14),
            Code = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(4)) + "-" + Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(2))
        };
        _db.VendorHospitalLinks.Add(link);
        _db.Audit(Me, "link.invite", nameof(VendorHospitalLink), link.Code, $"kind={link.Kind}");
        await _db.SaveChangesAsync();
        return Ok(new { link.Id, link.Code });
    }

    [HttpPost("{id:int}/end")]
    public async Task<IActionResult> End(int id)
    {
        var me = _tenant.OrganizationId!.Value;
        var link = await _db.VendorHospitalLinks.FirstOrDefaultAsync(l => l.Id == id && l.HospitalOrganizationId == me);
        if (link == null) return NotFound("Link not found.");
        if (link.Status == LinkStatus.Ended) return BadRequest("Already ended.");
        link.Status = LinkStatus.Ended;
        if (link.VendorClientId != null)
        {
            var client = await _db.VendorClients.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == link.VendorClientId && c.OrganizationId == link.VendorOrganizationId);
            if (client != null) { client.HospitalOrganizationId = null; client.Kind = ClientKind.OffPlatform; }
        }
        _db.Audit(Me, "link.end", nameof(VendorHospitalLink), link.Code, "ended by the hospital");
        if (link.VendorOrganizationId != null)
            _db.AuditLogs.Add(new AuditLog { OrganizationId = link.VendorOrganizationId, ActorUsername = Me, Action = "link.ended-by-hospital", EntityType = nameof(VendorHospitalLink), EntityId = link.Code });
        await _db.SaveChangesAsync();
        return Ok();
    }
}
