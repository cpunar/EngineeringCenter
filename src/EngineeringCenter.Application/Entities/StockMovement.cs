using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

// One line of the stock ledger. Quantities are never edited; mistakes are fixed with a new line.
public class StockMovement : ITenantEntity
{
    public long Id { get; set; }
    public int? OrganizationId { get; set; }
    public int PartId { get; set; }
    public Part Part { get; set; } = null!;
    public StockMovementType Type { get; set; }
    public int QuantityChange { get; set; }        // + for In/Return, - for Out, +/- for Adjustment
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string? ByUsername { get; set; }        // who recorded it
    public string? TakenByUsername { get; set; }   // who took the part (Out) or brought it back (Return)
    public string? TicketNumber { get; set; }      // the ticket it was used for
    public int? PartRequestId { get; set; }
    public string? SerialNumber { get; set; }
    public string? Note { get; set; }
}
