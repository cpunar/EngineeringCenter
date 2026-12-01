using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

public class Ticket : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }                   // the vendor
    public int Seq { get; set; }
    public string Number { get; set; } = null!;                // T-000001
    public int VendorClientId { get; set; }
    public VendorClient VendorClient { get; set; } = null!;
    public int? JobTypeId { get; set; }
    public int TimeLimitMinutes { get; set; }                  // snapshot of the job type's limit
    public string Title { get; set; } = null!;
    public string? Description { get; set; }
    public TicketStatus Status { get; set; }
    public TicketCoverage Coverage { get; set; }

    // what the vendor may see about the device (a snapshot; never the hospital's own record)
    public int? HospitalOrganizationId { get; set; }
    public int? HospitalDeviceId { get; set; }
    public int? HospitalDepartmentId { get; set; }
    public string? DeviceDescription { get; set; }
    public string? DeviceSerial { get; set; }
    public string? DeviceLocation { get; set; }

    public int? MaintenancePlanId { get; set; }                // set for a periodic visit

    public string RequestedByUsername { get; set; } = null!;
    public bool RequestedByHospital { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? AssignedToUsername { get; set; }

    // activation (rule snapshot: changing the client's rule later does not affect this ticket)
    public ActivationRule RuleUsed { get; set; }
    public bool NeedsFirstConfirmation { get; set; }
    public DateTime? LetterDeadline { get; set; }
    public string? LetterNumber { get; set; }
    public DateTime? LetterDate { get; set; }
    public string? LetterScanPath { get; set; }
    public DateTime? ActivatedAt { get; set; }

    // overdue clock (working minutes; paused while waiting for a part or the client)
    public DateTime? DueAt { get; set; }
    public int RemainingMinutes { get; set; }
    public bool IsWaitingForClient { get; set; }
    public string? DelayNote { get; set; }                     // shown to the hospital
    public DateTime? ClosedAt { get; set; }
}
