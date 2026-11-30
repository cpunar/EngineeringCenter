using System.Linq;
namespace EngineeringCenter.Application.Enums
{
    // Which roles may exist inside which kind of organization.
    public static class RoleRules
    {
        private static readonly UserRole[] HospitalRoles = { UserRole.User, UserRole.Admin };

        // Admin stays valid in a vendor so organizations created before the vendor roles keep working.
        private static readonly UserRole[] VendorRoles =
        {
            UserRole.Admin, UserRole.VendorIT, UserRole.VendorManagement,
            UserRole.VendorInventory, UserRole.TeamLead, UserRole.FieldEngineer
        };

        public static bool IsAllowed(OrganizationType orgType, UserRole role) =>
            role != UserRole.SuperAdmin &&
            (orgType == OrganizationType.Hospital ? HospitalRoles : VendorRoles).Contains(role);

        // Roles that run their organization (create users, grant access).
        public static bool IsOrgAdmin(UserRole role) => role == UserRole.Admin || role == UserRole.VendorIT;
    }
}
