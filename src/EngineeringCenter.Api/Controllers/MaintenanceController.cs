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
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class MaintenanceController : ControllerBase
    {
        private readonly AppDbContext _context;

        public MaintenanceController(AppDbContext context)
        {
            _context = context;
        }

        // Parts offered for the given device types (union, no duplicates).
        [HttpGet("parts")]
        public async Task<IActionResult> GetParts([FromQuery] int[]? typeIds)
        {
            var q = _context.PartCatalogs.AsQueryable();
            if (typeIds is { Length: > 0 }) q = q.Where(p => typeIds.Contains(p.DeviceTypeId));

            var parts = await q.Select(p => p.Name).Distinct().OrderBy(n => n).ToListAsync();
            return Ok(parts);
        }

        // One record, applied to one or many devices.
        [HttpPost("bulk")]
        public async Task<IActionResult> AddBulk([FromBody] BulkMaintenanceDto dto)
        {
            if (dto.DeviceIds == null || dto.DeviceIds.Length == 0)
                return BadRequest("Choose at least one device.");

            var ids = dto.DeviceIds.Distinct().ToList();
            if (ids.Count > 500) return BadRequest("Too many devices at once (max 500).");

            var partName = string.IsNullOrWhiteSpace(dto.PartName) ? null : dto.PartName.Trim();
            if (dto.Action == MaintenanceAction.ReplacePart && partName == null)
                return BadRequest("Choose the part.");

            if (dto.CompanyId.HasValue && !await _context.Companies.AnyAsync(c => c.Id == dto.CompanyId.Value))
                return BadRequest("Please choose a valid company.");

            var allowed = await Access.AllowedDepartmentIdsAsync(_context, User);
            var q = _context.Devices.Where(d => ids.Contains(d.Id));
            if (allowed != null) q = q.Where(d => allowed.Contains(d.DepartmentId));

            var devices = await q.Select(d => new { d.Id, d.DeviceTypeId }).ToListAsync();
            if (devices.Count != ids.Count)
                return BadRequest("Some of the devices are not available to you.");

            var batch = Guid.NewGuid();
            var username = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            foreach (var d in devices)
            {
                _context.MaintenanceEvents.Add(new MaintenanceEvent
                {
                    DeviceId = d.Id,
                    Action = dto.Action,
                    PartName = dto.Action == MaintenanceAction.ReplacePart ? partName : null,
                    Date = dto.Date,
                    CompanyId = dto.CompanyId,
                    Cost = dto.Cost,
                    Notes = dto.Notes,
                    NextDueDate = dto.NextDueDate,
                    BatchId = batch,
                    CreatedByUsername = username
                });
            }

            // New part names are remembered per device type, so the list grows by itself.
            if (dto.Action == MaintenanceAction.ReplacePart && partName != null)
            {
                var typeIds = devices.Select(d => d.DeviceTypeId).Distinct().ToList();
                var existing = await _context.PartCatalogs.Where(p => typeIds.Contains(p.DeviceTypeId)).ToListAsync();
                foreach (var typeId in typeIds)
                {
                    bool has = existing.Any(p => p.DeviceTypeId == typeId &&
                        string.Equals(p.Name, partName, StringComparison.OrdinalIgnoreCase));
                    if (!has) _context.PartCatalogs.Add(new PartCatalog { DeviceTypeId = typeId, Name = partName });
                }
            }

            await _context.SaveChangesAsync();
            return Ok(new { Count = devices.Count });
        }

        [Authorize(Roles = "Admin")]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var ev = await _context.MaintenanceEvents.FirstOrDefaultAsync(e => e.Id == id);
            if (ev == null) return NotFound("Record not found.");
            _context.MaintenanceEvents.Remove(ev);
            await _context.SaveChangesAsync();
            return Ok(new { Message = "Deleted." });
        }
    }

    public class BulkMaintenanceDto
    {
        public int[] DeviceIds { get; set; } = Array.Empty<int>();
        public MaintenanceAction Action { get; set; }
        public string? PartName { get; set; }
        public DateOnly Date { get; set; }
        public int? CompanyId { get; set; }
        public decimal? Cost { get; set; }
        public string? Notes { get; set; }
        public DateOnly? NextDueDate { get; set; }
    }
}
