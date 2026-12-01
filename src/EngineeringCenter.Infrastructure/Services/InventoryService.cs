using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EngineeringCenter.Infrastructure.Services;

// Every stock change goes through here. Stock is a ledger: the quantity on hand is the SUM of
// the movements and is never edited. Each method only STAGES its changes (movements, serials,
// audit rows, alerts); the caller commits with ONE SaveChangesAsync, so a change and its audit
// row are saved together or not at all.
public class InventoryService
{
    private readonly AppDbContext _db;
    public InventoryService(AppDbContext db) { _db = db; }

    public async Task<int> OnHandAsync(int partId) =>
        await _db.StockMovements.Where(m => m.PartId == partId).SumAsync(m => (int?)m.QuantityChange) ?? 0;

    private static List<string> Clean(IEnumerable<string>? serials) =>
        (serials ?? Array.Empty<string>()).Select(s => s?.Trim() ?? "").Where(s => s.Length > 0).ToList();

    // ---- receive ----
    public async Task<string?> ReceiveAsync(Part part, int quantity, IEnumerable<string>? serials, string? actor, string? note)
    {
        if (quantity < 1) return "Quantity must be at least 1.";
        var before = await OnHandAsync(part.Id);

        if (part.TracksSerials)
        {
            var list = Clean(serials);
            if (list.Count != quantity || list.Distinct().Count() != list.Count) return "Enter one distinct serial number per unit.";
            var existing = await _db.PartSerials.Where(s => s.PartId == part.Id && list.Contains(s.SerialNumber)).Select(s => s.SerialNumber).ToListAsync();
            if (existing.Count > 0) return "Serial number already registered: " + string.Join(", ", existing);
            foreach (var sn in list)
            {
                _db.PartSerials.Add(new PartSerial { PartId = part.Id, SerialNumber = sn, Status = PartSerialStatus.InStock });
                _db.StockMovements.Add(new StockMovement { PartId = part.Id, Type = StockMovementType.In, QuantityChange = 1, ByUsername = actor, SerialNumber = sn, Note = note });
            }
        }
        else
            _db.StockMovements.Add(new StockMovement { PartId = part.Id, Type = StockMovementType.In, QuantityChange = quantity, ByUsername = actor, Note = note });

        _db.Audit(actor, "stock.in", nameof(Part), part.Id, $"part={part.PartNumber}; qty={quantity}");
        await AlertIfCrossedAsync(part, before, before + quantity);
        return null;
    }

    // ---- issue (out) ----
    public async Task<string?> IssueAsync(Part part, int quantity, IEnumerable<string>? serials, string takenBy, string? ticket, int? requestId, string? actor)
    {
        if (quantity < 1) return "Quantity must be at least 1.";
        if (string.IsNullOrWhiteSpace(takenBy)) return "Say who takes the part.";
        var before = await OnHandAsync(part.Id);
        if (before < quantity) return $"Not enough stock (available {before}).";

        if (part.TracksSerials)
        {
            var list = Clean(serials);
            if (list.Count != quantity || list.Distinct().Count() != list.Count) return "Choose one distinct serial number per unit.";
            var rows = await _db.PartSerials.Where(s => s.PartId == part.Id && list.Contains(s.SerialNumber) && s.Status == PartSerialStatus.InStock).ToListAsync();
            if (rows.Count != list.Count) return "Some serial numbers are not in stock.";
            foreach (var r in rows)
            {
                r.Status = PartSerialStatus.Issued;
                _db.StockMovements.Add(new StockMovement { PartId = part.Id, Type = StockMovementType.Out, QuantityChange = -1, ByUsername = actor, TakenByUsername = takenBy, TicketNumber = ticket, PartRequestId = requestId, SerialNumber = r.SerialNumber });
            }
        }
        else
            _db.StockMovements.Add(new StockMovement { PartId = part.Id, Type = StockMovementType.Out, QuantityChange = -quantity, ByUsername = actor, TakenByUsername = takenBy, TicketNumber = ticket, PartRequestId = requestId });

        _db.Audit(actor, "stock.out", nameof(Part), part.Id, $"part={part.PartNumber}; qty={quantity}; takenBy={takenBy}; ticket={ticket}");
        await AlertIfCrossedAsync(part, before, before - quantity);
        return null;
    }

    // ---- return: unused parts go back to stock, faulty parts are recorded separately ----
    public async Task<string?> ReturnAsync(Part part, int unusedQty, int faultyQty, IEnumerable<string>? unusedSerials,
        IEnumerable<string>? faultySerials, string returnedBy, string? ticket, string? actor, string? note)
    {
        if (unusedQty < 0 || faultyQty < 0 || unusedQty + faultyQty < 1) return "Enter the unused and/or faulty quantity.";
        var before = await OnHandAsync(part.Id);

        if (part.TracksSerials)
        {
            var unused = Clean(unusedSerials); var faulty = Clean(faultySerials);
            if (unused.Count != unusedQty || faulty.Count != faultyQty) return "Enter one serial number per unit.";
            var all = unused.Concat(faulty).ToList();
            if (all.Distinct().Count() != all.Count) return "A serial number is listed twice.";
            var rows = await _db.PartSerials.Where(s => s.PartId == part.Id && all.Contains(s.SerialNumber) && s.Status == PartSerialStatus.Issued).ToListAsync();
            if (rows.Count != all.Count) return "Only issued serial numbers can be returned.";
            foreach (var r in rows)
            {
                if (unused.Contains(r.SerialNumber))
                {
                    r.Status = PartSerialStatus.InStock;
                    _db.StockMovements.Add(new StockMovement { PartId = part.Id, Type = StockMovementType.Return, QuantityChange = 1, ByUsername = actor, TakenByUsername = returnedBy, TicketNumber = ticket, SerialNumber = r.SerialNumber, Note = note });
                }
                else
                {
                    r.Status = PartSerialStatus.Faulty;
                    _db.FaultyPartRecords.Add(new FaultyPartRecord { PartId = part.Id, Quantity = 1, SerialNumber = r.SerialNumber, TicketNumber = ticket, ReturnedByUsername = returnedBy, RecordedByUsername = actor, Note = note });
                }
            }
        }
        else
        {
            if (unusedQty > 0)
                _db.StockMovements.Add(new StockMovement { PartId = part.Id, Type = StockMovementType.Return, QuantityChange = unusedQty, ByUsername = actor, TakenByUsername = returnedBy, TicketNumber = ticket, Note = note });
            if (faultyQty > 0)
                _db.FaultyPartRecords.Add(new FaultyPartRecord { PartId = part.Id, Quantity = faultyQty, TicketNumber = ticket, ReturnedByUsername = returnedBy, RecordedByUsername = actor, Note = note });
        }

        _db.Audit(actor, "stock.return", nameof(Part), part.Id, $"part={part.PartNumber}; unused={unusedQty}; faulty={faultyQty}; by={returnedBy}; ticket={ticket}");
        await AlertIfCrossedAsync(part, before, before + unusedQty);
        return null;
    }

    // ---- adjustment (a counted difference; needs a reason) ----
    public async Task<string?> AdjustAsync(Part part, int delta, string? reason, string? actor)
    {
        if (part.TracksSerials) return "Parts with serial numbers are adjusted by receiving or returning serials.";
        if (delta == 0) return "The difference can't be zero.";
        if (string.IsNullOrWhiteSpace(reason)) return "A reason is required.";
        var before = await OnHandAsync(part.Id);
        if (before + delta < 0) return $"The stock can't go below zero (available {before}).";

        _db.StockMovements.Add(new StockMovement { PartId = part.Id, Type = StockMovementType.Adjustment, QuantityChange = delta, ByUsername = actor, Note = reason.Trim() });
        _db.Audit(actor, "stock.adjust", nameof(Part), part.Id, $"part={part.PartNumber}; change={delta}; reason={reason.Trim()}");
        await AlertIfCrossedAsync(part, before, before + delta);
        return null;
    }

    // ---- alerts ----
    // Fires once when the stock crosses from "at or above the minimum" to "below the minimum".
    public async Task AlertIfCrossedAsync(Part part, int before, int after)
    {
        if (part.MinimumQuantity > 0 && before >= part.MinimumQuantity && after < part.MinimumQuantity)
            await NotifyInventoryAsync($"المخزون أقل من الحد الأدنى: {part.Name}", $"المتوفر {after} والحد الأدنى {part.MinimumQuantity}");
    }

    public async Task NotifyInventoryAsync(string title, string? body)
    {
        var ids = await _db.Users.Where(u => u.IsActive && u.Role == UserRole.VendorInventory).Select(u => u.Id).ToListAsync();
        foreach (var id in ids)
            _db.Notifications.Add(new Notification { UserId = id, Title = title, Body = body, LinkPath = "/inventory" });
    }
}
