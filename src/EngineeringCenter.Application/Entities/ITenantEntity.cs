namespace EngineeringCenter.Application.Entities
{
    // Implemented by every table whose rows belong to one organization.
    public interface ITenantEntity
    {
        int? OrganizationId { get; set; }
    }
}
