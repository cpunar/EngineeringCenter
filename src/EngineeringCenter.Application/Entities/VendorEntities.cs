namespace EngineeringCenter.Application.Entities
{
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

    public class TeamMember : ITenantEntity
    {
        public int Id { get; set; }
        public int? OrganizationId { get; set; }
        public int TeamId { get; set; }
        public Team Team { get; set; } = null!;
        public int UserId { get; set; }
        public User User { get; set; } = null!;
    }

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
}
