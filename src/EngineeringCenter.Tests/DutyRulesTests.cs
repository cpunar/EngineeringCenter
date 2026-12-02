using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Application.Tenancy;
using EngineeringCenter.Infrastructure.Persistence;
using EngineeringCenter.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Xunit;

namespace EngineeringCenter.Tests;

public class DutyRulesTests
{
    [Theory]
    [InlineData(UserRole.Admin, false, true)]
    [InlineData(UserRole.VendorIT, false, true)]
    [InlineData(UserRole.Admin, true, false)]          // separated: IT cannot approve, delete or read the audit log
    [InlineData(UserRole.VendorIT, true, false)]
    [InlineData(UserRole.Manager, true, true)]
    [InlineData(UserRole.VendorManagement, true, true)]
    [InlineData(UserRole.Engineer, true, true)]        // other roles are limited by their own role rules, not by this switch
    public void Management_features_are_closed_to_IT_only_when_duties_are_separated(UserRole role, bool separated, bool allowed) =>
        Assert.Equal(allowed, DutyRules.MayUseManagementFeature(role, separated));

    [Fact]
    public void Without_separation_IT_manages_every_account_as_before()
    {
        foreach (var target in Enum.GetValues<UserRole>().Where(r => r != UserRole.SuperAdmin))
            Assert.True(DutyRules.MayManageAccount(UserRole.Admin, target, false));
    }

    [Fact]
    public void With_separation_IT_handles_only_operational_accounts()
    {
        Assert.True(DutyRules.MayManageAccount(UserRole.Admin, UserRole.Engineer, true));
        Assert.True(DutyRules.MayManageAccount(UserRole.Admin, UserRole.DepartmentTechnician, true));
        Assert.True(DutyRules.MayManageAccount(UserRole.VendorIT, UserRole.FieldEngineer, true));
        Assert.True(DutyRules.MayManageAccount(UserRole.VendorIT, UserRole.TeamLead, true));
        foreach (var privileged in new[] { UserRole.Admin, UserRole.Manager, UserRole.VendorIT, UserRole.VendorManagement })
            Assert.False(DutyRules.MayManageAccount(UserRole.Admin, privileged, true));
    }

    [Fact]
    public void Management_and_the_owner_may_manage_any_account_and_operational_roles_none()
    {
        foreach (var target in new[] { UserRole.Admin, UserRole.Manager, UserRole.Engineer })
            Assert.True(DutyRules.MayManageAccount(UserRole.Manager, target, true));
        Assert.True(DutyRules.MayManageAccount(UserRole.VendorManagement, UserRole.VendorIT, true));
        Assert.True(DutyRules.MayManageAccount(UserRole.SuperAdmin, UserRole.Manager, true));
        Assert.False(DutyRules.MayManageAccount(UserRole.Engineer, UserRole.Engineer, false));
        Assert.False(DutyRules.MayManageAccount(UserRole.FieldEngineer, UserRole.FieldEngineer, true));
    }

    [Fact]
    public void The_first_account_is_management_when_duties_are_separated_and_IT_otherwise()
    {
        Assert.Equal(UserRole.Admin, RoleRules.FirstAccountRole(OrganizationType.Hospital));
        Assert.Equal(UserRole.Manager, RoleRules.FirstAccountRole(OrganizationType.Hospital, true));
        Assert.Equal(UserRole.VendorIT, RoleRules.FirstAccountRole(OrganizationType.Vendor));
        Assert.Equal(UserRole.VendorManagement, RoleRules.FirstAccountRole(OrganizationType.Vendor, true));
    }

    [Fact]
    public void Manager_is_a_hospital_role_only()
    {
        Assert.True(RoleRules.IsAllowed(OrganizationType.Hospital, UserRole.Manager));
        Assert.False(RoleRules.IsAllowed(OrganizationType.Vendor, UserRole.Manager));
        Assert.Equal(9, (int)UserRole.Manager);
    }

    [Fact]
    public async Task The_organization_flag_is_read_and_follows_a_change_after_invalidation()
    {
        var opts = new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(nameof(The_organization_flag_is_read_and_follows_a_change_after_invalidation)).Options;
        using var db = new AppDbContext(opts, new FakeTenant());
        db.Organizations.Add(new Organization { Id = 1, Name = "H", Type = OrganizationType.Hospital, IsActive = true, SeparateDuties = false });
        db.SaveChanges();
        var access = new ModuleAccess(db, new MemoryCache(new MemoryCacheOptions()));
        Assert.False(await access.IsSeparatedAsync(1));
        db.Organizations.Single().SeparateDuties = true; db.SaveChanges();
        access.Invalidate(1);
        Assert.True(await access.IsSeparatedAsync(1));
        Assert.False(await access.IsSeparatedAsync(99));      // unknown organization
    }
}
