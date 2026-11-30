namespace EngineeringCenter.Application.Entities;

// A field team of a vendor organization.
public class Team : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public string Name { get; set; } = null!;
    public int? LeadUserId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public ICollection<TeamMember> Members { get; set; } = new List<TeamMember>();
}
