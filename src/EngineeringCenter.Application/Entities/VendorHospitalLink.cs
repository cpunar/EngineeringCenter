using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

// The agreement between a hospital and a vendor. It belongs to both organizations, so it is NOT a
// tenant table: it is always read with an explicit filter on the caller's own side.
// The hospital creates an invitation (its acceptance); the vendor redeems the code (its acceptance).
public class VendorHospitalLink
{
    public int Id { get; set; }
    public string Code { get; set; } = null!;
    public int HospitalOrganizationId { get; set; }
    public int? VendorOrganizationId { get; set; }
    public int? VendorClientId { get; set; }
    public ClientKind Kind { get; set; } = ClientKind.PerCall;
    public DateOnly? ContractStart { get; set; }
    public DateOnly? ContractEnd { get; set; }
    public LinkStatus Status { get; set; } = LinkStatus.Invited;
    public string? CreatedBy { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime ExpiresAt { get; set; }
    public string? RedeemedBy { get; set; }
    public DateTime? RedeemedAt { get; set; }
}
