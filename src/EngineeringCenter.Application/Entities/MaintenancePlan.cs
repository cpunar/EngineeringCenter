namespace EngineeringCenter.Application.Entities;

// A recurring visit of the vendor to one device of a client (for example every 3 months).
public class MaintenancePlan : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int VendorClientId { get; set; }
    public VendorClient VendorClient { get; set; } = null!;

    // a linked hospital's device (snapshot), or free text for an off-platform client
    public int? HospitalDeviceId { get; set; }
    public int? HospitalDepartmentId { get; set; }
    public string DeviceDescription { get; set; } = null!;
    public string? DeviceSerial { get; set; }
    public string? DeviceLocation { get; set; }

    public int IntervalMonths { get; set; } = 3;
    public DateOnly NextDueDate { get; set; }
    public DateOnly? LastDoneDate { get; set; }
    public int ReminderLeadDays { get; set; } = 14;
    public DateOnly? ReminderSentForDue { get; set; }          // the reminder is sent once per due date
    public DateOnly? LateNotifiedForDue { get; set; }          // and so is the "late" alert
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
