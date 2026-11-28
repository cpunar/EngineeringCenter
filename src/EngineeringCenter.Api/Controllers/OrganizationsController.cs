using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringCenter.Api.Controllers
{
    // Platform-owner area: create and manage customer organizations (hospitals / vendors).
    [Authorize(Roles = "SuperAdmin")]
    [ApiController]
    [Route("api/[controller]")]
    public class OrganizationsController : ControllerBase
    {
        private static readonly PasswordHasher<User> Hasher = new();
        private const int MinPasswordLength = 8;
        private readonly AppDbContext _context;

        public OrganizationsController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var orgs = await _context.Organizations
                .OrderBy(o => o.Name)
                .Select(o => new
                {
                    o.Id,
                    o.Name,
                    Type = o.Type.ToString(),
                    o.ContactInfo,
                    o.IsActive,
                    o.SubscriptionEnd,
                    o.CreatedAt,
                    UserCount = _context.Users.IgnoreQueryFilters().Count(u => u.OrganizationId == o.Id)
                })
                .ToListAsync();

            return Ok(orgs);
        }

        // Creates the organization together with its first admin account.
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateOrganizationDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest("Organization name is required.");
            if (string.IsNullOrWhiteSpace(dto.AdminUsername))
                return BadRequest("Admin username is required.");
            if (string.IsNullOrWhiteSpace(dto.AdminPassword) || dto.AdminPassword.Length < MinPasswordLength)
                return BadRequest($"Password must be at least {MinPasswordLength} characters.");

            var name = dto.Name.Trim();
            if (await _context.Organizations.AnyAsync(o => o.Name == name))
                return BadRequest("An organization with this name already exists.");
            if (await _context.Users.IgnoreQueryFilters().AnyAsync(u => u.Username == dto.AdminUsername))
                return BadRequest("Username already exists.");

            var org = new Organization
            {
                Name = name,
                Type = dto.Type,
                ContactInfo = dto.ContactInfo,
                SubscriptionEnd = dto.SubscriptionEnd?.ToUniversalTime(),
                IsActive = true
            };
            _context.Organizations.Add(org);
            await _context.SaveChangesAsync();

            var admin = new User
            {
                OrganizationId = org.Id,
                Username = dto.AdminUsername.Trim(),
                FullName = dto.AdminFullName,
                Role = UserRole.Admin,
                IsActive = true
            };
            admin.PasswordHash = Hasher.HashPassword(admin, dto.AdminPassword);
            _context.Users.Add(admin);
            await _context.SaveChangesAsync();

            return Ok(new { Message = "Organization created.", org.Id });
        }

        // Change name, contact, subscription end date, or switch the organization on/off.
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateOrganizationDto dto)
        {
            var org = await _context.Organizations.FirstOrDefaultAsync(o => o.Id == id);
            if (org == null) return NotFound("Organization not found.");

            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest("Organization name is required.");

            var name = dto.Name.Trim();
            if (await _context.Organizations.AnyAsync(o => o.Id != id && o.Name == name))
                return BadRequest("An organization with this name already exists.");

            org.Name = name;
            org.ContactInfo = dto.ContactInfo;
            org.SubscriptionEnd = dto.SubscriptionEnd?.ToUniversalTime();
            org.IsActive = dto.IsActive;

            await _context.SaveChangesAsync();
            return Ok(new { Message = "Organization updated." });
        }
    }

    public class CreateOrganizationDto
    {
        public string Name { get; set; } = string.Empty;
        public OrganizationType Type { get; set; } = OrganizationType.Hospital;
        public string? ContactInfo { get; set; }
        public DateTime? SubscriptionEnd { get; set; }
        public string AdminUsername { get; set; } = string.Empty;
        public string AdminPassword { get; set; } = string.Empty;
        public string? AdminFullName { get; set; }
    }

    public class UpdateOrganizationDto
    {
        public string Name { get; set; } = string.Empty;
        public string? ContactInfo { get; set; }
        public DateTime? SubscriptionEnd { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
