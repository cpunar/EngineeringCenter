using EngineeringCenter.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Security.Claims;

namespace EngineeringCenter.Api.Tenancy;

// Put on a controller: [RequireModule("inventory")]. Organizations whose plan (or the owner's switches) does not
// include the module get 403 from every endpoint of it. The platform owner has no organization and is not blocked.
public class RequireModuleAttribute : TypeFilterAttribute
{
    public RequireModuleAttribute(string module) : base(typeof(RequireModuleFilter)) { Arguments = new object[] { module }; }
}

public class RequireModuleFilter : IAsyncActionFilter
{
    private readonly string _module;
    private readonly ModuleAccess _access;
    public RequireModuleFilter(string module, ModuleAccess access) { _module = module; _access = access; }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var org = context.HttpContext.User.FindFirst(HttpTenantProvider.ClaimName)?.Value;
        if (int.TryParse(org, out var orgId) && !await _access.IsEnabledAsync(orgId, _module))
        {
            context.Result = new ObjectResult("This feature is not included in your plan.") { StatusCode = 403 };
            return;
        }
        await next();
    }
}
