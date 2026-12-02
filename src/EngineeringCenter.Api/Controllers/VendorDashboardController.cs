using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using EngineeringCenter.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EngineeringCenter.Api.Controllers;

// One endpoint, one answer per role: management and IT see everything, a team lead his team, an engineer only his own
// work, and the inventory keeper only the stock.
[Authorize(Roles = "VendorIT,VendorManagement,TeamLead,FieldEngineer,VendorInventory")]
[RequireModule("dashboard")]
[ApiController]
[Route("api/vendor-dashboard")]
public class VendorDashboardController : ControllerBase
{
    private readonly AppDbContext _db;
    public VendorDashboardController(AppDbContext db) { _db = db; }
    private string? Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var now = DateTime.UtcNow; var today = DateOnly.FromDateTime(now);
        var isEng = User.IsInRole("FieldEngineer"); var isLead = User.IsInRole("TeamLead"); var isKeeper = User.IsInRole("VendorInventory");
        var showTickets = !isKeeper; var showInventory = !isEng && !isLead;
        var wide = User.IsInRole("VendorIT") || User.IsInRole("VendorManagement");

        object? tickets = null, mine = null, periodic = null, inventory = null;

        if (showTickets)
        {
            var since = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-5);
            var q = _db.Tickets.AsQueryable();
            if (isEng) q = q.Where(t => t.AssignedToUsername == Me);
            if (isLead)
            {
                var myId = await _db.Users.Where(u => u.Username == Me).Select(u => (int?)u.Id).FirstOrDefaultAsync();
                var members = await _db.Teams.Where(t => t.LeadUserId == myId).SelectMany(t => t.Members).Select(m => m.User.Username).ToListAsync();
                q = q.Where(t => t.AssignedToUsername == null || members.Contains(t.AssignedToUsername) || t.AssignedToUsername == Me);
            }
            // everything still in progress, plus what was closed in the last six months
            var raw = await q.Where(t => t.Status < TicketStatus.Closed || (t.Status == TicketStatus.Closed && t.ClosedAt >= since))
                .Select(t => new { t.Status, t.Coverage, Client = t.VendorClient.Name, t.AssignedToUsername, t.DueAt, t.ActivatedAt, t.ClosedAt, t.CreatedAt, Periodic = t.MaintenancePlanId != null }).ToListAsync();
            var rows = raw.Select(r => new TicketStatRow(r.Status, r.Coverage, r.Client, r.AssignedToUsername, r.DueAt, r.ActivatedAt, r.ClosedAt, r.CreatedAt, r.Periodic)).ToList();
            var stats = TicketStats.Compute(rows, now);
            if (isEng)
            {
                mine = new { stats.Open, stats.Overdue, stats.WaitingForPart, stats.ClosedInWindow, stats.AvgResolutionHours, stats.OnTimePercent, stats.ClosedPerMonth, stats.ByStatus };
            }
            else tickets = stats;
        }

        if (wide || isLead)
        {
            var plans = await _db.MaintenancePlans.Where(p => p.IsActive).Select(p => p.NextDueDate).ToListAsync();
            periodic = new { Active = plans.Count, Late = plans.Count(d => PlanSchedule.IsLate(d, today)), DueSoon = plans.Count(d => PlanSchedule.IsDueSoon(d, today, 30)) };
        }

        if (showInventory)
        {
            var parts = await _db.Parts.Where(p => p.IsActive).Select(p => new { p.Id, p.Name, p.PartNumber, p.MinimumQuantity }).ToListAsync();
            var onHand = await _db.StockMovements.GroupBy(m => m.PartId).Select(g => new { g.Key, Sum = g.Sum(x => x.QuantityChange) }).ToDictionaryAsync(x => x.Key, x => x.Sum);
            var low = parts.Where(p => p.MinimumQuantity > 0 && onHand.GetValueOrDefault(p.Id) < p.MinimumQuantity)
                .Select(p => new { p.Name, p.PartNumber, OnHand = onHand.GetValueOrDefault(p.Id), p.MinimumQuantity }).OrderBy(p => p.OnHand - p.MinimumQuantity).ToList();
            inventory = new
            {
                Parts = parts.Count, LowCount = low.Count, Low = low.Take(6),
                PendingRequests = await _db.PartRequests.CountAsync(r => r.Status == PartRequestStatus.Pending),
                OutOfStockRequests = await _db.PartRequests.CountAsync(r => r.Status == PartRequestStatus.OutOfStock),
                OpenPurchases = await _db.PurchaseRequests.CountAsync(p => p.Status == PurchaseRequestStatus.Open || p.Status == PurchaseRequestStatus.Ordered),
                FaultyParts = await _db.FaultyPartRecords.Where(f => !f.IsDisposed).SumAsync(f => (int?)f.Quantity) ?? 0
            };
        }

        return Ok(new { Tickets = tickets, Mine = mine, Periodic = periodic, Inventory = inventory });
    }
}
