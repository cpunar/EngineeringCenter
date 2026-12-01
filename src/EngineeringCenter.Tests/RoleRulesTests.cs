using EngineeringCenter.Application.Enums;
using Xunit;

namespace EngineeringCenter.Tests;

public class RoleRulesTests
{
    [Theory]
    [InlineData(OrganizationType.Hospital, UserRole.Admin, true)]
    [InlineData(OrganizationType.Hospital, UserRole.Engineer, true)]
    [InlineData(OrganizationType.Hospital, UserRole.DepartmentTechnician, true)]
    [InlineData(OrganizationType.Hospital, UserRole.SuperAdmin, false)]
    [InlineData(OrganizationType.Hospital, UserRole.VendorIT, false)]
    [InlineData(OrganizationType.Hospital, UserRole.VendorManagement, false)]
    [InlineData(OrganizationType.Hospital, UserRole.VendorInventory, false)]
    [InlineData(OrganizationType.Hospital, UserRole.TeamLead, false)]
    [InlineData(OrganizationType.Hospital, UserRole.FieldEngineer, false)]
    [InlineData(OrganizationType.Vendor, UserRole.VendorIT, true)]
    [InlineData(OrganizationType.Vendor, UserRole.VendorManagement, true)]
    [InlineData(OrganizationType.Vendor, UserRole.VendorInventory, true)]
    [InlineData(OrganizationType.Vendor, UserRole.TeamLead, true)]
    [InlineData(OrganizationType.Vendor, UserRole.FieldEngineer, true)]
    [InlineData(OrganizationType.Vendor, UserRole.Admin, false)]
    [InlineData(OrganizationType.Vendor, UserRole.Engineer, false)]
    [InlineData(OrganizationType.Vendor, UserRole.DepartmentTechnician, false)]
    [InlineData(OrganizationType.Vendor, UserRole.SuperAdmin, false)]
    public void Role_allowed_only_in_matching_organization_type(OrganizationType type, UserRole role, bool expected) =>
        Assert.Equal(expected, RoleRules.IsAllowed(type, role));

    [Fact]
    public void Stored_values_are_stable()
    {
        Assert.Equal(0, (int)UserRole.Engineer);          // the old "User" value
        Assert.Equal(1, (int)UserRole.Admin);
        Assert.Equal(2, (int)UserRole.SuperAdmin);
        Assert.Equal(3, (int)UserRole.DepartmentTechnician);
    }

    [Fact]
    public void First_account_of_a_vendor_is_VendorIT() =>
        Assert.Equal(UserRole.VendorIT, RoleRules.FirstAccountRole(OrganizationType.Vendor));
}
