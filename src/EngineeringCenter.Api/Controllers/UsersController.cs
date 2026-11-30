using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace EngineeringCenter.Api.Controllers
{
    // User management is Admin-only (before, any logged-in user could list and create users).
    [Authorize(Roles = "Admin")]
    [ApiController]
    [Route("api/[controller]")]
    public class UsersController : ControllerBase
    {
        private readonly AppDbContext _context;

        public UsersController(AppDbContext context)
        {
            _context = context;
        }

        private static readonly PasswordHasher<EngineeringCenter.Application.Entities.User> Hasher = new();
        private const int MinPasswordLength = 8;

        private string? CurrentUsername => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        // True if at least one OTHER active admin exists besides the given user
        private Task<bool> AnotherActiveAdminExistsAsync(int excludeUserId) =>
            _context.Users.AnyAsync(u => u.Id != excludeUserId && u.IsActive && u.Role == UserRole.Admin);

        [HttpGet]
        public async Task<IActionResult> GetUsers()
        {
            var users = await _context.Users
                .Select(u => new {
                    u.Id,
                    u.Username,
                    u.FullName,
                    Role = u.Role.ToString(),
                    u.IsActive,
                    u.HasOverview,
                    u.IsRequestsOfficer,
                    u.IsStoreKeeper,
                    DepartmentIds = u.UserDepartments.Select(ud => ud.DepartmentId).ToList(),
                    Departments = u.UserDepartments.Select(ud => ud.Department.NameAr).ToList()
                })
                .ToListAsync();
            return Ok(users);
        }

        // GET api/users/5  -> used to fill the "edit user" form
        [HttpGet("{id}")]
        public async Task<IActionResult> GetUser(int id)
        {
            var user = await _context.Users
                .Where(u => u.Id == id)
                .Select(u => new {
                    u.Id,
                    u.Username,
                    u.FullName,
                    Role = u.Role.ToString(),
                    u.IsActive,
                    u.HasOverview,
                    u.IsRequestsOfficer,
                    u.IsStoreKeeper,
                    DepartmentIds = u.UserDepartments.Select(ud => ud.DepartmentId).ToList(),
                    Departments = u.UserDepartments.Select(ud => ud.Department.NameAr).ToList()
                })
                .FirstOrDefaultAsync();

            if (user == null) return NotFound("User not found.");
            return Ok(user);
        }

        [HttpPost]
        public async Task<IActionResult> CreateUser([FromBody] CreateUserDto dto)
        {
            if (await _context.Users.AnyAsync(u => u.Username == dto.Username))
                return BadRequest("Username already exists.");

            if (dto.Role == UserRole.SuperAdmin)
                return BadRequest("This role can't be assigned here.");

            if (dto.DepartmentIds != null && dto.DepartmentIds.Any())
            {
                var ids = dto.DepartmentIds.Distinct().ToList();
                if (await _context.Departments.CountAsync(d => ids.Contains(d.Id)) != ids.Count)
                    return BadRequest("One or more departments are invalid.");
            }

            if (string.IsNullOrWhiteSpace(dto.Password) || dto.Password.Length < MinPasswordLength)
                return BadRequest($"Password must be at least {MinPasswordLength} characters.");

            var user = new User
            {
                Username = dto.Username,
                FullName = dto.FullName,
                Role = dto.Role,
                IsActive = true,
                HasOverview = dto.HasOverview,
                IsRequestsOfficer = dto.IsRequestsOfficer,
                IsStoreKeeper = dto.IsStoreKeeper
            };
            user.PasswordHash = Hasher.HashPassword(user, dto.Password);

            _context.Users.Add(user);
            await _context.SaveChangesAsync();

            // Assign Departments
            if (dto.DepartmentIds != null && dto.DepartmentIds.Any())
            {
                foreach (var deptId in dto.DepartmentIds)
                {
                    _context.UserDepartments.Add(new UserDepartment { UserId = user.Id, DepartmentId = deptId });
                }
                await _context.SaveChangesAsync();
            }

            return Ok(new { Message = "User created successfully." });
        }

        // PUT api/users/5
        // Edit name, role, active state, departments and (optionally) password.
        // The username itself is not editable.
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateUser(int id, [FromBody] UpdateUserDto dto)
        {
            var user = await _context.Users
                .Include(u => u.UserDepartments)
                .FirstOrDefaultAsync(u => u.Id == id);

            if (user == null) return NotFound("User not found.");

            if (dto.Role == UserRole.SuperAdmin)
                return BadRequest("This role can't be assigned here.");

            bool isSelf = string.Equals(user.Username, CurrentUsername, StringComparison.OrdinalIgnoreCase);
            bool wasActiveAdmin = user.IsActive && user.Role == UserRole.Admin;
            bool willBeActiveAdmin = dto.IsActive && dto.Role == UserRole.Admin;

            // Never leave the system without an active admin
            if (wasActiveAdmin && !willBeActiveAdmin && !await AnotherActiveAdminExistsAsync(user.Id))
                return BadRequest("You can't remove or deactivate the last active admin.");

            // Don't let admins lock themselves out by accident
            if (isSelf && !dto.IsActive)
                return BadRequest("You can't deactivate your own account.");

            user.FullName = dto.FullName;
            user.Role = dto.Role;
            user.IsActive = dto.IsActive;
            user.HasOverview = dto.HasOverview;
            user.IsRequestsOfficer = dto.IsRequestsOfficer;
            user.IsStoreKeeper = dto.IsStoreKeeper;

            // Only change the password when a new one was sent
            if (!string.IsNullOrWhiteSpace(dto.Password))
            {
                if (dto.Password.Length < MinPasswordLength)
                    return BadRequest($"Password must be at least {MinPasswordLength} characters.");
                user.PasswordHash = Hasher.HashPassword(user, dto.Password);
            }

            // Departments: null = leave unchanged, otherwise replace the whole set
            if (dto.DepartmentIds != null)
            {
                var newIds = dto.DepartmentIds.Distinct().ToList();

                int validCount = await _context.Departments.CountAsync(d => newIds.Contains(d.Id));
                if (validCount != newIds.Count)
                    return BadRequest("One or more departments are invalid.");

                var toRemove = user.UserDepartments.Where(ud => !newIds.Contains(ud.DepartmentId)).ToList();
                _context.UserDepartments.RemoveRange(toRemove);

                var existingIds = user.UserDepartments.Select(ud => ud.DepartmentId).ToHashSet();
                foreach (var deptId in newIds.Where(d => !existingIds.Contains(d)))
                {
                    _context.UserDepartments.Add(new UserDepartment { UserId = user.Id, DepartmentId = deptId });
                }
            }

            await _context.SaveChangesAsync();
            return Ok(new { Message = "User updated successfully." });
        }

        // DELETE api/users/5
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteUser(int id)
        {
            var user = await _context.Users
                .Include(u => u.UserDepartments)
                .FirstOrDefaultAsync(u => u.Id == id);

            if (user == null) return NotFound("User not found.");

            if (string.Equals(user.Username, CurrentUsername, StringComparison.OrdinalIgnoreCase))
                return BadRequest("You can't delete your own account.");

            if (user.IsActive && user.Role == UserRole.Admin && !await AnotherActiveAdminExistsAsync(user.Id))
                return BadRequest("You can't delete the last active admin.");

            _context.UserDepartments.RemoveRange(user.UserDepartments);
            _context.Users.Remove(user);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Something else (e.g. records created by this user) still references them
                return Conflict("This user is referenced by other records and can't be deleted. Deactivate the account instead.");
            }

            return Ok(new { Message = "User deleted successfully." });
        }
    }

    public class CreateUserDto
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public UserRole Role { get; set; } = UserRole.User;
        public int[]? DepartmentIds { get; set; }
        public bool HasOverview { get; set; }
        public bool IsRequestsOfficer { get; set; }
        public bool IsStoreKeeper { get; set; }
    }

    public class UpdateUserDto
    {
        public string FullName { get; set; } = string.Empty;
        public UserRole Role { get; set; } = UserRole.User;
        public bool IsActive { get; set; } = true;
        public string? Password { get; set; }          // leave empty to keep the current password
        public int[]? DepartmentIds { get; set; }      // leave out to keep current departments
        public bool HasOverview { get; set; }
        public bool IsRequestsOfficer { get; set; }
        public bool IsStoreKeeper { get; set; }
    }
}