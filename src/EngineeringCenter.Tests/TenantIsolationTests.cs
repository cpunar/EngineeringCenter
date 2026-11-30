using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Application.Tenancy;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EngineeringCenter.Tests
{
    public class FakeTenant : ITenantProvider { public int? OrganizationId { get; set; } }

    public class TenantIsolationTests
    {
        private static AppDbContext Make(string db, int? org) =>
            new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(db).Options, new FakeTenant { OrganizationId = org });

        // The safety net: a new tenant table that forgets the query filter fails this test.
        [Fact]
        public void Every_tenant_entity_has_a_query_filter()
        {
            using var db = Make(nameof(Every_tenant_entity_has_a_query_filter), 1);
            var tenantTypes = db.Model.GetEntityTypes().Where(t => typeof(ITenantEntity).IsAssignableFrom(t.ClrType)).ToList();
            Assert.NotEmpty(tenantTypes);
            var missing = tenantTypes.Where(t => t.GetQueryFilter() == null).Select(t => t.ClrType.Name).ToList();
            Assert.True(missing.Count == 0, "No query filter: " + string.Join(", ", missing));
        }

        // A table with an OrganizationId column must be a tenant entity (otherwise it is never filtered).
        [Fact]
        public void Every_table_with_OrganizationId_implements_ITenantEntity()
        {
            using var db = Make(nameof(Every_table_with_OrganizationId_implements_ITenantEntity), 1);
            var bad = db.Model.GetEntityTypes()
                .Where(t => t.FindProperty("OrganizationId") != null && !typeof(ITenantEntity).IsAssignableFrom(t.ClrType))
                .Select(t => t.ClrType.Name).ToList();
            Assert.True(bad.Count == 0, "Not ITenantEntity: " + string.Join(", ", bad));
        }

        [Fact]
        public void Organizations_cannot_see_each_others_rows_and_no_org_sees_nothing()
        {
            const string name = nameof(Organizations_cannot_see_each_others_rows_and_no_org_sees_nothing);
            using (var seed = Make(name, null))
            {
                seed.Organizations.AddRange(new Organization { Id = 1, Name = "A" }, new Organization { Id = 2, Name = "B" });
                seed.Teams.AddRange(new Team { Name = "t1", OrganizationId = 1 }, new Team { Name = "t2", OrganizationId = 2 });
                seed.AuditLogs.AddRange(
                    new AuditLog { Action = "x", EntityType = "T", OrganizationId = 1 },
                    new AuditLog { Action = "y", EntityType = "T", OrganizationId = 2 });
                seed.SaveChanges();
            }

            using (var a = Make(name, 1))
            {
                Assert.Equal(new[] { "t1" }, a.Teams.Select(t => t.Name).ToArray());
                Assert.Single(a.AuditLogs);
            }
            using (var b = Make(name, 2))
                Assert.Equal(new[] { "t2" }, b.Teams.Select(t => t.Name).ToArray());
            using (var none = Make(name, null))
            {
                Assert.Empty(none.Teams);
                Assert.Empty(none.AuditLogs);
            }
        }

        [Fact]
        public void New_rows_are_stamped_with_the_current_organization()
        {
            const string name = nameof(New_rows_are_stamped_with_the_current_organization);
            using var db = Make(name, 7);
            db.Organizations.Add(new Organization { Id = 7, Name = "Seven" });
            db.Audit("tester", "demo", "Thing", 1);
            db.SaveChanges();
            Assert.Equal(7, db.AuditLogs.Single().OrganizationId);
        }
    }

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
}
