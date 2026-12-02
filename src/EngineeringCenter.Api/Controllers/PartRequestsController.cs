using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Api.Dtos;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using EngineeringCenter.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EngineeringCenter.Api.Controllers;

// Engineers ask for parts; the inventory keeper issues or rejects. If the stock is short, the request
// becomes "out of stock", a purchase request is opened and the keeper is notified.
[Authorize(Roles = "VendorInventory,VendorIT,VendorManagement,TeamLead,FieldEngineer")]
[RequireModule("inventory")]
[ApiController]
[Route("api/[controller]")]
public class PartRequestsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly InventoryService _stock;
    private readonly TicketService _tickets;
    private readonly Application.Tenancy.ITenantProvider _tenant;
    public PartRequestsController(AppDbContext db, InventoryService stock, TicketService tickets, Application.Tenancy.ITenantProvider tenant) { _db = db; _stock = stock; _tickets = tickets; _tenant = tenant; }
    private string? Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
    private bool IsEngineer => User.IsInRole("FieldEngineer");

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? status)
    {
        var q = _db.PartRequests.AsQueryable();
        if (IsEngineer) q = q.Where(r => r.RequestedByUsername == Me);     // an engineer sees only his own
        if (status != null) q = q.Where(r => (int)r.Status == status);
        return Ok(await q.OrderByDescending(r => r.CreatedAt).Take(300).Select(r => new
        {
            r.Id, r.PartId, PartNumber = r.Part.PartNumber, PartName = r.Part.Name, r.Part.TracksSerials, r.Quantity, r.RequestedByUsername, r.TicketNumber, r.Note,
            Status = (int)r.Status, r.CreatedAt, r.DecidedByUsername, r.DecidedAt, r.DecisionNote
        }).ToListAsync());
    }

    [Authorize(Roles = "FieldEngineer")]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreatePartRequestRequest dto)
    {
        if (dto.Quantity < 1) return BadRequest("Quantity must be at least 1.");
        var part = await _db.Parts.FirstOrDefaultAsync(p => p.Id == dto.PartId && p.IsActive);
        if (part == null) return NotFound("Part not found.");

        var req = new PartRequest { PartId = part.Id, Quantity = dto.Quantity, RequestedByUsername = Me!, TicketNumber = dto.TicketNumber, Note = dto.Note };
        var onHand = await _stock.OnHandAsync(part.Id);
        if (onHand < dto.Quantity)
        {
            req.Status = PartRequestStatus.OutOfStock;
            _db.PartRequests.Add(req);
            await _db.SaveChangesAsync();               // need the request id for the purchase request
            _db.PurchaseRequests.Add(new PurchaseRequest { PartId = part.Id, Quantity = dto.Quantity - onHand, PartRequestId = req.Id, CreatedByUsername = Me, Note = $"طلب قطعة غير متوفرة للتذكرة {dto.TicketNumber}" });
            await _stock.NotifyInventoryAsync($"قطعة غير متوفرة: {part.Name}", $"المطلوب {dto.Quantity} والمتوفر {onHand}");
            _db.Audit(Me, "partrequest.outofstock", nameof(PartRequest), req.Id, $"part={part.PartNumber}; qty={dto.Quantity}; onHand={onHand}");
            await _tickets.OnPartUnavailableAsync(dto.TicketNumber, _tenant.OrganizationId!.Value, Me);   // the ticket waits for the part
            await _db.SaveChangesAsync();
        }
        else
        {
            _db.PartRequests.Add(req);
            await _stock.NotifyInventoryAsync($"طلب قطعة جديد: {part.Name}", $"الكمية {dto.Quantity} من {Me}");
            _db.Audit(Me, "partrequest.create", nameof(PartRequest), part.PartNumber, $"qty={dto.Quantity}; ticket={dto.TicketNumber}");
            await _db.SaveChangesAsync();
        }
        return Ok(new { req.Id, Status = (int)req.Status });
    }

    // Issue the part (also used for a request that was out of stock once the stock has arrived).
    [Authorize(Roles = "VendorInventory")]
    [HttpPost("{id:int}/issue")]
    public async Task<IActionResult> Issue(int id, [FromBody] DecidePartRequestRequest dto)
    {
        var req = await _db.PartRequests.Include(r => r.Part).FirstOrDefaultAsync(r => r.Id == id);
        if (req == null) return NotFound("Request not found.");
        if (req.Status != PartRequestStatus.Pending && req.Status != PartRequestStatus.OutOfStock) return BadRequest("This request was already decided.");

        var error = await _stock.IssueAsync(req.Part, req.Quantity, dto.Serials, req.RequestedByUsername, req.TicketNumber, req.Id, Me);
        if (error != null) return BadRequest(error);
        req.Status = PartRequestStatus.Issued; req.DecidedByUsername = Me; req.DecidedAt = DateTime.UtcNow; req.DecisionNote = dto.Note;
        _db.Audit(Me, "partrequest.issue", nameof(PartRequest), req.Id, $"part={req.Part.PartNumber}; qty={req.Quantity}; to={req.RequestedByUsername}");
        await _tickets.OnPartIssuedAsync(req.TicketNumber, _tenant.OrganizationId!.Value, Me);
        await _db.SaveChangesAsync();
        return Ok();
    }

    [Authorize(Roles = "VendorInventory")]
    [HttpPost("{id:int}/reject")]
    public async Task<IActionResult> Reject(int id, [FromBody] DecidePartRequestRequest dto)
    {
        var req = await _db.PartRequests.FirstOrDefaultAsync(r => r.Id == id);
        if (req == null) return NotFound("Request not found.");
        if (req.Status != PartRequestStatus.Pending && req.Status != PartRequestStatus.OutOfStock) return BadRequest("This request was already decided.");
        if (string.IsNullOrWhiteSpace(dto.Note)) return BadRequest("Write the reason for rejecting.");
        req.Status = PartRequestStatus.Rejected; req.DecidedByUsername = Me; req.DecidedAt = DateTime.UtcNow; req.DecisionNote = dto.Note;
        _db.Audit(Me, "partrequest.reject", nameof(PartRequest), req.Id, dto.Note);
        await _db.SaveChangesAsync();
        return Ok();
    }

    [Authorize(Roles = "FieldEngineer")]
    [HttpPost("{id:int}/cancel")]
    public async Task<IActionResult> Cancel(int id)
    {
        var req = await _db.PartRequests.FirstOrDefaultAsync(r => r.Id == id && r.RequestedByUsername == Me);
        if (req == null) return NotFound("Request not found.");
        if (req.Status != PartRequestStatus.Pending && req.Status != PartRequestStatus.OutOfStock) return BadRequest("This request was already decided.");
        req.Status = PartRequestStatus.Cancelled; req.DecidedAt = DateTime.UtcNow;
        _db.Audit(Me, "partrequest.cancel", nameof(PartRequest), req.Id, null);
        await _db.SaveChangesAsync();
        return Ok();
    }
}
