using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

// The ticket history: every step is logged.
public class TicketEvent : ITenantEntity
{
    public long Id { get; set; }
    public int? OrganizationId { get; set; }
    public int TicketId { get; set; }
    public Ticket Ticket { get; set; } = null!;
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string? ByUsername { get; set; }
    public string Action { get; set; } = null!;
    public TicketStatus? FromStatus { get; set; }
    public TicketStatus? ToStatus { get; set; }
    public string? Note { get; set; }
}
