using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

// Faulty parts are recorded separately from stock.
public class FaultyPartRecord : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int PartId { get; set; }
    public Part Part { get; set; } = null!;
    public int Quantity { get; set; } = 1;
    public string? SerialNumber { get; set; }
    public string? TicketNumber { get; set; }
    public string? ReturnedByUsername { get; set; }
    public string? RecordedByUsername { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string? Note { get; set; }
    public bool IsDisposed { get; set; }
    public DateTime? DisposedAt { get; set; }
}
