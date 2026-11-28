using EngineeringCenter.Application.Tenancy;

namespace EngineeringCenter.Api.Tenancy
{
    // Reads the organization id from the logged-in user's token ("org" claim).
    public class HttpTenantProvider : ITenantProvider
    {
        public const string ClaimName = "org";
        private readonly IHttpContextAccessor _accessor;

        public HttpTenantProvider(IHttpContextAccessor accessor)
        {
            _accessor = accessor;
        }

        public int? OrganizationId
        {
            get
            {
                var value = _accessor.HttpContext?.User.FindFirst(ClaimName)?.Value;
                return int.TryParse(value, out var id) ? id : null;
            }
        }
    }
}
