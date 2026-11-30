namespace EngineeringCenter.Application.Entities;

// A technician's fault report. It goes to the engineers of the device's department, not to the vendor.
public class FaultReport : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }

    public int DeviceId { get; set; }
    public Device Device { get; set; } = null!;

    public string ReportedByUsername { get; set; } = null!;
    public string Description { get; set; } = null!;
    public DateTime ReportedAt { get; set; } = DateTime.UtcNow;

    public string? HandledByUsername { get; set; }
    public DateTime? HandledAt { get; set; }
    public string? HandledNote { get; set; }
}
