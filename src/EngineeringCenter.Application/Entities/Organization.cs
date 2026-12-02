using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities
{
    // A customer of the platform: a hospital or a maintenance vendor.
    public class Organization
    {
        public int Id { get; set; }
        public string Name { get; set; } = null!;
        public OrganizationType Type { get; set; } = OrganizationType.Hospital;
        public string? ContactInfo { get; set; }
        public bool IsActive { get; set; } = true;

        // Subscription end date (UTC). Null = no expiry.
        public DateTime? SubscriptionEnd { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Plan, user limit and modules are set by the platform owner only.
        public PlanType Plan { get; set; } = PlanType.Basic;
        public int? MaxUsers { get; set; }                   // null = the plan's default limit
        // Separate duties: management oversees and approves, IT only runs accounts and the system (see DutyRules).
    public bool SeparateDuties { get; set; }
    public string? ModulesOverride { get; set; }         // comma separated keys; null = the plan's default modules
    }
}
