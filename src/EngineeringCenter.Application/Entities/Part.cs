using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

// A spare part of the vendor, identified by its part number. The quantity is never stored here:
// it is the sum of the stock movements (the ledger).
public class Part : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public string PartNumber { get; set; } = null!;
    public string Name { get; set; } = null!;
    public string? Description { get; set; }
    public int MinimumQuantity { get; set; }      // below this, an alert fires (set by the vendor itself)
    public bool TracksSerials { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? CreatedByUsername { get; set; }
}
