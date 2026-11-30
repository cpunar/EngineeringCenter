using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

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
