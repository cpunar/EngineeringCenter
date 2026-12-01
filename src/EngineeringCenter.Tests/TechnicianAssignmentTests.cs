using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using EngineeringCenter.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EngineeringCenter.Tests;

public class TechnicianAssignmentTests
{
    private static AppDbContext Make(string db, int? org) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(db).Options, new FakeTenant { OrganizationId = org });

    // Two hospitals, each with a device and a technician.
    private static void Seed(string name)
    {
        using var db = Make(name, null);
        db.Organizations.AddRange(new Organization { Id = 1, Name = "A" }, new Organization { Id = 2, Name = "B" });
        db.Users.AddRange(
            new User { Id = 10, Username = "tech-a", PasswordHash = "x", Role = UserRole.DepartmentTechnician, OrganizationId = 1 },
            new User { Id = 11, Username = "tech-a2", PasswordHash = "x", Role = UserRole.DepartmentTechnician, OrganizationId = 1 },
            new User { Id = 20, Username = "tech-b", PasswordHash = "x", Role = UserRole.DepartmentTechnician, OrganizationId = 2 });
        db.Devices.AddRange(
            new Device { Id = 100, InternalId = "A-1", OrganizationId = 1, Model = "m", DepartmentId = 1, DeviceTypeId = 1, BrandId = 1 },
            new Device { Id = 200, InternalId = "B-1", OrganizationId = 2, Model = "m", DepartmentId = 1, DeviceTypeId = 1, BrandId = 1 });
        db.SaveChanges();
    }

    [Fact]
    public async Task Assigning_writes_the_audit_row_in_the_same_save()
    {
        const string name = nameof(Assigning_writes_the_audit_row_in_the_same_save);
        Seed(name);
        using var db = Make(name, 1);
        var svc = new TechnicianAssignmentService(db);

        Assert.Null(await svc.SetForDeviceAsync(100, new[] { 10, 11 }, "eng"));
        Assert.Empty(db.DeviceTechnicianAssignments.AsNoTracking().ToList());   // nothing saved yet
        await db.SaveChangesAsync();

        Assert.Equal(2, db.DeviceTechnicianAssignments.Count());
        Assert.Equal(2, db.AuditLogs.Count(a => a.Action == "assignment.add"));
    }

    [Fact]
    public async Task A_device_can_have_more_than_one_technician_and_changes_are_audited()
    {
        const string name = nameof(A_device_can_have_more_than_one_technician_and_changes_are_audited);
        Seed(name);
        using var db = Make(name, 1);
        var svc = new TechnicianAssignmentService(db);
        await svc.SetForDeviceAsync(100, new[] { 10, 11 }, "eng"); await db.SaveChangesAsync();
        await svc.SetForDeviceAsync(100, new[] { 11 }, "eng"); await db.SaveChangesAsync();

        Assert.Equal(new[] { 11 }, db.DeviceTechnicianAssignments.Select(a => a.TechnicianUserId).ToArray());
        Assert.Single(db.AuditLogs.Where(a => a.Action == "assignment.remove").ToList());
    }

    [Fact]
    public async Task Cannot_assign_a_technician_of_another_organization()
    {
        const string name = nameof(Cannot_assign_a_technician_of_another_organization);
        Seed(name);
        using var db = Make(name, 1);
        var svc = new TechnicianAssignmentService(db);
        Assert.NotNull(await svc.SetForDeviceAsync(100, new[] { 20 }, "eng"));     // tech-b belongs to org 2
        Assert.NotNull(await svc.SetForDeviceAsync(200, new[] { 10 }, "eng"));     // device 200 belongs to org 2
    }

    [Fact]
    public async Task Organizations_never_see_each_others_assignments_reports_or_notifications()
    {
        const string name = nameof(Organizations_never_see_each_others_assignments_reports_or_notifications);
        Seed(name);
        using (var a = Make(name, 1))
        {
            await new TechnicianAssignmentService(a).SetForDeviceAsync(100, new[] { 10 }, "eng");
            a.FaultReports.Add(new FaultReport { DeviceId = 100, ReportedByUsername = "tech-a", Description = "x" });
            a.Notifications.Add(new Notification { UserId = 10, Title = "t" });
            await a.SaveChangesAsync();
        }
        using (var b = Make(name, 2))
        {
            Assert.Empty(b.DeviceTechnicianAssignments);
            Assert.Empty(b.FaultReports);
            Assert.Empty(b.Notifications);
        }
        using (var none = Make(name, null))
        {
            Assert.Empty(none.DeviceTechnicianAssignments);
            Assert.Empty(none.FaultReports);
            Assert.Empty(none.Notifications);
        }
        using (var a2 = Make(name, 1))
        {
            Assert.Single(a2.DeviceTechnicianAssignments);
            Assert.Single(a2.FaultReports);
        }
    }

    [Fact]
    public async Task Deactivated_technician_devices_need_a_technician_until_replaced()
    {
        const string name = nameof(Deactivated_technician_devices_need_a_technician_until_replaced);
        Seed(name);
        using var db = Make(name, 1);
        var svc = new TechnicianAssignmentService(db);
        await svc.SetForDeviceAsync(100, new[] { 10 }, "eng"); await db.SaveChangesAsync();

        await svc.OrphanForUserAsync(10, "admin"); await db.SaveChangesAsync();
        Assert.True(db.DeviceTechnicianAssignments.Single().IsOrphaned);

        await svc.SetForDeviceAsync(100, new[] { 11 }, "eng"); await db.SaveChangesAsync();
        var row = db.DeviceTechnicianAssignments.Single();
        Assert.Equal(11, row.TechnicianUserId);
        Assert.False(row.IsOrphaned);
    }

    [Fact]
    public async Task Deleting_a_technician_removes_all_their_assignments()
    {
        const string name = nameof(Deleting_a_technician_removes_all_their_assignments);
        Seed(name);
        using var db = Make(name, 1);
        var svc = new TechnicianAssignmentService(db);
        await svc.SetForDeviceAsync(100, new[] { 10 }, "eng"); await db.SaveChangesAsync();
        await svc.RemoveForUserAsync(10, "admin"); await db.SaveChangesAsync();
        Assert.Empty(db.DeviceTechnicianAssignments);
        Assert.Contains(db.AuditLogs.ToList(), a => a.Action == "assignment.remove");
    }
}
