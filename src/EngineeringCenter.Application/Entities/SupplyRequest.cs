using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

public class SupplyRequest : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;
    public string RequestNumber { get; set; } = null!;   // طلب إمداد: official number, typed
    public SupplyRequestKind Kind { get; set; }
    public string ItemName { get; set; } = null!;
    public int Quantity { get; set; } = 1;
    public string? Notes { get; set; }
    public SupplyRequestStage Stage { get; set; } = SupplyRequestStage.Requested;
    public string? SupplyOrderNumber { get; set; }       // أمر التوريد: official number, typed on approval
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;   // filled automatically
    public DateTime? UpdatedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public int? RedoOfId { get; set; }                   // a redo points at the cancelled original
    public SupplyRequest? RedoOf { get; set; }
    public bool IsArchived { get; set; }
    public string? CreatedByUsername { get; set; }
    public ICollection<SupplyRequestLog> Logs { get; set; } = new List<SupplyRequestLog>();
}
