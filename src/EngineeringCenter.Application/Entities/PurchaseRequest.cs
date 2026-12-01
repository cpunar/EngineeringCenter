using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

// Created automatically when a part request cannot be filled from stock.
public class PurchaseRequest : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int PartId { get; set; }
    public Part Part { get; set; } = null!;
    public int Quantity { get; set; }
    public PurchaseRequestStatus Status { get; set; } = PurchaseRequestStatus.Open;
    public int? PartRequestId { get; set; }
    public string? CreatedByUsername { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? Note { get; set; }
}
