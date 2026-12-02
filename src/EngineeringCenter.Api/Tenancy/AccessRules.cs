using EngineeringCenter.Application.Entities;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EngineeringCenter.Api.Tenancy
{
    // Who may see what. Admin and users with the "overview" permission see every department.
    public static class AccessRules
    {
        public const string PermClaim = "perm";
        public const string Overview = "overview";
        public const string Requests = "requests";
        public const string Store = "store";

        // Admin and Manager see every department.
        public static bool IsAllSeeing(ClaimsPrincipal user) => user.IsInRole("Admin") || user.IsInRole("Manager");

        public static bool Has(ClaimsPrincipal user, string perm) =>
            IsAllSeeing(user) || user.HasClaim(PermClaim, perm);

        // Strict: the permission itself, without the admin shortcut.
        public static bool HasOnly(ClaimsPrincipal user, string perm) => user.HasClaim(PermClaim, perm);

        public static bool IsTechnician(ClaimsPrincipal user) => user.IsInRole("DepartmentTechnician");

        // Departments an Engineer may MANAGE (assign technicians in). Admin = all (null).
        // Unlike AllowedDepartmentIdsAsync this ignores the "overview" permission.
        public static async Task<List<int>?> ManageableDepartmentIdsAsync(AppDbContext db, ClaimsPrincipal user)
        {
            if (IsAllSeeing(user)) return null;
            var username = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(username)) return new List<int>();
            return await db.Users.Where(u => u.Username == username)
                .SelectMany(u => u.UserDepartments.Select(ud => ud.DepartmentId)).ToListAsync();
        }

        // A technician only sees the devices assigned to them.
        public static IQueryable<Device> AssignedTo(AppDbContext db, IQueryable<Device> query, string? username) =>
            query.Where(d => db.DeviceTechnicianAssignments.Any(a =>
                a.DeviceId == d.Id && !a.IsOrphaned && a.Technician.Username == username));

        // null = all departments
        public static async Task<List<int>?> AllowedDepartmentIdsAsync(AppDbContext db, ClaimsPrincipal user)
        {
            if (IsAllSeeing(user) || user.HasClaim(PermClaim, Overview)) return null;

            var username = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(username)) return new List<int>();

            return await db.Users
                .Where(u => u.Username == username)
                .SelectMany(u => u.UserDepartments.Select(ud => ud.DepartmentId))
                .ToListAsync();
        }
    }
}
