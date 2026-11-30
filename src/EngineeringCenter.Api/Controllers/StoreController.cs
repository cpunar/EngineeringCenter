using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EngineeringCenter.Api.Controllers
{
    // مخزن الكهنة: used-up parts and out-of-service devices. Admin and the store keeper only.
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class StoreController : ControllerBase
    {
        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
            { ".pdf", ".png", ".jpg", ".jpeg", ".doc", ".docx", ".xls", ".xlsx", ".txt" };
        private const long MaxUploadBytes = 20 * 1024 * 1024;

        private readonly AppDbContext _context;

        public StoreController(AppDbContext context)
        {
            _context = context;
        }

        private bool Allowed => Access.Has(User, Access.Store);
        private string? Username => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] string? search)
        {
            if (!Allowed) return Forbid();

            var q = _context.StoreItems.AsQueryable();
            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                q = q.Where(i => i.Name.ToLower().Contains(s) || (i.SourceLabel != null && i.SourceLabel.ToLower().Contains(s)));
            }

            var items = await q
                .OrderByDescending(i => i.ReceivedAt)
                .Select(i => new
                {
                    i.Id, i.Name, i.Quantity, i.SourceDeviceId, i.SourceLabel, i.ReceivedAt, i.Notes, i.CreatedByUsername,
                    Documents = i.Documents.Select(d => new { d.Id, d.OriginalFileName, d.FilePath, d.UploadedAt }).ToList()
                })
                .ToListAsync();

            return Ok(items);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] StoreItemDto dto)
        {
            if (!Allowed) return Forbid();
            if (string.IsNullOrWhiteSpace(dto.Name)) return BadRequest("Item name is required.");
            if (dto.Quantity < 1) return BadRequest("Quantity must be at least 1.");

            var item = new StoreItem
            {
                Name = dto.Name.Trim(),
                Quantity = dto.Quantity,
                SourceLabel = dto.SourceLabel?.Trim(),
                Notes = dto.Notes,
                CreatedByUsername = Username
            };
            _context.StoreItems.Add(item);
            await _context.SaveChangesAsync();
            return Ok(new { item.Id });
        }

        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] StoreItemDto dto)
        {
            if (!Allowed) return Forbid();
            var item = await _context.StoreItems.FirstOrDefaultAsync(i => i.Id == id);
            if (item == null) return NotFound("Item not found.");
            if (string.IsNullOrWhiteSpace(dto.Name)) return BadRequest("Item name is required.");
            if (dto.Quantity < 1) return BadRequest("Quantity must be at least 1.");

            item.Name = dto.Name.Trim();
            item.Quantity = dto.Quantity;
            item.SourceLabel = dto.SourceLabel?.Trim();
            item.Notes = dto.Notes;
            await _context.SaveChangesAsync();
            return Ok(new { Message = "Updated." });
        }

        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            if (!Allowed) return Forbid();
            var item = await _context.StoreItems.Include(i => i.Documents).FirstOrDefaultAsync(i => i.Id == id);
            if (item == null) return NotFound("Item not found.");

            foreach (var doc in item.Documents) TryDeleteFile(doc.FilePath);
            _context.StoreItems.Remove(item);
            await _context.SaveChangesAsync();
            return Ok(new { Message = "Deleted." });
        }

        // Puts the original device back into service and removes it from the store.
        [Authorize(Roles = "Admin")]
        [HttpPost("{id:int}/restore-device")]
        public async Task<IActionResult> RestoreDevice(int id)
        {
            var item = await _context.StoreItems.FirstOrDefaultAsync(i => i.Id == id);
            if (item == null) return NotFound("Item not found.");
            if (item.SourceDeviceId == null) return BadRequest("This item is not linked to a device.");

            var device = await _context.Devices.FirstOrDefaultAsync(d => d.Id == item.SourceDeviceId.Value);
            if (device == null) return BadRequest("The device no longer exists.");

            device.DeviceState = DeviceState.InService;
            device.UpdatedAt = DateTime.UtcNow;
            _context.StoreItems.Remove(item);
            await _context.SaveChangesAsync();
            return Ok(new { Message = "Device restored." });
        }

        [HttpPost("{id:int}/documents")]
        [RequestSizeLimit(MaxUploadBytes)]
        public async Task<IActionResult> Upload(int id, [FromForm] IFormFile file)
        {
            if (!Allowed) return Forbid();
            var item = await _context.StoreItems.FirstOrDefaultAsync(i => i.Id == id);
            if (item == null) return NotFound("Item not found.");

            if (file == null || file.Length == 0) return BadRequest("No file uploaded.");
            if (file.Length > MaxUploadBytes) return BadRequest("File is too large (max 20 MB).");
            if (!AllowedExtensions.Contains(Path.GetExtension(file.FileName))) return BadRequest("File type not allowed.");

            var org = (item.OrganizationId ?? 0).ToString();
            var folder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", org, "store", item.Id.ToString());
            Directory.CreateDirectory(folder);

            var stored = Guid.NewGuid() + Path.GetExtension(file.FileName);
            await using (var stream = new FileStream(Path.Combine(folder, stored), FileMode.Create))
                await file.CopyToAsync(stream);

            var doc = new StoreItemDocument
            {
                StoreItemId = item.Id,
                FilePath = $"/uploads/{org}/store/{item.Id}/{stored}",
                OriginalFileName = Path.GetFileName(file.FileName)
            };
            _context.StoreItemDocuments.Add(doc);
            await _context.SaveChangesAsync();
            return Ok(new { doc.Id, doc.FilePath });
        }

        [HttpDelete("documents/{docId:int}")]
        public async Task<IActionResult> DeleteDocument(int docId)
        {
            if (!Allowed) return Forbid();
            var doc = await _context.StoreItemDocuments.FirstOrDefaultAsync(d => d.Id == docId);
            if (doc == null) return NotFound("Document not found.");

            TryDeleteFile(doc.FilePath);
            _context.StoreItemDocuments.Remove(doc);
            await _context.SaveChangesAsync();
            return Ok(new { Message = "Deleted." });
        }

        private static void TryDeleteFile(string relativePath)
        {
            try
            {
                var full = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", relativePath.TrimStart('/'));
                if (System.IO.File.Exists(full)) System.IO.File.Delete(full);
            }
            catch { /* the database record is what matters */ }
        }
    }

    public class StoreItemDto
    {
        public string Name { get; set; } = string.Empty;
        public int Quantity { get; set; } = 1;
        public string? SourceLabel { get; set; }
        public string? Notes { get; set; }
    }
}
