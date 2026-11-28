namespace EngineeringCenter.Application.Tenancy
{
    // Tells the database layer which organization the current request belongs to.
    public interface ITenantProvider
    {
        // Null = no organization (not logged in, or the platform owner).
        int? OrganizationId { get; }
    }
}
