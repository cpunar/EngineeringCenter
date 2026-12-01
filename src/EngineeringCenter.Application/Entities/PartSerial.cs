using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

public class PartSerial : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int PartId { get; set; }
    public Part Part { get; set; } = null!;
    public string SerialNumber { get; set; } = null!;
    public PartSerialStatus Status { get; set; } = PartSerialStatus.InStock;
}
