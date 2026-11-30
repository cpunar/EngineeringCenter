using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

public class ContractDevice : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int ContractId { get; set; }
    public Contract Contract { get; set; } = null!;
    public int DeviceId { get; set; }
    public Device Device { get; set; } = null!;
}
