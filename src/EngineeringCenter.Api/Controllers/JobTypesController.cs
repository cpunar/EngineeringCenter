using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Api.Dtos;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Application.Tenancy;
using EngineeringCenter.Infrastructure.Persistence;
using EngineeringCenter.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EngineeringCenter.Api.Controllers;

[Authorize(Roles = "VendorManagement,VendorIT,TeamLead")]
[RequireModule("tickets")]
[ApiController]
[Route("api/job-types")]
public class JobTypesController : ControllerBase
{
    private readonly AppDbContext _db;
    public JobTypesController(AppDbContext db) { _db = db; }
    private string? Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    [HttpGet]
    public async Task<IActionResult> List() => Ok(await _db.JobTypes.OrderBy(j => j.Name).Select(j => new { j.Id, j.Name, j.TimeLimitMinutes, j.IsActive }).ToListAsync());

    [Authorize(Roles = "VendorManagement,VendorIT")]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SaveJobTypeRequest dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Name)) return BadRequest("The name is required.");
        if (dto.TimeLimitMinutes < 1) return BadRequest("The time limit must be positive.");
        var name = dto.Name.Trim();
        if (await _db.JobTypes.AnyAsync(j => j.Name == name)) return BadRequest("This job type already exists.");
        var j = new JobType { Name = name, TimeLimitMinutes = dto.TimeLimitMinutes };
        _db.JobTypes.Add(j);
        _db.Audit(Me, "jobtype.create", nameof(JobType), name, $"limit={dto.TimeLimitMinutes}min");
        await _db.SaveChangesAsync();
        return Ok(new { j.Id });
    }

    // A changed limit applies to new tickets only (each ticket keeps its own snapshot).
    [Authorize(Roles = "VendorManagement,VendorIT")]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] SaveJobTypeRequest dto)
    {
        var j = await _db.JobTypes.FirstOrDefaultAsync(x => x.Id == id);
        if (j == null) return NotFound("Job type not found.");
        if (string.IsNullOrWhiteSpace(dto.Name) || dto.TimeLimitMinutes < 1) return BadRequest("Name and a positive time limit are required.");
        var name = dto.Name.Trim();
        if (await _db.JobTypes.AnyAsync(x => x.Name == name && x.Id != id)) return BadRequest("This job type already exists.");
        _db.Audit(Me, "jobtype.update", nameof(JobType), j.Name, $"limit {j.TimeLimitMinutes} -> {dto.TimeLimitMinutes}; active={dto.IsActive}");
        j.Name = name; j.TimeLimitMinutes = dto.TimeLimitMinutes; j.IsActive = dto.IsActive;
        await _db.SaveChangesAsync();
        return Ok();
    }
}
