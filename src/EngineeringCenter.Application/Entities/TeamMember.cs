namespace EngineeringCenter.Application.Entities;

public class TeamMember : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int TeamId { get; set; }
    public Team Team { get; set; } = null!;
    public int UserId { get; set; }
    public User User { get; set; } = null!;
}
