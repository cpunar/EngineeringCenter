namespace EngineeringCenter.Application.Entities;

// A device a department technician is responsible for. A device can have several technicians.
public class DeviceTechnicianAssignment : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }

    public int DeviceId { get; set; }
    public Device Device { get; set; } = null!;

    public int TechnicianUserId { get; set; }
    public User Technician { get; set; } = null!;

    public string? AssignedByUsername { get; set; }
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;

    // True while the technician is deactivated and no replacement was chosen yet
    // ("needs a technician"). The department's engineers look after the device meanwhile.
    public bool IsOrphaned { get; set; }
}
