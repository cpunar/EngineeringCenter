using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

// An engineer asks for a part; the inventory keeper approves (issues) or rejects it.
public class PartRequest : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int PartId { get; set; }
    public Part Part { get; set; } = null!;
    public int Quantity { get; set; } = 1;
    public string RequestedByUsername { get; set; } = null!;
    public string? TicketNumber { get; set; }
    public string? Note { get; set; }
    public PartRequestStatus Status { get; set; } = PartRequestStatus.Pending;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? DecidedByUsername { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }
}
