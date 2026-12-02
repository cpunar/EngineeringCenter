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

// The vendor's clients and the link to hospitals. The activation rule is set by the vendor only.
[Authorize(Roles = "VendorManagement,VendorIT,TeamLead")]
[RequireModule("tickets")]
[ApiController]
[Route("api/vendor-clients")]
public class VendorClientsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ITenantProvider _tenant;
    public VendorClientsController(AppDbContext db, ITenantProvider tenant) { _db = db; _tenant = tenant; }
    private string? Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    [HttpGet]
    public async Task<IActionResult> List()
    {
        var rows = await _db.VendorClients.OrderBy(c => c.Name).Select(c => new
        {
            c.Id, c.Name, Kind = (int)c.Kind, Rule = (int)c.ActivationRule, c.LetterExpiryDays, c.DefaultJobTypeId, c.ContractStart, c.ContractEnd, c.Notes, c.IsActive,
            c.FirstTicketConfirmed, Linked = c.HospitalOrganizationId != null,
            HospitalName = _db.Organizations.Where(o => o.Id == c.HospitalOrganizationId).Select(o => o.Name).FirstOrDefault()
        }).ToListAsync();
        return Ok(rows);
    }

    private string? Validate(SaveVendorClientRequest dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name)) return "The name is required.";
        if (!Enum.IsDefined(typeof(ActivationRule), dto.ActivationRule)) return "Invalid activation rule.";
        if (dto.LetterExpiryDays < 1 || dto.LetterExpiryDays > 365) return "The letter expiry must be between 1 and 365 days.";
        return null;
    }

    [Authorize(Roles = "VendorManagement,VendorIT")]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SaveVendorClientRequest dto)
    {
        var err = Validate(dto); if (err != null) return BadRequest(err);
        var name = dto.Name.Trim();
        if (await _db.VendorClients.AnyAsync(c => c.Name == name)) return BadRequest("A client with this name already exists.");
        // a client created by hand is off-platform; linking to a hospital happens through an invitation code
        var c = new VendorClient { Name = name, Kind = ClientKind.OffPlatform, ActivationRule = (ActivationRule)dto.ActivationRule, LetterExpiryDays = dto.LetterExpiryDays, DefaultJobTypeId = dto.DefaultJobTypeId, Notes = dto.Notes };
        _db.VendorClients.Add(c);
        _db.Audit(Me, "client.create", nameof(VendorClient), name, $"rule={c.ActivationRule}");
        await _db.SaveChangesAsync();
        return Ok(new { c.Id });
    }

    [Authorize(Roles = "VendorManagement,VendorIT")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] SaveVendorClientRequest dto)
    {
        var c = await _db.VendorClients.FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound("Client not found.");
        var err = Validate(dto); if (err != null) return BadRequest(err);
        var name = dto.Name.Trim();
        if (await _db.VendorClients.AnyAsync(x => x.Name == name && x.Id != id)) return BadRequest("A client with this name already exists.");
        var newRule = (ActivationRule)dto.ActivationRule;
        // a rule change affects only NEW tickets (each ticket keeps the rule it was created with); every change is logged
        if (newRule != c.ActivationRule || dto.LetterExpiryDays != c.LetterExpiryDays)
            _db.Audit(Me, "client.rule", nameof(VendorClient), c.Name, $"{c.ActivationRule}/{c.LetterExpiryDays}d -> {newRule}/{dto.LetterExpiryDays}d");
        c.Name = name; c.ActivationRule = newRule; c.LetterExpiryDays = dto.LetterExpiryDays; c.DefaultJobTypeId = dto.DefaultJobTypeId; c.Notes = dto.Notes; c.IsActive = dto.IsActive;
        _db.Audit(Me, "client.update", nameof(VendorClient), c.Name, $"active={c.IsActive}");
        await _db.SaveChangesAsync();
        return Ok();
    }

    // The vendor accepts a hospital's invitation. It links the code to a client (existing or new).
    [Authorize(Roles = "VendorManagement,VendorIT")]
    [HttpPost("redeem")]
    public async Task<IActionResult> Redeem([FromBody] RedeemLinkRequest dto)
    {
        var vendorOrg = _tenant.OrganizationId!.Value;
        var code = (dto.Code ?? "").Trim().ToUpperInvariant();
        var link = await _db.VendorHospitalLinks.FirstOrDefaultAsync(l => l.Code == code && l.Status == LinkStatus.Invited);
        if (link == null || link.ExpiresAt < DateTime.UtcNow) return BadRequest("The code is wrong or has expired.");
        var hospital = await _db.Organizations.FirstOrDefaultAsync(o => o.Id == link.HospitalOrganizationId && o.Type == OrganizationType.Hospital && o.IsActive);
        if (hospital == null) return BadRequest("The hospital is not available.");
        if (await _db.VendorClients.AnyAsync(c => c.HospitalOrganizationId == hospital.Id)) return BadRequest("This hospital is already linked to one of your clients.");

        VendorClient? client;
        if (dto.VendorClientId != null)
        {
            client = await _db.VendorClients.FirstOrDefaultAsync(c => c.Id == dto.VendorClientId);
            if (client == null) return NotFound("Client not found.");
        }
        else
        {
            var name = string.IsNullOrWhiteSpace(dto.NewClientName) ? hospital.Name : dto.NewClientName.Trim();
            if (await _db.VendorClients.AnyAsync(c => c.Name == name)) return BadRequest("A client with this name already exists. Choose it from the list.");
            client = new VendorClient { Name = name };
            _db.VendorClients.Add(client);
        }
        client.HospitalOrganizationId = hospital.Id; client.Kind = link.Kind; client.ContractStart = link.ContractStart; client.ContractEnd = link.ContractEnd;
        await _db.SaveChangesAsync();                                  // the client needs its id for the link

        link.VendorOrganizationId = vendorOrg; link.VendorClientId = client.Id; link.Status = LinkStatus.Active; link.RedeemedBy = Me; link.RedeemedAt = DateTime.UtcNow;
        _db.Audit(Me, "link.accept", nameof(VendorHospitalLink), link.Code, $"hospital={hospital.Name}; kind={link.Kind}");
        _db.AuditLogs.Add(new AuditLog { OrganizationId = hospital.Id, ActorUsername = Me, Action = "link.accepted-by-vendor", EntityType = nameof(VendorHospitalLink), EntityId = link.Code, Details = $"client={client.Name}" });
        await _db.SaveChangesAsync();
        return Ok(new { client.Id });
    }

    [Authorize(Roles = "VendorManagement,VendorIT")]
    [HttpPost("{id:int}/unlink")]
    public async Task<IActionResult> Unlink(int id)
    {
        var c = await _db.VendorClients.FirstOrDefaultAsync(x => x.Id == id);
        if (c == null || c.HospitalOrganizationId == null) return NotFound("Linked client not found.");
        var hospitalId = c.HospitalOrganizationId.Value;
        var link = await _db.VendorHospitalLinks.FirstOrDefaultAsync(l => l.VendorClientId == c.Id && l.Status == LinkStatus.Active);
        if (link != null) link.Status = LinkStatus.Ended;
        c.HospitalOrganizationId = null; c.Kind = ClientKind.OffPlatform;
        _db.Audit(Me, "link.end", nameof(VendorClient), c.Name, "ended by the vendor");
        _db.AuditLogs.Add(new AuditLog { OrganizationId = hospitalId, ActorUsername = Me, Action = "link.ended-by-vendor", EntityType = nameof(VendorHospitalLink), EntityId = link?.Code, Details = c.Name });
        await _db.SaveChangesAsync();
        return Ok();
    }
}
