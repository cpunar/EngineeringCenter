using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

public class CompanyContact : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Role { get; set; }
    public string? Phone { get; set; }
    public string? Email { get; set; }
}
