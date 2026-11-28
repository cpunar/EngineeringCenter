using EngineeringCenter.Application.Tenancy;

namespace EngineeringCenter.Infrastructure.Persistence
{
    // Used by design-time tools (migrations), where there is no logged-in user.
    public class NoTenant : ITenantProvider
    {
        public int? OrganizationId => null;
    }
}
