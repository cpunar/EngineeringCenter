using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

public class TicketReport : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public ReportKind Kind { get; set; }
    public string Text { get; set; } = null!;
    public string? ByUsername { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public int? HospitalDocumentId { get; set; }               // the copy saved in the hospital's documents
}
