using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Tenancy;

/// <summary>
/// Separation of duties, switched on per organization by the platform owner.
/// Off: IT (Admin / VendorIT) can do everything, as before.
/// On: Management approves and oversees; IT runs accounts and the system but cannot approve, delete business
/// records, read the audit log, or create IT / management accounts.
/// </summary>
public static class DutyRules
{
    // May this role use features that belong to management (approvals, deletions, the audit log)?
    public static bool MayUseManagementFeature(UserRole role, bool separated) =>
        !(separated && RoleRules.IsIT(role));

    // May the caller create, change or delete an account that has (or will get) this role?
    public static bool MayManageAccount(UserRole caller, UserRole target, bool separated)
    {
        if (caller == UserRole.SuperAdmin || RoleRules.IsManagement(caller)) return true;
        if (!RoleRules.IsIT(caller)) return false;
        return !separated || !RoleRules.IsPrivileged(target);
    }
}
