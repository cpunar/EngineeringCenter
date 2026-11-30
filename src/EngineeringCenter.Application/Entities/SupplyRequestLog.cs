using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

public class SupplyRequestLog : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int RequestId { get; set; }
    public SupplyRequest Request { get; set; } = null!;
    public SupplyRequestStage? FromStage { get; set; }
    public SupplyRequestStage ToStage { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string? ByUsername { get; set; }
    public string? Note { get; set; }
}
