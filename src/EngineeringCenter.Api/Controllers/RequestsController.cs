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
    // Department requests. Everyone sees the status of their own departments (read-only).
    // Admins and requests officers create requests and move them between stages.
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class RequestsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public RequestsController(AppDbContext context)
        {
            _context = context;
        }

        private bool CanManage => Access.Has(User, Access.Requests);
        private string? Username => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        private async Task<IQueryable<SupplyRequest>> VisibleAsync()
        {
            var q = _context.SupplyRequests.AsQueryable();
            if (CanManage) return q;

            var allowed = await Access.AllowedDepartmentIdsAsync(_context, User);
            return allowed == null ? q : q.Where(r => allowed.Contains(r.DepartmentId));
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] int? stage, [FromQuery] int? departmentId,
            [FromQuery] string? search, [FromQuery] bool includeArchived = false)
        {
            var q = await VisibleAsync();
            if (!includeArchived) q = q.Where(r => !r.IsArchived);
            if (stage.HasValue) q = q.Where(r => (int)r.Stage == stage.Value);
            if (departmentId.HasValue) q = q.Where(r => r.DepartmentId == departmentId.Value);
            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                q = q.Where(r => r.RequestNumber.ToLower().Contains(s) || r.ItemName.ToLower().Contains(s) ||
                                 (r.SupplyOrderNumber != null && r.SupplyOrderNumber.ToLower().Contains(s)));
            }

            var items = await q
                .OrderByDescending(r => r.CreatedAt)
                .Take(500)
                .Select(r => new
                {
                    r.Id,
                    r.RequestNumber,
                    r.SupplyOrderNumber,
                    Kind = (int)r.Kind,
                    r.ItemName,
                    r.Quantity,
                    r.Notes,
                    Stage = (int)r.Stage,
                    r.DepartmentId,
                    DepartmentName = r.Department.NameAr,
                    r.CreatedAt,
                    r.ApprovedAt,
                    r.DeliveredAt,
                    r.CancelledAt,
                    r.CancelReason,
                    r.RedoOfId,
                    RedoOfNumber = r.RedoOf != null ? r.RedoOf.RequestNumber : null,
                    RedoneByNumber = _context.SupplyRequests.Where(x => x.RedoOfId == r.Id).Select(x => x.RequestNumber).FirstOrDefault()
                })
                .ToListAsync();

            return Ok(new { CanManage, Items = items });
        }

        [HttpGet("counts")]
        public async Task<IActionResult> Counts()
        {
            var q = (await VisibleAsync()).Where(r => !r.IsArchived);
            var counts = await q.GroupBy(r => (int)r.Stage).Select(g => new { Stage = g.Key, Count = g.Count() }).ToListAsync();
            return Ok(counts);
        }

        [HttpGet("{id:int}/log")]
        public async Task<IActionResult> Log(int id)
        {
            var q = await VisibleAsync();
            if (!await q.AnyAsync(r => r.Id == id)) return NotFound("Request not found.");

            var logs = await _context.RequestLogs
                .Where(l => l.RequestId == id)
                .OrderBy(l => l.At)
                .Select(l => new { FromStage = (int?)l.FromStage, ToStage = (int)l.ToStage, l.At, l.ByUsername, l.Note })
                .ToListAsync();
            return Ok(logs);
        }

        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateRequestDto dto)
        {
            if (!CanManage) return Forbid();
            if (string.IsNullOrWhiteSpace(dto.RequestNumber)) return BadRequest("Request number is required.");
            if (string.IsNullOrWhiteSpace(dto.ItemName)) return BadRequest("Item name is required.");
            if (dto.Quantity < 1) return BadRequest("Quantity must be at least 1.");
            if (!await _context.Departments.AnyAsync(d => d.Id == dto.DepartmentId)) return BadRequest("Please choose a valid department.");

            var number = dto.RequestNumber.Trim();
            if (await _context.SupplyRequests.AnyAsync(r => r.RequestNumber == number))
                return BadRequest("This request number already exists.");

            if (dto.RedoOfId.HasValue)
            {
                var original = await _context.SupplyRequests.FirstOrDefaultAsync(r => r.Id == dto.RedoOfId.Value);
                if (original == null) return BadRequest("The original request was not found.");
                if (original.Stage != RequestStage.Cancelled) return BadRequest("Only a cancelled request can be redone.");
            }

            var request = new SupplyRequest
            {
                DepartmentId = dto.DepartmentId,
                RequestNumber = number,
                Kind = dto.Kind,
                ItemName = dto.ItemName.Trim(),
                Quantity = dto.Quantity,
                Notes = dto.Notes,
                RedoOfId = dto.RedoOfId,
                CreatedByUsername = Username
            };
            request.Logs.Add(new RequestLog { FromStage = null, ToStage = RequestStage.Requested, ByUsername = Username });

            _context.SupplyRequests.Add(request);
            await _context.SaveChangesAsync();
            return Ok(new { request.Id });
        }

        [HttpPost("{id:int}/move")]
        public async Task<IActionResult> Move(int id, [FromBody] MoveRequestDto dto)
        {
            if (!CanManage) return Forbid();

            var request = await _context.SupplyRequests.FirstOrDefaultAsync(r => r.Id == id);
            if (request == null) return NotFound("Request not found.");

            var from = request.Stage;
            var to = dto.ToStage;

            bool allowed =
                (from == RequestStage.Requested && (to == RequestStage.UnderReview || to == RequestStage.Cancelled)) ||
                (from == RequestStage.UnderReview && (to == RequestStage.Importing || to == RequestStage.Cancelled)) ||
                (from == RequestStage.Importing && to == RequestStage.Delivered);
            if (!allowed) return BadRequest("This move is not allowed.");

            if (to == RequestStage.Importing)
            {
                var orderNo = dto.SupplyOrderNumber?.Trim();
                if (string.IsNullOrEmpty(orderNo)) return BadRequest("The supply order number is required.");
                request.SupplyOrderNumber = orderNo;
                request.ApprovedAt = DateTime.UtcNow;
            }
            if (to == RequestStage.Cancelled)
            {
                if (string.IsNullOrWhiteSpace(dto.Reason)) return BadRequest("Please give the reason for cancelling.");
                request.CancelReason = dto.Reason.Trim();
                request.CancelledAt = DateTime.UtcNow;
            }
            if (to == RequestStage.Delivered) request.DeliveredAt = DateTime.UtcNow;

            request.Stage = to;
            request.UpdatedAt = DateTime.UtcNow;
            _context.RequestLogs.Add(new RequestLog
            {
                RequestId = request.Id,
                FromStage = from,
                ToStage = to,
                ByUsername = Username,
                Note = to == RequestStage.Cancelled ? dto.Reason : dto.SupplyOrderNumber
            });

            await _context.SaveChangesAsync();
            return Ok(new { Message = "Moved." });
        }

        // "Delete" after delivery: the request is archived, its numbers stay on record.
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Archive(int id)
        {
            if (!CanManage) return Forbid();
            var request = await _context.SupplyRequests.FirstOrDefaultAsync(r => r.Id == id);
            if (request == null) return NotFound("Request not found.");
            if (request.Stage != RequestStage.Delivered) return BadRequest("Only a delivered request can be deleted.");

            request.IsArchived = true;
            request.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return Ok(new { Message = "Deleted." });
        }
    }

    public class CreateRequestDto
    {
        public int DepartmentId { get; set; }
        public string RequestNumber { get; set; } = string.Empty;
        public RequestKind Kind { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int Quantity { get; set; } = 1;
        public string? Notes { get; set; }
        public int? RedoOfId { get; set; }
    }

    public class MoveRequestDto
    {
        public RequestStage ToStage { get; set; }
        public string? SupplyOrderNumber { get; set; }
        public string? Reason { get; set; }
    }
}
