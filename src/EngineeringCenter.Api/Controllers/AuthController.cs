using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration; // <-- THIS WAS MISSING
using Microsoft.IdentityModel.Tokens;
using System;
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
        public async Task<IActionResult> Login([FromBody] LoginDto request)
        {
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Username == request.Username);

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

            var token = GenerateJwtToken(user.Username, user.Role.ToString());

            return Ok(new
            {
                Token = token,
                Username = user.Username,
                FullName = user.FullName,
                Role = user.Role.ToString()
            });
        }

        private static readonly PasswordHasher<AppUser> Hasher = new();

        // ASP.NET Identity v3 hashes are base64 and always start with "AQAAAA".
        // This stops a stored hash string from being accepted as a plain-text password.
        private static bool IsHashed(string value) =>
            value.Length > 60 && value.StartsWith("AQAAAA", StringComparison.Ordinal);

        private string GenerateJwtToken(string username, string role)
        {
            var securityKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_config["Jwt:Key"]!));
            var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

            var claims = new[]
            {
                new Claim(ClaimTypes.NameIdentifier, username),
                new Claim(ClaimTypes.Role, role)
            };

            var token = new JwtSecurityToken(
                _config["Jwt:Issuer"],
                _config["Jwt:Audience"],
                claims,
                expires: DateTime.Now.AddHours(8),
                signingCredentials: credentials);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }
    }

    public class LoginDto
    {
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }
}