using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EngineeringCenter.Api.Controllers
{
    // In-app notifications of the logged-in user.
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class NotificationsController : ControllerBase
    {
        private readonly AppDbContext _context;
        public NotificationsController(AppDbContext context) { _context = context; }
        private string? Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        [HttpGet("unread-count")]
        public async Task<IActionResult> UnreadCount()
        {
            var me = Me;
            return Ok(new { Count = await _context.Notifications.CountAsync(n => n.User.Username == me && n.ReadAt == null) });
        }

        [HttpGet]
        public async Task<IActionResult> Latest()
        {
            var me = Me;
            var list = await _context.Notifications.Where(n => n.User.Username == me)
                .OrderByDescending(n => n.CreatedAt).Take(50)
                .Select(n => new { n.Id, n.Title, n.Body, n.LinkPath, n.CreatedAt, IsRead = n.ReadAt != null }).ToListAsync();
            return Ok(list);
        }

        [HttpPost("read-all")]
        public async Task<IActionResult> ReadAll()
        {
            var me = Me;
            var rows = await _context.Notifications.Where(n => n.User.Username == me && n.ReadAt == null).ToListAsync();
            foreach (var n in rows) n.ReadAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return Ok();
        }
    }
}
