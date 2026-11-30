using EngineeringCenter.Application.Enums;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EngineeringCenter.Api.Controllers
{
    // Vendor field teams. Reading: management, IT and team leads. Writing: IT only.
    [Authorize(Roles = "Admin,VendorIT,VendorManagement,TeamLead")]
    [ApiController]
    [Route("api/[controller]")]
    public class TeamsController : ControllerBase
    {
        private readonly AppDbContext _context;
        public TeamsController(AppDbContext context) { _context = context; }
        private string? Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var teams = await _context.Teams.OrderBy(t => t.Name).Select(t => new
            {
                t.Id, t.Name, t.IsActive, t.LeadUserId,
                LeadName = _context.Users.Where(u => u.Id == t.LeadUserId).Select(u => u.FullName ?? u.Username).FirstOrDefault(),
                Members = t.Members.Select(m => new { m.UserId, Name = m.User.FullName ?? m.User.Username, Role = m.User.Role.ToString() }).ToList()
            }).ToListAsync();
            return Ok(teams);
        }

        [Authorize(Roles = "Admin,VendorIT")]
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] TeamDto dto)
        {
            var error = await ValidateAsync(dto, null);
            if (error != null) return BadRequest(error);

            var team = new Team { Name = dto.Name.Trim(), LeadUserId = dto.LeadUserId, IsActive = true };
            foreach (var uid in dto.MemberIds.Distinct()) team.Members.Add(new TeamMember { UserId = uid });
            _context.Teams.Add(team);
            _context.Audit(Me, "team.create", nameof(Team), team.Name, $"members={team.Members.Count}");
            await _context.SaveChangesAsync();                       // team + audit row in one save
            return Ok(new { team.Id });
        }

        [Authorize(Roles = "Admin,VendorIT")]
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] TeamDto dto)
        {
            var team = await _context.Teams.Include(t => t.Members).FirstOrDefaultAsync(t => t.Id == id);
            if (team == null) return NotFound("Team not found.");
            var error = await ValidateAsync(dto, id);
            if (error != null) return BadRequest(error);

            team.Name = dto.Name.Trim();
            team.LeadUserId = dto.LeadUserId;
            team.IsActive = dto.IsActive;
            var wanted = dto.MemberIds.Distinct().ToHashSet();
            _context.TeamMembers.RemoveRange(team.Members.Where(m => !wanted.Contains(m.UserId)));
            var have = team.Members.Select(m => m.UserId).ToHashSet();
            foreach (var uid in wanted.Where(u => !have.Contains(u))) team.Members.Add(new TeamMember { UserId = uid });

            _context.Audit(Me, "team.update", nameof(Team), id, $"name={team.Name}; members={wanted.Count}; active={team.IsActive}");
            await _context.SaveChangesAsync();                       // change + audit row in one save
            return Ok(new { Message = "Updated." });
        }

        [Authorize(Roles = "Admin,VendorIT")]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var team = await _context.Teams.FirstOrDefaultAsync(t => t.Id == id);
            if (team == null) return NotFound("Team not found.");
            _context.Teams.Remove(team);
            _context.Audit(Me, "team.delete", nameof(Team), id, $"name={team.Name}");
            await _context.SaveChangesAsync();
            return Ok(new { Message = "Deleted." });
        }

        // Members and the lead must be active users of THIS organization (the query filter enforces it).
        private async Task<string?> ValidateAsync(TeamDto dto, int? existingId)
        {
            if (string.IsNullOrWhiteSpace(dto.Name)) return "Team name is required.";
            var name = dto.Name.Trim();
            if (await _context.Teams.AnyAsync(t => t.Name == name && t.Id != existingId)) return "A team with this name already exists.";

            var ids = dto.MemberIds.Distinct().ToList();
            if (dto.LeadUserId != null && !ids.Contains(dto.LeadUserId.Value)) ids.Add(dto.LeadUserId.Value);
            var valid = await _context.Users.CountAsync(u => ids.Contains(u.Id) && u.IsActive &&
                (u.Role == UserRole.FieldEngineer || u.Role == UserRole.TeamLead));
            if (valid != ids.Count) return "Members must be active engineers or team leads of this organization.";
            return null;
        }
    }

    public class TeamDto
    {
        public string Name { get; set; } = string.Empty;
        public int? LeadUserId { get; set; }
        public bool IsActive { get; set; } = true;
        public int[] MemberIds { get; set; } = Array.Empty<int>();
    }
}
