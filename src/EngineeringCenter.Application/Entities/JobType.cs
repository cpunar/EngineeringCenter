using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

public class JobType : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public string Name { get; set; } = null!;
    public int TimeLimitMinutes { get; set; } = 480;           // working minutes
    public bool IsActive { get; set; } = true;
}
