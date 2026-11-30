using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

public class Contract : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public string Number { get; set; } = null!;          // official number, typed by the user
    public int CompanyId { get; set; }
    public Company Company { get; set; } = null!;
    public string? Type { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<ContractDevice> Devices { get; set; } = new List<ContractDevice>();
}
