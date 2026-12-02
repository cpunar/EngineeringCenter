using EngineeringCenter.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EngineeringCenter.Api.Controllers;

// What the logged-in organization may use right now. The web and mobile apps ask for it when they start,
// so a change by the platform owner shows up without logging in again.
[Authorize]
[ApiController]
[Route("api/account")]
public class AccountController : ControllerBase
{
    private readonly ModuleAccess _access;
    private readonly Application.Tenancy.ITenantProvider _tenant;
    public AccountController(ModuleAccess access, Application.Tenancy.ITenantProvider tenant) { _access = access; _tenant = tenant; }

    [HttpGet("modules")]
    public async Task<IActionResult> Modules()
    {
        if (_tenant.OrganizationId == null) return Ok(new { Modules = Array.Empty<string>(), MaxUsers = (int?)null, SeparateDuties = false });
        var a = await _access.GetAsync(_tenant.OrganizationId.Value);
        return Ok(new { Modules = a?.Modules.ToArray() ?? Array.Empty<string>(), a?.MaxUsers, SeparateDuties = a?.SeparateDuties ?? false });
    }
}
