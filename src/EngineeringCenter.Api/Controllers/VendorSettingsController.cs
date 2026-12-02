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

// Working hours of the vendor, set by its administrator.
[Authorize(Roles = "VendorIT,VendorManagement,TeamLead")]
[RequireModule("tickets")]
[ApiController]
[Route("api/vendor-settings")]
public class VendorSettingsController : ControllerBase
{
    private readonly AppDbContext _db;
    public VendorSettingsController(AppDbContext db) { _db = db; }
    private string? Me => User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var s = await _db.VendorSettings.FirstOrDefaultAsync() ?? new VendorSettings();
        return Ok(new { s.WorkStartMinute, s.WorkEndMinute, s.WorkDays, s.UtcOffsetMinutes });
    }

    [Authorize(Roles = "VendorIT")]
    [HttpPut]
    public async Task<IActionResult> Save([FromBody] SaveVendorSettingsRequest dto)
    {
        if (dto.WorkStartMinute < 0 || dto.WorkEndMinute > 24 * 60 || dto.WorkEndMinute <= dto.WorkStartMinute) return BadRequest("The end of the working day must be after its start.");
        if (dto.WorkDays < 1 || dto.WorkDays > 127) return BadRequest("Choose at least one working day.");
        if (dto.UtcOffsetMinutes < -720 || dto.UtcOffsetMinutes > 840) return BadRequest("Invalid time zone offset.");
        var s = await _db.VendorSettings.FirstOrDefaultAsync();
        if (s == null) { s = new VendorSettings(); _db.VendorSettings.Add(s); }
        s.WorkStartMinute = dto.WorkStartMinute; s.WorkEndMinute = dto.WorkEndMinute; s.WorkDays = dto.WorkDays; s.UtcOffsetMinutes = dto.UtcOffsetMinutes;
        _db.Audit(Me, "settings.workhours", nameof(VendorSettings), "working-hours", $"{dto.WorkStartMinute}-{dto.WorkEndMinute}; days={dto.WorkDays}; utc{dto.UtcOffsetMinutes:+0;-0}");
        await _db.SaveChangesAsync();
        return Ok();
    }
}
