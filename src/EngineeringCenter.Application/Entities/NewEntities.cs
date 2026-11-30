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

public class ContractDevice : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int ContractId { get; set; }
    public Contract Contract { get; set; } = null!;
    public int DeviceId { get; set; }
    public Device Device { get; set; } = null!;
}

public class PartCatalog : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int DeviceTypeId { get; set; }
    public DeviceType DeviceType { get; set; } = null!;
    public string Name { get; set; } = null!;
}

public class MaintenanceEvent : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int DeviceId { get; set; }
    public Device Device { get; set; } = null!;
    public MaintenanceAction Action { get; set; }
    public string? PartName { get; set; }
    public DateOnly Date { get; set; }
    public int? CompanyId { get; set; }
    public Company? Company { get; set; }
    public decimal? Cost { get; set; }
    public string? Notes { get; set; }
    public DateOnly? NextDueDate { get; set; }
    public Guid BatchId { get; set; }                    // events created together share a batch
    public string? CreatedByUsername { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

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

public class StoreItemDocument : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int StoreItemId { get; set; }
    public StoreItem StoreItem { get; set; } = null!;
    public string FilePath { get; set; } = null!;
    public string? OriginalFileName { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}

public class SupplyRequest : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int DepartmentId { get; set; }
    public Department Department { get; set; } = null!;
    public string RequestNumber { get; set; } = null!;   // طلب إمداد: official number, typed
    public RequestKind Kind { get; set; }
    public string ItemName { get; set; } = null!;
    public int Quantity { get; set; } = 1;
    public string? Notes { get; set; }
    public RequestStage Stage { get; set; } = RequestStage.Requested;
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
    public ICollection<RequestLog> Logs { get; set; } = new List<RequestLog>();
}

public class RequestLog : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int RequestId { get; set; }
    public SupplyRequest Request { get; set; } = null!;
    public RequestStage? FromStage { get; set; }
    public RequestStage ToStage { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string? ByUsername { get; set; }
    public string? Note { get; set; }
}
