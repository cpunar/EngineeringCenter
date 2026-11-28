using EngineeringCenter.Api.DTOs;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using System.Threading.Tasks;

namespace EngineeringCenter.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class DepartmentsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public DepartmentsController(AppDbContext context)
        {
            _context = context;
        }

        // GET api/departments
        // Same fields as before (id, code, nameAr, isActive) plus deviceCount.
        [HttpGet]
        public async Task<IActionResult> GetAllDepartments()
        {
            var departments = await _context.Departments
                .OrderBy(d => d.NameAr)
                .Select(d => new
                {
                    d.Id,
                    d.Code,
                    d.NameAr,
                    d.IsActive,
                    DeviceCount = _context.Devices.Count(x => x.DepartmentId == d.Id)
                })
                .ToListAsync();

            return Ok(departments);
        }

        // PUT api/departments/5  (Admin only)
        // Rename and/or activate / deactivate. The Code never changes.
        [Authorize(Roles = "Admin")]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateDepartment(int id, [FromBody] UpdateDepartmentDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.NameAr))
                return BadRequest("Department name is required.");

            var department = await _context.Departments.FirstOrDefaultAsync(e => e.Id == id);
            if (department == null) return NotFound("Department not found.");

            var newName = dto.NameAr.Trim();

            if (await _context.Departments.AnyAsync(d => d.NameAr == newName && d.Id != id))
                return Conflict("Another department already has this name.");

            department.NameAr = newName;
            if (dto.IsActive.HasValue) department.IsActive = dto.IsActive.Value;

            await _context.SaveChangesAsync();

            return Ok(new { department.Id, department.Code, department.NameAr, department.IsActive });
        }

        // DELETE api/departments/5  (Admin only)
        // Refused while devices or users are still attached, so nothing is orphaned.
        // To retire a department that still has history, deactivate it instead (PUT with isActive = false).
        [Authorize(Roles = "Admin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteDepartment(int id)
        {
            var department = await _context.Departments.FirstOrDefaultAsync(e => e.Id == id);
            if (department == null) return NotFound("Department not found.");

            int deviceCount = await _context.Devices.CountAsync(d => d.DepartmentId == id);
            if (deviceCount > 0)
                return Conflict($"Cannot delete: {deviceCount} device(s) belong to this department. Move them to another department first, or deactivate this department instead.");

            int userCount = await _context.Users.CountAsync(u => u.UserDepartments.Any(ud => ud.DepartmentId == id));
            if (userCount > 0)
                return Conflict($"Cannot delete: {userCount} user(s) are assigned to this department. Remove it from their access first, or deactivate this department instead.");

            _context.Departments.Remove(department);
            await _context.SaveChangesAsync();

            return Ok(new { Message = "Department deleted successfully." });
        }
    }

    public class UpdateDepartmentDto
    {
        public string NameAr { get; set; } = string.Empty;
        public bool? IsActive { get; set; }   // leave out to keep the current value
    }
}