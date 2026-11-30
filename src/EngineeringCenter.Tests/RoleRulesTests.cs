using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Application.Tenancy;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EngineeringCenter.Tests;

public class RoleRulesTests
{
    [Theory]
    [InlineData(OrganizationType.Hospital, UserRole.User, true)]
    [InlineData(OrganizationType.Hospital, UserRole.Admin, true)]
    [InlineData(OrganizationType.Hospital, UserRole.FieldEngineer, false)]
    [InlineData(OrganizationType.Hospital, UserRole.VendorIT, false)]
    [InlineData(OrganizationType.Vendor, UserRole.FieldEngineer, true)]
    [InlineData(OrganizationType.Vendor, UserRole.TeamLead, true)]
    [InlineData(OrganizationType.Vendor, UserRole.VendorInventory, true)]
    [InlineData(OrganizationType.Vendor, UserRole.User, false)]
    [InlineData(OrganizationType.Vendor, UserRole.SuperAdmin, false)]
    [InlineData(OrganizationType.Hospital, UserRole.SuperAdmin, false)]
    public void Role_allowed_only_in_matching_organization_type(OrganizationType type, UserRole role, bool expected) =>
        Assert.Equal(expected, RoleRules.IsAllowed(type, role));
}
