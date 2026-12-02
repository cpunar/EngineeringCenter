using EngineeringCenter.Api.Dtos;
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
    // The department technician's own screen: assigned devices and fault reports.
    [Authorize(Roles = "DepartmentTechnician")]
    [ApiController]
    [Route("api/my")]
    public class MyDevicesController : ControllerBase
    {
        private readonly AppDbContext _context;
        public MyDevicesController(AppDbContext context) { _context = context; }
        private string Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";

        [HttpGet("devices")]
        public async Task<IActionResult> GetDevices()
        {
            var me = Me;
            var devices = await AccessRules.AssignedTo(_context, _context.Devices, me)
                .OrderBy(d => d.InternalId)
                .Select(d => new
                {
                    d.Id, d.InternalId, d.Model, d.Serial, State = (int)d.DeviceState,
                    TypeName = d.DeviceType.NameAr, BrandName = d.Brand.Name,
                    DepartmentName = _context.Departments.Where(x => x.Id == d.DepartmentId).Select(x => x.NameAr).FirstOrDefault(),
                    OpenReports = _context.FaultReports.Count(f => f.DeviceId == d.Id && f.ReportedByUsername == me && f.HandledAt == null)
                }).ToListAsync();
            return Ok(devices);
        }

        [HttpGet("fault-reports")]
        public async Task<IActionResult> MyReports()
        {
            var me = Me;
            var list = await _context.FaultReports.Where(f => f.ReportedByUsername == me)
                .OrderByDescending(f => f.ReportedAt).Take(100)
                .Select(f => new { f.Id, f.DeviceId, DeviceNumber = f.Device.InternalId, f.Description, f.ReportedAt, Handled = f.HandledAt != null, f.HandledAt })
                .ToListAsync();
            return Ok(list);
        }

        // The report goes to every active Engineer of the device's department, never to the vendor.
        [HttpPost("devices/{deviceId:int}/fault-reports")]
        public async Task<IActionResult> Report(int deviceId, [FromBody] CreateFaultReportRequest dto)
        {
            var description = dto.Description?.Trim();
            if (string.IsNullOrEmpty(description)) return BadRequest("Describe the fault.");
            if (description.Length > 2000) return BadRequest("The description is too long.");

            var device = await AccessRules.AssignedTo(_context, _context.Devices, Me).Where(d => d.Id == deviceId)
                .Select(d => new { d.Id, d.InternalId, d.DepartmentId }).FirstOrDefaultAsync();
            if (device == null) return NotFound("This device is not assigned to you.");

            var report = new FaultReport { DeviceId = device.Id, ReportedByUsername = Me, Description = description };
            _context.FaultReports.Add(report);

            var engineerIds = await _context.Users
                .Where(u => u.IsActive && u.Role == UserRole.Engineer && u.UserDepartments.Any(ud => ud.DepartmentId == device.DepartmentId))
                .Select(u => u.Id).ToListAsync();
            if (engineerIds.Count == 0)   // nobody responsible yet: tell the admins instead
                engineerIds = await _context.Users.Where(u => u.IsActive && (u.Role == UserRole.Admin || u.Role == UserRole.Manager)).Select(u => u.Id).ToListAsync();

            foreach (var uid in engineerIds)
                _context.Notifications.Add(new Notification
                {
                    UserId = uid, Title = $"بلاغ عطل: {device.InternalId}",
                    Body = description.Length > 200 ? description[..200] + "…" : description, LinkPath = "/fault-reports"
                });

            _context.Audit(Me, "faultreport.create", nameof(Device), device.Id, $"notified={engineerIds.Count}");
            await _context.SaveChangesAsync();   // report + notifications + audit row in one save
            return Ok(new { report.Id, Notified = engineerIds.Count });
        }
    }
}
