using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

public class DeviceTypePart : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int DeviceTypeId { get; set; }
    public DeviceType DeviceType { get; set; } = null!;
    public string Name { get; set; } = null!;
}
