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
using ExcelDataReader;

namespace EngineeringCenter.Api.Controllers;

// Vendor spare-parts stock. Reading: inventory, IT, management, team leads, field engineers.
// Writing: the inventory keeper only. Quantities are never edited, only added to the ledger.
[Authorize(Roles = "VendorInventory,VendorIT,VendorManagement,TeamLead,FieldEngineer")]
[RequireModule("inventory")]
[ApiController]
[Route("api/[controller]")]
public class InventoryController : ControllerBase
{
    private const string Keeper = "VendorInventory";
    private readonly AppDbContext _db;
    private readonly InventoryService _stock;
    public InventoryController(AppDbContext db, InventoryService stock) { _db = db; _stock = stock; }
    private string? Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    private async Task<Dictionary<int, int>> OnHandMapAsync() =>
        await _db.StockMovements.GroupBy(m => m.PartId).Select(g => new { g.Key, Sum = g.Sum(x => x.QuantityChange) })
            .ToDictionaryAsync(x => x.Key, x => x.Sum);

    [HttpGet("parts")]
    public async Task<IActionResult> Parts([FromQuery] string? q, [FromQuery] bool lowOnly = false)
    {
        var parts = await _db.Parts.Where(p => string.IsNullOrEmpty(q) || p.PartNumber.Contains(q) || p.Name.Contains(q)).OrderBy(p => p.Name).ToListAsync();
        var map = await OnHandMapAsync();
        var rows = parts.Select(p =>
        {
            var onHand = map.GetValueOrDefault(p.Id);
            return new { p.Id, p.PartNumber, p.Name, p.Description, p.MinimumQuantity, p.TracksSerials, p.IsActive, OnHand = onHand, IsLow = p.MinimumQuantity > 0 && onHand < p.MinimumQuantity };
        });
        if (lowOnly) rows = rows.Where(r => r.IsLow);
        return Ok(rows.ToList());
    }

    // People a part can be issued to (the keeper can't read the user list).
    [Authorize(Roles = Keeper)]
    [HttpGet("people")]
    public async Task<IActionResult> People() =>
        Ok(await _db.Users.Where(u => u.IsActive).OrderBy(u => u.FullName ?? u.Username).Select(u => new { u.Id, u.Username, u.FullName }).ToListAsync());

    [HttpGet("low-stock")]
    public Task<IActionResult> Low() => Parts(null, true);

    [Authorize(Roles = Keeper)]
    [HttpPost("parts")]
    public async Task<IActionResult> CreatePart([FromBody] SavePartRequest dto)
    {
        if (string.IsNullOrWhiteSpace(dto.PartNumber) || string.IsNullOrWhiteSpace(dto.Name)) return BadRequest("Part number and name are required.");
        if (dto.MinimumQuantity < 0) return BadRequest("The minimum can't be negative.");
        var number = dto.PartNumber.Trim();
        if (await _db.Parts.AnyAsync(p => p.PartNumber == number)) return BadRequest("This part number already exists.");
        var part = new Part { PartNumber = number, Name = dto.Name.Trim(), Description = dto.Description, MinimumQuantity = dto.MinimumQuantity, TracksSerials = dto.TracksSerials, CreatedByUsername = Me };
        _db.Parts.Add(part);
        _db.Audit(Me, "part.create", nameof(Part), number, $"name={part.Name}; min={part.MinimumQuantity}");
        await _db.SaveChangesAsync();
        return Ok(new { part.Id });
    }

    [Authorize(Roles = Keeper)]
    [HttpPut("parts/{id:int}")]
    public async Task<IActionResult> UpdatePart(int id, [FromBody] SavePartRequest dto)
    {
        var part = await _db.Parts.FirstOrDefaultAsync(p => p.Id == id);
        if (part == null) return NotFound("Part not found.");
        if (string.IsNullOrWhiteSpace(dto.Name)) return BadRequest("The name is required.");
        if (dto.MinimumQuantity < 0) return BadRequest("The minimum can't be negative.");
        part.Name = dto.Name.Trim(); part.Description = dto.Description; part.MinimumQuantity = dto.MinimumQuantity; part.IsActive = dto.IsActive;
        // the part number and the serial tracking never change (stock history depends on them)
        _db.Audit(Me, "part.update", nameof(Part), part.PartNumber, $"min={part.MinimumQuantity}; active={part.IsActive}");
        await _db.SaveChangesAsync();
        return Ok();
    }

    [HttpGet("parts/{id:int}/serials")]
    public async Task<IActionResult> Serials(int id) =>
        Ok(await _db.PartSerials.Where(s => s.PartId == id).OrderBy(s => s.SerialNumber).Select(s => new { s.SerialNumber, Status = (int)s.Status }).ToListAsync());

    // The ledger: every movement, newest first.
    [HttpGet("movements")]
    public async Task<IActionResult> Movements([FromQuery] int? partId, [FromQuery] int? type, [FromQuery] string? ticket, [FromQuery] string? user,
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int take = 200)
    {
        var q = _db.StockMovements.AsQueryable();
        if (partId != null) q = q.Where(m => m.PartId == partId);
        if (type != null) q = q.Where(m => (int)m.Type == type);
        if (!string.IsNullOrWhiteSpace(ticket)) q = q.Where(m => m.TicketNumber == ticket);
        if (!string.IsNullOrWhiteSpace(user)) q = q.Where(m => m.TakenByUsername == user || m.ByUsername == user);
        if (from != null) q = q.Where(m => m.At >= from);
        if (to != null) q = q.Where(m => m.At < to.Value.Date.AddDays(1));
        var rows = await q.OrderByDescending(m => m.At).ThenByDescending(m => m.Id).Take(Math.Clamp(take, 1, 1000))
            .Select(m => new { m.Id, m.At, Type = (int)m.Type, m.QuantityChange, m.PartId, PartNumber = m.Part.PartNumber, PartName = m.Part.Name, m.ByUsername, m.TakenByUsername, m.TicketNumber, m.SerialNumber, m.Note }).ToListAsync();
        return Ok(rows);
    }

    private async Task<(Part? part, IActionResult? error)> LoadPart(int id)
    {
        var part = await _db.Parts.FirstOrDefaultAsync(p => p.Id == id);
        return part == null ? (null, NotFound("Part not found.")) : (part, null);
    }

    [Authorize(Roles = Keeper)]
    [HttpPost("in")]
    public async Task<IActionResult> StockIn([FromBody] StockInRequest dto)
    {
        var (part, nf) = await LoadPart(dto.PartId); if (part == null) return nf!;
        var error = await _stock.ReceiveAsync(part, dto.Quantity, dto.Serials, Me, dto.Note);
        if (error != null) return BadRequest(error);
        await _db.SaveChangesAsync();
        return Ok();
    }

    [Authorize(Roles = Keeper)]
    [HttpPost("out")]
    public async Task<IActionResult> StockOut([FromBody] StockOutRequest dto)
    {
        var (part, nf) = await LoadPart(dto.PartId); if (part == null) return nf!;
        var taker = await _db.Users.FirstOrDefaultAsync(u => u.Username == dto.TakenBy && u.IsActive);   // same organization by the query filter
        if (taker == null) return BadRequest("The person taking the part was not found.");
        var error = await _stock.IssueAsync(part, dto.Quantity, dto.Serials, taker.Username, dto.TicketNumber, null, Me);
        if (error != null) return BadRequest(error);
        await _db.SaveChangesAsync();
        return Ok();
    }

    [Authorize(Roles = Keeper)]
    [HttpPost("return")]
    public async Task<IActionResult> Return([FromBody] StockReturnRequest dto)
    {
        var (part, nf) = await LoadPart(dto.PartId); if (part == null) return nf!;
        var who = await _db.Users.FirstOrDefaultAsync(u => u.Username == dto.ReturnedBy);
        if (who == null) return BadRequest("The person returning the part was not found.");
        var error = await _stock.ReturnAsync(part, dto.UnusedQuantity, dto.FaultyQuantity, dto.UnusedSerials, dto.FaultySerials, who.Username, dto.TicketNumber, Me, dto.Note);
        if (error != null) return BadRequest(error);
        await _db.SaveChangesAsync();
        return Ok();
    }

    [Authorize(Roles = Keeper)]
    [HttpPost("adjust")]
    public async Task<IActionResult> Adjust([FromBody] StockAdjustRequest dto)
    {
        var (part, nf) = await LoadPart(dto.PartId); if (part == null) return nf!;
        var error = await _stock.AdjustAsync(part, dto.Change, dto.Reason, Me);
        if (error != null) return BadRequest(error);
        await _db.SaveChangesAsync();
        return Ok();
    }

    // ---- faulty parts (kept apart from stock) ----
    [HttpGet("faulty")]
    public async Task<IActionResult> Faulty([FromQuery] bool includeDisposed = false) =>
        Ok(await _db.FaultyPartRecords.Where(f => includeDisposed || !f.IsDisposed).OrderByDescending(f => f.At)
            .Select(f => new { f.Id, f.At, f.Quantity, f.SerialNumber, f.TicketNumber, f.ReturnedByUsername, f.Note, f.IsDisposed, PartNumber = f.Part.PartNumber, PartName = f.Part.Name }).ToListAsync());

    [Authorize(Roles = Keeper)]
    [HttpPost("faulty/{id:int}/dispose")]
    public async Task<IActionResult> Dispose(int id)
    {
        var f = await _db.FaultyPartRecords.FirstOrDefaultAsync(x => x.Id == id);
        if (f == null) return NotFound("Record not found.");
        if (f.IsDisposed) return BadRequest("Already disposed.");
        f.IsDisposed = true; f.DisposedAt = DateTime.UtcNow;
        _db.Audit(Me, "faulty.dispose", nameof(FaultyPartRecord), f.Id, $"qty={f.Quantity}; serial={f.SerialNumber}");
        await _db.SaveChangesAsync();
        return Ok();
    }

    // ---- Excel import: PartNumber, Name, Minimum, Quantity, Serial (Arabic or English headers) ----
    [Authorize(Roles = Keeper)]
    [HttpPost("import")]
    public async Task<IActionResult> Import(IFormFile file)
    {
        if (file == null || file.Length == 0) return BadRequest("No file uploaded.");
        System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);
        using var stream = file.OpenReadStream();
        using var reader = ExcelDataReader.ExcelReaderFactory.CreateReader(stream);
        var table = reader.AsDataSet().Tables[0];
        if (table.Rows.Count < 2) return BadRequest("The file has no rows.");

        int Col(params string[] names)
        {
            for (var c = 0; c < table.Columns.Count; c++)
            {
                var h = table.Rows[0][c]?.ToString()?.Trim().ToLowerInvariant() ?? "";
                if (names.Any(n => h == n.ToLowerInvariant())) return c;
            }
            return -1;
        }
        int cNum = Col("رقم القطعة", "partnumber", "part number"), cName = Col("الاسم", "name"), cMin = Col("الحد الأدنى", "minimum"),
            cQty = Col("الكمية", "quantity"), cSn = Col("الرقم المسلسل", "serial");
        if (cNum < 0 || cName < 0) return BadRequest("The file needs the columns: رقم القطعة and الاسم (PartNumber, Name).");

        string Cell(System.Data.DataRow r, int c) => c < 0 ? "" : r[c]?.ToString()?.Trim() ?? "";
        var groups = new Dictionary<string, (string name, int min, int qty, List<string> serials)>();
        var errors = new List<string>();
        for (var i = 1; i < table.Rows.Count; i++)
        {
            var r = table.Rows[i];
            var num = Cell(r, cNum);
            if (num.Length == 0) continue;
            int.TryParse(Cell(r, cMin), out var min); int.TryParse(Cell(r, cQty), out var qty);
            var sn = Cell(r, cSn);
            if (!groups.TryGetValue(num, out var g)) g = (Cell(r, cName), min, 0, new List<string>());
            if (sn.Length > 0) { g.serials.Add(sn); g.qty += 1; } else g.qty += Math.Max(qty, 0);
            if (min > g.min) g.min = min;
            groups[num] = g;
        }

        int created = 0, received = 0;
        foreach (var (num, g) in groups)
        {
            if (string.IsNullOrWhiteSpace(g.name)) { errors.Add($"{num}: no name"); continue; }
            var part = await _db.Parts.FirstOrDefaultAsync(p => p.PartNumber == num);
            if (part == null)
            {
                part = new Part { PartNumber = num, Name = g.name, MinimumQuantity = g.min, TracksSerials = g.serials.Count > 0, CreatedByUsername = Me };
                _db.Parts.Add(part);
                await _db.SaveChangesAsync();   // the part needs its id before its first movement
                created++;
            }
            if (g.qty == 0) continue;
            if (part.TracksSerials != g.serials.Count > 0) { errors.Add($"{num}: serial tracking doesn't match the existing part"); continue; }
            var err = await _stock.ReceiveAsync(part, g.qty, g.serials, Me, "Excel import");
            if (err != null) { errors.Add($"{num}: {err}"); continue; }
            received++;
        }
        _db.Audit(Me, "stock.import", nameof(Part), file.FileName, $"created={created}; received={received}; errors={errors.Count}");
        await _db.SaveChangesAsync();
        return Ok(new { created, received, errors });
    }
}
