using System.Linq;

namespace EngineeringCenter.Application.Enums
{
    // Which roles may exist inside which kind of organization.
    public static class RoleRules
    {
        private static readonly UserRole[] HospitalRoles = { UserRole.Admin, UserRole.Manager, UserRole.Engineer, UserRole.DepartmentTechnician };

        private static readonly UserRole[] VendorRoles =
        {
            UserRole.VendorIT, UserRole.VendorManagement, UserRole.VendorInventory,
            UserRole.TeamLead, UserRole.FieldEngineer
        };

        public static bool IsAllowed(OrganizationType orgType, UserRole role) =>
            (orgType == OrganizationType.Hospital ? HospitalRoles : VendorRoles).Contains(role);

        // Roles that run their organization (create users, grant access).
        public static bool IsOrgAdmin(UserRole role) => role == UserRole.Admin || role == UserRole.VendorIT;

        // Management (the people who approve and oversee) and IT (the people who run accounts and the system).
        public static bool IsManagement(UserRole role) => role == UserRole.Manager || role == UserRole.VendorManagement;
        public static bool IsIT(UserRole role) => role == UserRole.Admin || role == UserRole.VendorIT;
        // Accounts whose loss could leave the organization without anyone in charge.
        public static bool IsPrivileged(UserRole role) => IsManagement(role) || IsIT(role);

        // The first account of a new organization. With separate duties it is Management, who then creates the IT account.
        public static UserRole FirstAccountRole(OrganizationType orgType, bool separateDuties = false) =>
            orgType == OrganizationType.Vendor
                ? (separateDuties ? UserRole.VendorManagement : UserRole.VendorIT)
                : (separateDuties ? UserRole.Manager : UserRole.Admin);
    }
}
