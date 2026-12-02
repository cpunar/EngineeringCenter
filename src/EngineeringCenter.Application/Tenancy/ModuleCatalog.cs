using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Tenancy;

public record ModuleInfo(string Key, string Label, OrganizationType Type, PlanType MinPlan);

// The features the platform owner can switch on or off per organization, and what each plan includes.
// Things every organization always has (login, devices, documents, users, audit log, notifications) are not listed.
public static class ModuleCatalog
{
    public const string MobileApp = "mobileApp";

    public static readonly IReadOnlyList<ModuleInfo> All = new List<ModuleInfo>
    {
        new("maintenance",     "سجلات الصيانة",        OrganizationType.Hospital, PlanType.Pro),
        new("requests",        "طلبات الإمداد",        OrganizationType.Hospital, PlanType.Pro),
        new("contracts",       "العقود",               OrganizationType.Hospital, PlanType.Pro),
        new("companies",       "الشركات",              OrganizationType.Hospital, PlanType.Basic),
        new("store",           "مخزن الكهنة",          OrganizationType.Hospital, PlanType.Pro),
        new("dashboard",       "لوحة المعلومات",       OrganizationType.Hospital, PlanType.Pro),
        new("externalService", "الصيانة الخارجية",     OrganizationType.Hospital, PlanType.Enterprise),
        new(MobileApp,         "تطبيق الجوال",          OrganizationType.Hospital, PlanType.Pro),

        new("tickets",         "التذاكر والعملاء",     OrganizationType.Vendor,   PlanType.Basic),
        new("teams",           "الفرق الميدانية",      OrganizationType.Vendor,   PlanType.Basic),
        new("inventory",       "مخزون القطع",          OrganizationType.Vendor,   PlanType.Pro),
        new("plans",           "الصيانة الدورية",      OrganizationType.Vendor,   PlanType.Pro),
        new("dashboard",       "لوحة المعلومات",       OrganizationType.Vendor,   PlanType.Pro),
        new(MobileApp,         "تطبيق الجوال",          OrganizationType.Vendor,   PlanType.Pro),
    };

    public static int? DefaultMaxUsers(PlanType plan) => plan switch { PlanType.Basic => 10, PlanType.Pro => 50, _ => null };

    public static List<ModuleInfo> ForType(OrganizationType type) => All.Where(m => m.Type == type).ToList();

    public static List<string> Defaults(OrganizationType type, PlanType plan) =>
        ForType(type).Where(m => m.MinPlan <= plan).Select(m => m.Key).ToList();

    // Keeps only keys that really exist for this organization type, without duplicates.
    public static List<string> Clean(OrganizationType type, IEnumerable<string>? keys)
    {
        var valid = ForType(type).Select(m => m.Key).ToHashSet();
        return (keys ?? Array.Empty<string>()).Select(k => k.Trim()).Where(valid.Contains).Distinct().ToList();
    }

    public static List<string> Effective(Organization org) =>
        org.ModulesOverride == null ? Defaults(org.Type, org.Plan) : Clean(org.Type, org.ModulesOverride.Split(',', StringSplitOptions.RemoveEmptyEntries));

    public static int? EffectiveMaxUsers(Organization org) => org.MaxUsers ?? DefaultMaxUsers(org.Plan);
}
