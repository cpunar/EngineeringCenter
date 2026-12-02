using EngineeringCenter.Application.Enums;
using EngineeringCenter.Application.Tenancy;
using EngineeringCenter.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Claims;

namespace EngineeringCenter.Api.Tenancy;

// Put on a controller or action that belongs to management (approvals, deletions, contracts, the audit log).
// In an organization where the owner switched on separate duties, IT accounts (Admin / VendorIT) get 403.
// Everywhere else nothing changes.
public class RequireManagementAttribute : TypeFilterAttribute
{
    public RequireManagementAttribute() : base(typeof(RequireManagementFilter)) { }
}

public class RequireManagementFilter : IAsyncActionFilter
{
    private readonly ModuleAccess _access;
    public RequireManagementFilter(ModuleAccess access) { _access = access; }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var user = context.HttpContext.User;
        if (int.TryParse(user.FindFirst(HttpTenantProvider.ClaimName)?.Value, out var orgId)
            && Enum.TryParse<UserRole>(user.FindFirst(ClaimTypes.Role)?.Value, out var role)
            && !DutyRules.MayUseManagementFeature(role, await _access.IsSeparatedAsync(orgId)))
        {
            context.Result = new ObjectResult("In this organization this belongs to management.") { StatusCode = 403 };
            return;
        }
        await next();
    }
}
