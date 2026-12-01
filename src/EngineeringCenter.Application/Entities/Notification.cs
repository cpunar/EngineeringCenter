namespace EngineeringCenter.Application.Entities;

// In-app notification for one user.
public class Notification : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public string Title { get; set; } = null!;
    public string? Body { get; set; }
    public string? LinkPath { get; set; }          // e.g. "/fault-reports"
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAt { get; set; }
}
