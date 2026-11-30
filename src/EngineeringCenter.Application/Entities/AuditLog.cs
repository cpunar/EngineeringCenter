namespace EngineeringCenter.Application.Entities;

// Written in the same SaveChanges as the change it describes.
public class AuditLog : ITenantEntity
{
    public long Id { get; set; }
    public int? OrganizationId { get; set; }
    public DateTime At { get; set; } = DateTime.UtcNow;
    public string? ActorUsername { get; set; }
    public string Action { get; set; } = null!;      // e.g. "user.create", "team.update"
    public string EntityType { get; set; } = null!;
    public string? EntityId { get; set; }
    public string? Details { get; set; }
}
