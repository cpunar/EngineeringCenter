using EngineeringCenter.Api.Dtos;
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
        private readonly Infrastructure.Services.ModuleAccess _access;

        public OrganizationsController(AppDbContext context, Infrastructure.Services.ModuleAccess access)
        {
            _context = context;
            _access = access;
        }

        // Everything the owner screen needs to draw the plan and module switches.
        [HttpGet("catalog")]
        public IActionResult Catalog() => Ok(new
        {
            Plans = Enum.GetValues<PlanType>().Select(p => new { Key = (int)p, Name = p.ToString(), MaxUsers = Application.Tenancy.ModuleCatalog.DefaultMaxUsers(p),
                Hospital = Application.Tenancy.ModuleCatalog.Defaults(OrganizationType.Hospital, p), Vendor = Application.Tenancy.ModuleCatalog.Defaults(OrganizationType.Vendor, p) }),
            Hospital = Application.Tenancy.ModuleCatalog.ForType(OrganizationType.Hospital).Select(m => new { m.Key, m.Label }),
            Vendor = Application.Tenancy.ModuleCatalog.ForType(OrganizationType.Vendor).Select(m => new { m.Key, m.Label })
        });

        private static string? Validate(int? maxUsers) => maxUsers is < 1 ? "The user limit must be at least 1." : null;

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var raw = await _context.Organizations
                .OrderBy(o => o.Name)
                .Select(o => new
                {
                    Org = o,
                    UserCount = _context.Users.IgnoreQueryFilters().Count(u => u.OrganizationId == o.Id),
                    ActiveUsers = _context.Users.IgnoreQueryFilters().Count(u => u.OrganizationId == o.Id && u.IsActive)
                })
                .ToListAsync();

            var orgs = raw.Select(x => new
            {
                x.Org.Id, x.Org.Name, Type = x.Org.Type.ToString(), x.Org.ContactInfo, x.Org.IsActive, x.Org.SubscriptionEnd, x.Org.CreatedAt,
                x.UserCount, x.ActiveUsers,
                Plan = (int)x.Org.Plan, x.Org.SeparateDuties, x.Org.MaxUsers, EffectiveMaxUsers = Application.Tenancy.ModuleCatalog.EffectiveMaxUsers(x.Org),
                Modules = Application.Tenancy.ModuleCatalog.Effective(x.Org), CustomModules = x.Org.ModulesOverride != null
            });
            return Ok(orgs);
        }

        // Creates the organization together with its first admin account.
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateOrganizationRequest dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest("Organization name is required.");
            if (string.IsNullOrWhiteSpace(dto.AdminUsername))
                return BadRequest("Admin username is required.");
            if (string.IsNullOrWhiteSpace(dto.AdminPassword) || dto.AdminPassword.Length < MinPasswordLength)
                return BadRequest($"Password must be at least {MinPasswordLength} characters.");

            var limitError = Validate(dto.MaxUsers);
            if (limitError != null) return BadRequest(limitError);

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
                IsActive = true,
                Plan = dto.Plan,
                SeparateDuties = dto.SeparateDuties,
                MaxUsers = dto.MaxUsers,
                ModulesOverride = dto.Modules == null ? null : string.Join(',', Application.Tenancy.ModuleCatalog.Clean(dto.Type, dto.Modules))
            };
            _context.Organizations.Add(org);
            await _context.SaveChangesAsync();

            var admin = new User
            {
                OrganizationId = org.Id,
                Username = dto.AdminUsername.Trim(),
                FullName = dto.AdminFullName,
                Role = RoleRules.FirstAccountRole(org.Type, org.SeparateDuties),
                IsActive = true
            };
            admin.PasswordHash = Hasher.HashPassword(admin, dto.AdminPassword);
            _context.Users.Add(admin);
            await _context.SaveChangesAsync();

            return Ok(new { Message = "Organization created.", org.Id });
        }

        // Change name, contact, subscription end date, or switch the organization on/off.
        [HttpPut("{id}")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateOrganizationRequest dto)
        {
            var org = await _context.Organizations.FirstOrDefaultAsync(o => o.Id == id);
            if (org == null) return NotFound("Organization not found.");

            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest("Organization name is required.");

            var name = dto.Name.Trim();
            if (await _context.Organizations.AnyAsync(o => o.Id != id && o.Name == name))
                return BadRequest("An organization with this name already exists.");

            var limitError = Validate(dto.MaxUsers);
            if (limitError != null) return BadRequest(limitError);

            // Turning separate duties on needs someone from management to hand the system over to.
            if (dto.SeparateDuties && !org.SeparateDuties &&
                !await _context.Users.IgnoreQueryFilters().AnyAsync(u => u.OrganizationId == id && u.IsActive && (u.Role == UserRole.Manager || u.Role == UserRole.VendorManagement)))
                return BadRequest("Create an active management account in this organization first, then switch separate duties on.");

            var before = $"plan={org.Plan}; separate={org.SeparateDuties}; maxUsers={Application.Tenancy.ModuleCatalog.EffectiveMaxUsers(org)}; modules={string.Join('|', Application.Tenancy.ModuleCatalog.Effective(org))}";
            org.Name = name;
            org.ContactInfo = dto.ContactInfo;
            org.SubscriptionEnd = dto.SubscriptionEnd?.ToUniversalTime();
            org.IsActive = dto.IsActive;
            org.Plan = dto.Plan;
            org.SeparateDuties = dto.SeparateDuties;
            org.MaxUsers = dto.MaxUsers;
            org.ModulesOverride = dto.Modules == null ? null : string.Join(',', Application.Tenancy.ModuleCatalog.Clean(org.Type, dto.Modules));
            var after = $"plan={org.Plan}; separate={org.SeparateDuties}; maxUsers={Application.Tenancy.ModuleCatalog.EffectiveMaxUsers(org)}; modules={string.Join('|', Application.Tenancy.ModuleCatalog.Effective(org))}";
            // the change is written to the organization's own audit log, in the same save
            if (before != after)
                _context.AuditLogs.Add(new AuditLog { OrganizationId = org.Id, ActorUsername = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "owner", Action = "org.plan", EntityType = nameof(Organization), EntityId = org.Name, Details = $"{before} => {after}" });

            await _context.SaveChangesAsync();
            _access.Invalidate(id);                                      // the new plan applies at once
            return Ok(new { Message = "Organization updated." });
        }
    }
}
