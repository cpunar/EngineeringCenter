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

[Authorize(Roles = "VendorInventory,VendorIT,VendorManagement")]
[RequireModule("inventory")]
[ApiController]
[Route("api/[controller]")]
public class PurchaseRequestsController : ControllerBase
{
    private readonly AppDbContext _db;
    public PurchaseRequestsController(AppDbContext db) { _db = db; }
    private string? Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool openOnly = false) =>
        Ok(await _db.PurchaseRequests.Where(p => !openOnly || p.Status == PurchaseRequestStatus.Open || p.Status == PurchaseRequestStatus.Ordered)
            .OrderByDescending(p => p.CreatedAt).Take(300)
            .Select(p => new { p.Id, p.PartId, PartNumber = p.Part.PartNumber, PartName = p.Part.Name, p.Quantity, Status = (int)p.Status, p.PartRequestId, p.CreatedByUsername, p.CreatedAt, p.Note }).ToListAsync());

    [Authorize(Roles = "VendorInventory")]
    [HttpPost("{id:int}/status")]
    public async Task<IActionResult> SetStatus(int id, [FromBody] SetPurchaseStatusRequest dto)
    {
        var p = await _db.PurchaseRequests.FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return NotFound("Purchase request not found.");
        if (dto.Status < 1 || dto.Status > 3) return BadRequest("Invalid status.");
        if (p.Status == PurchaseRequestStatus.Received || p.Status == PurchaseRequestStatus.Cancelled) return BadRequest("This request is closed.");
        p.Status = (PurchaseRequestStatus)dto.Status;
        _db.Audit(Me, "purchase.status", nameof(PurchaseRequest), p.Id, $"status={p.Status}");
        await _db.SaveChangesAsync();
        return Ok();
    }
}
