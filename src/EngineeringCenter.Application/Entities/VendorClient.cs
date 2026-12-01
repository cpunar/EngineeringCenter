using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

// A client of the vendor. Linked clients are hospitals on the platform; others are off-platform.
public class VendorClient : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public string Name { get; set; } = null!;
    public ClientKind Kind { get; set; } = ClientKind.OffPlatform;
    public int? HospitalOrganizationId { get; set; }          // set when linked to a hospital
    public DateOnly? ContractStart { get; set; }
    public DateOnly? ContractEnd { get; set; }
    public ActivationRule ActivationRule { get; set; } = ActivationRule.Automatic;   // set by the vendor only
    public int LetterExpiryDays { get; set; } = 14;
    public bool FirstTicketConfirmed { get; set; }            // the first ticket of a client needs one-time confirmation
    public int? DefaultJobTypeId { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
