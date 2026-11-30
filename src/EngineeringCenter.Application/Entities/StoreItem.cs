using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

public class StoreItem : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public string Name { get; set; } = null!;
    public int Quantity { get; set; } = 1;
    public int? SourceDeviceId { get; set; }
    public Device? SourceDevice { get; set; }
    public string? SourceLabel { get; set; }
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;
    public string? Notes { get; set; }
    public string? CreatedByUsername { get; set; }
    public ICollection<StoreItemDocument> Documents { get; set; } = new List<StoreItemDocument>();
}
