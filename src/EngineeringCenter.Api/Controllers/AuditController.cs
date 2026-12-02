using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringCenter.Api.Controllers
{
    [Authorize(Roles = "Admin,Manager,VendorIT,VendorManagement")]
    [RequireManagement]
    [ApiController]
    [Route("api/[controller]")]
    public class AuditController : ControllerBase
    {
        private readonly AppDbContext _context;
        public AuditController(AppDbContext context) { _context = context; }

        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] string? entityType, [FromQuery] string? actor,
            [FromQuery] int page = 1, [FromQuery] int pageSize = 50)
        {
            pageSize = Math.Clamp(pageSize, 1, 200);
            var q = _context.AuditLogs.AsQueryable();
            if (!string.IsNullOrWhiteSpace(entityType)) q = q.Where(a => a.EntityType == entityType);
            if (!string.IsNullOrWhiteSpace(actor)) q = q.Where(a => a.ActorUsername == actor);

            var total = await q.CountAsync();
            var items = await q.OrderByDescending(a => a.Id).Skip((Math.Max(page, 1) - 1) * pageSize).Take(pageSize)
                .Select(a => new { a.Id, a.At, a.ActorUsername, a.Action, a.EntityType, a.EntityId, a.Details }).ToListAsync();
            return Ok(new { Total = total, Items = items });
        }
    }
}
