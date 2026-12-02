using EngineeringCenter.Api.Dtos;
using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EngineeringCenter.Api.Controllers
{
    // The Engineer's inbox: fault reports for devices of their departments (Admin sees all).
    [Authorize(Roles = "Admin,Engineer,Manager")]
    [ApiController]
    [Route("api/fault-reports")]
    public class FaultReportsController : ControllerBase
    {
        private readonly AppDbContext _context;
        public FaultReportsController(AppDbContext context) { _context = context; }
        private string? Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        private async Task<IQueryable<FaultReport>> VisibleAsync()
        {
            var depts = await AccessRules.ManageableDepartmentIdsAsync(_context, User);
            var q = _context.FaultReports.AsQueryable();
            return depts == null ? q : q.Where(f => depts.Contains(f.Device.DepartmentId));
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] bool handled = false)
        {
            var q = (await VisibleAsync()).Where(f => handled ? f.HandledAt != null : f.HandledAt == null);
            var list = await q.OrderByDescending(f => f.ReportedAt).Take(200).Select(f => new
            {
                f.Id, f.DeviceId, DeviceNumber = f.Device.InternalId,
                DeviceName = f.Device.DeviceType.NameAr + " " + f.Device.Brand.Name + " " + f.Device.Model,
                DepartmentName = _context.Departments.Where(x => x.Id == f.Device.DepartmentId).Select(x => x.NameAr).FirstOrDefault(),
                f.Description, f.ReportedAt,
                ReportedBy = _context.Users.Where(u => u.Username == f.ReportedByUsername).Select(u => u.FullName ?? u.Username).FirstOrDefault() ?? f.ReportedByUsername,
                f.HandledByUsername, f.HandledAt, f.HandledNote
            }).ToListAsync();

            // Opening the inbox clears the engineer's fault-report notifications.
            var me = Me;
            var unread = await _context.Notifications
                .Where(n => n.User.Username == me && n.ReadAt == null && n.LinkPath == "/fault-reports").ToListAsync();
            foreach (var n in unread) n.ReadAt = DateTime.UtcNow;
            if (unread.Count > 0) await _context.SaveChangesAsync();

            return Ok(list);
        }

        [HttpPost("{id:int}/handle")]
        public async Task<IActionResult> Handle(int id, [FromBody] HandleFaultReportRequest dto)
        {
            var report = await (await VisibleAsync()).FirstOrDefaultAsync(f => f.Id == id);
            if (report == null) return NotFound("Report not found.");
            if (report.HandledAt != null) return BadRequest("Already handled.");

            report.HandledByUsername = Me;
            report.HandledAt = DateTime.UtcNow;
            report.HandledNote = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim();
            _context.Audit(Me, "faultreport.handle", nameof(FaultReport), id, report.HandledNote);
            await _context.SaveChangesAsync();
            return Ok(new { Message = "Handled." });
        }
    }
}
