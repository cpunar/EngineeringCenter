using EngineeringCenter.Api.Dtos;
using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using EngineeringCenter.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EngineeringCenter.Api.Controllers
{
    // Engineers (for devices in their own departments) and Admin assign department technicians to devices.
    [Authorize(Roles = "Admin,Engineer,Manager")]
    [ApiController]
    [Route("api/[controller]")]
    public class TechniciansController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly TechnicianAssignmentService _assignments;

        public TechniciansController(AppDbContext context, TechnicianAssignmentService assignments)
        {
            _context = context;
            _assignments = assignments;
        }

        private string? Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        // Active technicians with how many devices each holds.
        [HttpGet]
        public async Task<IActionResult> GetTechnicians()
        {
            var list = await _context.Users
                .Where(u => u.Role == UserRole.DepartmentTechnician && u.IsActive)
                .OrderBy(u => u.FullName ?? u.Username)
                .Select(u => new
                {
                    u.Id, u.Username, Name = u.FullName ?? u.Username,
                    DeviceCount = _context.DeviceTechnicianAssignments.Count(a => a.TechnicianUserId == u.Id && !a.IsOrphaned)
                })
                .ToListAsync();
            return Ok(list);
        }

        // Technicians of one device (including "needs a technician" state).
        [HttpGet("device/{deviceId:int}")]
        public async Task<IActionResult> GetForDevice(int deviceId)
        {
            var device = await (await ManageableDevicesAsync()).Where(d => d.Id == deviceId).Select(d => d.Id).FirstOrDefaultAsync();
            if (device == 0) return NotFound("Device not found in your departments.");

            var rows = await _context.DeviceTechnicianAssignments.Where(a => a.DeviceId == deviceId)
                .Select(a => new { a.TechnicianUserId, Name = a.Technician.FullName ?? a.Technician.Username, a.IsOrphaned, a.AssignedAt, a.AssignedByUsername })
                .ToListAsync();
            return Ok(new { Technicians = rows.Where(r => !r.IsOrphaned), NeedsTechnician = rows.Count > 0 && rows.All(r => r.IsOrphaned) });
        }

        [HttpPut("device/{deviceId:int}")]
        public async Task<IActionResult> SetForDevice(int deviceId, [FromBody] SetDeviceTechniciansRequest dto)
        {
            if (!await (await ManageableDevicesAsync()).AnyAsync(d => d.Id == deviceId)) return NotFound("Device not found in your departments.");
            var error = await _assignments.SetForDeviceAsync(deviceId, dto.TechnicianIds, Me);
            if (error != null) return BadRequest(error);
            await _context.SaveChangesAsync();   // assignments + audit rows in one save
            return Ok(new { Message = "Saved." });
        }

        [HttpGet("{technicianId:int}/devices")]
        public async Task<IActionResult> GetDevices(int technicianId)
        {
            var devices = await (await ManageableDevicesAsync())
                .Where(d => _context.DeviceTechnicianAssignments.Any(a => a.DeviceId == d.Id && a.TechnicianUserId == technicianId && !a.IsOrphaned))
                .OrderBy(d => d.InternalId)
                .Select(d => new { d.Id, d.InternalId, Name = d.DeviceType.NameAr + " " + d.Brand.Name + " " + d.Model })
                .ToListAsync();
            return Ok(devices);
        }

        [HttpPut("{technicianId:int}/devices")]
        public async Task<IActionResult> SetDevices(int technicianId, [FromBody] SetTechnicianDevicesRequest dto)
        {
            var manageable = await AccessRules.ManageableDepartmentIdsAsync(_context, User);
            var error = await _assignments.SetForTechnicianAsync(technicianId, dto.DeviceIds, Me, manageable);
            if (error != null) return BadRequest(error);
            await _context.SaveChangesAsync();
            return Ok(new { Message = "Saved." });
        }

        // Devices whose technician was deactivated and not replaced yet.
        [HttpGet("needs-technician")]
        public async Task<IActionResult> NeedsTechnician()
        {
            var devices = await (await ManageableDevicesAsync())
                .Where(d => _context.DeviceTechnicianAssignments.Any(a => a.DeviceId == d.Id && a.IsOrphaned) &&
                            !_context.DeviceTechnicianAssignments.Any(a => a.DeviceId == d.Id && !a.IsOrphaned))
                .OrderBy(d => d.InternalId)
                .Select(d => new { d.Id, d.InternalId, Name = d.DeviceType.NameAr + " " + d.Brand.Name + " " + d.Model,
                                   DepartmentName = _context.Departments.Where(x => x.Id == d.DepartmentId).Select(x => x.NameAr).FirstOrDefault() })
                .ToListAsync();
            return Ok(devices);
        }

        // Devices in the caller's own departments (Admin: all).
        private async Task<IQueryable<EngineeringCenter.Application.Entities.Device>> ManageableDevicesAsync()
        {
            var manageable = await AccessRules.ManageableDepartmentIdsAsync(_context, User);
            var q = _context.Devices.AsQueryable();
            return manageable == null ? q : q.Where(d => manageable.Contains(d.DepartmentId));
        }
    }
}
