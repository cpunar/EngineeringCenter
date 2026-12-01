using System.Linq;

namespace EngineeringCenter.Application.Enums
{
    // Which roles may exist inside which kind of organization.
    public static class RoleRules
    {
        private static readonly UserRole[] HospitalRoles = { UserRole.Admin, UserRole.Engineer, UserRole.DepartmentTechnician };

        private static readonly UserRole[] VendorRoles =
        {
            UserRole.VendorIT, UserRole.VendorManagement, UserRole.VendorInventory,
            UserRole.TeamLead, UserRole.FieldEngineer
        };

        public static bool IsAllowed(OrganizationType orgType, UserRole role) =>
            (orgType == OrganizationType.Hospital ? HospitalRoles : VendorRoles).Contains(role);

        // Roles that run their organization (create users, grant access).
        public static bool IsOrgAdmin(UserRole role) => role == UserRole.Admin || role == UserRole.VendorIT;

        // The first account of a new organization.
        public static UserRole FirstAccountRole(OrganizationType orgType) =>
            orgType == OrganizationType.Vendor ? UserRole.VendorIT : UserRole.Admin;
    }
}
