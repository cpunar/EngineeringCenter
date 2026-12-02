using EngineeringCenter.Api.Dtos;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration; // <-- THIS WAS MISSING
using Microsoft.IdentityModel.Tokens;
using System;
using System.Collections.Generic;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using AppUser = EngineeringCenter.Application.Entities.User;

namespace EngineeringCenter.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class AuthController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _config;

        public AuthController(AppDbContext context, IConfiguration config)
        {
            _context = context;
            _config = config;
        }

        [HttpPost("login")]
        public async Task<IActionResult> Login([FromBody] LoginRequest request)
        {
            // Nobody is logged in yet, so the organization filter must be skipped for this lookup.
            var user = await _context.Users.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.Username == request.Username);

            if (user == null || !user.IsActive)
            {
                return Unauthorized(new { Message = "Invalid username or password." });
            }

            bool stored = IsHashed(user.PasswordHash);
            if (stored)
            {
                var result = Hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
                if (result == PasswordVerificationResult.Failed)
                    return Unauthorized(new { Message = "Invalid username or password." });

                if (result == PasswordVerificationResult.SuccessRehashNeeded)
                {
                    user.PasswordHash = Hasher.HashPassword(user, request.Password);
                    await _context.SaveChangesAsync();
                }
            }
            else
            {
                // Legacy account still holding a plain-text password: accept it once,
                // then replace it with a hash so it is never stored in plain text again.
                bool match = CryptographicOperations.FixedTimeEquals(
                    Encoding.UTF8.GetBytes(user.PasswordHash),
                    Encoding.UTF8.GetBytes(request.Password));
                if (!match)
                    return Unauthorized(new { Message = "Invalid username or password." });

                user.PasswordHash = Hasher.HashPassword(user, request.Password);
                await _context.SaveChangesAsync();
            }

            // Block users of disabled or expired organizations (the platform owner has none).
            string? orgName = null;
            string? orgType = null;
            List<string>? modules = null;
            int? maxUsers = null;
            bool separateDuties = false;
            if (user.OrganizationId != null)
            {
                var org = await _context.Organizations.FirstOrDefaultAsync(o => o.Id == user.OrganizationId);
                if (org == null || !org.IsActive)
                    return StatusCode(403, new { Message = "This organization is disabled." });
                if (org.SubscriptionEnd != null && org.SubscriptionEnd < DateTime.UtcNow)
                    return StatusCode(403, new { Message = "The subscription has expired." });
                orgName = org.Name;
                orgType = org.Type.ToString();
                modules = Application.Tenancy.ModuleCatalog.Effective(org);
                maxUsers = Application.Tenancy.ModuleCatalog.EffectiveMaxUsers(org);
                separateDuties = org.SeparateDuties;
                // the mobile app is a feature the owner can switch off per organization
                if (Request.Headers["X-Client"] == "mobile" && !modules.Contains(Application.Tenancy.ModuleCatalog.MobileApp))
                    return StatusCode(403, new { Message = "The mobile app is not included in your plan." });
            }
            else if (user.Role != Application.Enums.UserRole.SuperAdmin)
            {
                return StatusCode(403, new { Message = "This account does not belong to an organization." });
            }

            var perms = new List<string>();
            if (user.HasOverview) perms.Add("overview");
            if (user.IsRequestsOfficer) perms.Add("requests");
            if (user.IsStoreKeeper) perms.Add("store");

            var token = GenerateJwtToken(user.Username, user.Role.ToString(), user.OrganizationId, perms);

            return Ok(new
            {
                Token = token,
                Username = user.Username,
                FullName = user.FullName,
                Role = user.Role.ToString(),
                Permissions = perms,
                OrganizationId = user.OrganizationId,
                OrganizationName = orgName,
                OrganizationType = orgType,
                Modules = modules,
                MaxUsers = maxUsers,
                SeparateDuties = separateDuties
            });
        }

        private static readonly PasswordHasher<AppUser> Hasher = new();

        // ASP.NET Identity v3 hashes are base64 and always start with "AQAAAA".
        // This stops a stored hash string from being accepted as a plain-text password.
        private static bool IsHashed(string value) =>
            value.Length > 60 && value.StartsWith("AQAAAA", StringComparison.Ordinal);

        private string GenerateJwtToken(string username, string role, int? organizationId, IEnumerable<string> perms)
        {
            var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, username),
                new Claim(ClaimTypes.Role, role)
            };
            if (organizationId != null)
                claims.Add(new Claim("org", organizationId.Value.ToString()));
            foreach (var p in perms) claims.Add(new Claim("perm", p));

            var token = new JwtSecurityToken(
                _config["Jwt:Issuer"],
                _config["Jwt:Audience"],
                claims,
                expires: DateTime.Now.AddHours(8),
                signingCredentials: credentials);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }
}