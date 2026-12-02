using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Application.Tenancy;
using EngineeringCenter.Infrastructure.Persistence;
using EngineeringCenter.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace EngineeringCenter.Tests;

public class PlansAndModulesTests
{
    private static AppDbContext Make(string db, int? org = null) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(db).Options, new FakeTenant { OrganizationId = org });
    private static ModuleAccess Access(AppDbContext db) => new(db, new MemoryCache(new MemoryCacheOptions()));

    [Fact]
    public void A_higher_plan_includes_everything_of_the_lower_one()
    {
        foreach (var type in new[] { OrganizationType.Hospital, OrganizationType.Vendor })
        {
            var basic = ModuleCatalog.Defaults(type, PlanType.Basic); var pro = ModuleCatalog.Defaults(type, PlanType.Pro); var ent = ModuleCatalog.Defaults(type, PlanType.Enterprise);
            Assert.All(basic, m => Assert.Contains(m, pro));
            Assert.All(pro, m => Assert.Contains(m, ent));
            Assert.Equal(ModuleCatalog.ForType(type).Count, ent.Count);                // enterprise = every module
        }
    }

    [Fact]
    public void Modules_belong_to_one_organization_type()
    {
        Assert.Contains("inventory", ModuleCatalog.ForType(OrganizationType.Vendor).Select(m => m.Key));
        Assert.DoesNotContain("inventory", ModuleCatalog.ForType(OrganizationType.Hospital).Select(m => m.Key));
        Assert.Equal(new[] { "tickets" }, ModuleCatalog.Clean(OrganizationType.Vendor, new[] { "tickets", "contracts", "nonsense", "tickets" }));   // wrong-type, unknown and duplicate keys are dropped
    }

    [Fact]
    public void The_owner_can_override_the_plan_defaults_in_both_directions()
    {
        var org = new Organization { Type = OrganizationType.Hospital, Plan = PlanType.Basic };
        Assert.DoesNotContain("store", ModuleCatalog.Effective(org));
        org.ModulesOverride = "store,companies";                                      // a Basic plan with one extra module
        Assert.Equal(new[] { "store", "companies" }, ModuleCatalog.Effective(org));
        org.ModulesOverride = "";                                                     // everything off
        Assert.Empty(ModuleCatalog.Effective(org));
        org.ModulesOverride = null;                                                   // back to the plan
        Assert.Contains("companies", ModuleCatalog.Effective(org));
    }

    [Fact]
    public void The_user_limit_is_the_plan_default_unless_the_owner_sets_one()
    {
        Assert.Equal(10, ModuleCatalog.EffectiveMaxUsers(new Organization { Plan = PlanType.Basic }));
        Assert.Equal(50, ModuleCatalog.EffectiveMaxUsers(new Organization { Plan = PlanType.Pro }));
        Assert.Null(ModuleCatalog.EffectiveMaxUsers(new Organization { Plan = PlanType.Enterprise }));
        Assert.Equal(3, ModuleCatalog.EffectiveMaxUsers(new Organization { Plan = PlanType.Enterprise, MaxUsers = 3 }));
    }

    private static void Seed(string name, int? maxUsers, int activeUsers, int inactiveUsers = 0)
    {
        using var db = Make(name);
        db.Organizations.Add(new Organization { Id = 1, Name = "H", Type = OrganizationType.Hospital, Plan = PlanType.Basic, MaxUsers = maxUsers });
        db.Organizations.Add(new Organization { Id = 2, Name = "H2", Type = OrganizationType.Hospital, Plan = PlanType.Basic, MaxUsers = 1 });
        for (var i = 0; i < activeUsers; i++) db.Users.Add(new User { Username = "a" + i, PasswordHash = "x", Role = UserRole.Engineer, OrganizationId = 1, IsActive = true });
        for (var i = 0; i < inactiveUsers; i++) db.Users.Add(new User { Username = "i" + i, PasswordHash = "x", Role = UserRole.Engineer, OrganizationId = 1, IsActive = false });
        db.Users.Add(new User { Username = "other", PasswordHash = "x", Role = UserRole.Admin, OrganizationId = 2, IsActive = true });
        db.SaveChanges();
    }

    [Fact]
    public async Task A_new_active_user_is_refused_at_the_limit_and_allowed_below_it()
    {
        Seed(nameof(A_new_active_user_is_refused_at_the_limit_and_allowed_below_it), maxUsers: 3, activeUsers: 3);
        Assert.NotNull(await Access(Make(nameof(A_new_active_user_is_refused_at_the_limit_and_allowed_below_it))).CanActivateUserAsync(1));
        Seed(nameof(A_new_active_user_is_refused_at_the_limit_and_allowed_below_it) + "2", maxUsers: 3, activeUsers: 2);
        Assert.Null(await Access(Make(nameof(A_new_active_user_is_refused_at_the_limit_and_allowed_below_it) + "2")).CanActivateUserAsync(1));
    }

    [Fact]
    public async Task Inactive_users_and_other_organizations_do_not_count()
    {
        var name = nameof(Inactive_users_and_other_organizations_do_not_count);
        Seed(name, maxUsers: 3, activeUsers: 2, inactiveUsers: 5);
        Assert.Null(await Access(Make(name)).CanActivateUserAsync(1));                // 2 active of 3
    }

    [Fact]
    public async Task No_limit_means_no_check()
    {
        var name = nameof(No_limit_means_no_check);
        using (var db = Make(name)) { db.Organizations.Add(new Organization { Id = 1, Name = "E", Plan = PlanType.Enterprise }); db.SaveChanges(); }
        Assert.Null(await Access(Make(name)).CanActivateUserAsync(1));
    }

    [Fact]
    public async Task A_module_is_enabled_only_when_the_plan_or_the_owner_says_so_and_a_change_applies_after_invalidation()
    {
        var name = nameof(A_module_is_enabled_only_when_the_plan_or_the_owner_says_so_and_a_change_applies_after_invalidation);
        Seed(name, null, 0);
        using var db = Make(name); var access = Access(db);
        Assert.False(await access.IsEnabledAsync(1, "store"));                         // Basic hospital
        Assert.True(await access.IsEnabledAsync(1, "companies"));
        (await db.Organizations.FirstAsync(o => o.Id == 1)).ModulesOverride = "store"; await db.SaveChangesAsync();
        Assert.False(await access.IsEnabledAsync(1, "store"));                         // still the cached answer
        access.Invalidate(1);
        Assert.True(await access.IsEnabledAsync(1, "store"));                          // the owner's change applies at once
        Assert.False(await access.IsEnabledAsync(1, "companies"));
    }

    [Fact]
    public async Task An_unknown_organization_has_no_modules()
    {
        var name = nameof(An_unknown_organization_has_no_modules);
        using var db = Make(name);
        Assert.False(await Access(db).IsEnabledAsync(99, "tickets"));
    }
}
