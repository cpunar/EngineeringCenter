using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EngineeringCenter.Api.Tenancy
{
    // Runs once at startup (safe to repeat):
    //  1. makes sure a default organization exists
    //  2. moves all existing rows (created before multi-tenancy) into it
    //  3. creates the platform owner (SuperAdmin) from user-secrets, if configured
    public static class TenancyBootstrap
    {
        public static async Task RunAsync(AppDbContext db, IConfiguration config, ILogger logger)
        {
            var defaultOrg = await db.Organizations.OrderBy(o => o.Id).FirstOrDefaultAsync();
            if (defaultOrg == null)
            {
                defaultOrg = new Organization { Name = "Default Hospital", Type = OrganizationType.Hospital };
                db.Organizations.Add(defaultOrg);
                await db.SaveChangesAsync();
                logger.LogInformation("Created default organization (id {Id}).", defaultOrg.Id);
            }

            int id = defaultOrg.Id;

            // Only rows with no organization yet are touched.
            await db.Departments.IgnoreQueryFilters().Where(x => x.OrganizationId == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.OrganizationId, id));
            await db.DeviceTypes.IgnoreQueryFilters().Where(x => x.OrganizationId == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.OrganizationId, id));
            await db.Brands.IgnoreQueryFilters().Where(x => x.OrganizationId == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.OrganizationId, id));
            await db.Companies.IgnoreQueryFilters().Where(x => x.OrganizationId == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.OrganizationId, id));
            await db.Buildings.IgnoreQueryFilters().Where(x => x.OrganizationId == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.OrganizationId, id));
            await db.Rooms.IgnoreQueryFilters().Where(x => x.OrganizationId == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.OrganizationId, id));
            await db.DocumentTypes.IgnoreQueryFilters().Where(x => x.OrganizationId == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.OrganizationId, id));
            await db.Devices.IgnoreQueryFilters().Where(x => x.OrganizationId == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.OrganizationId, id));
            await db.Documents.IgnoreQueryFilters().Where(x => x.OrganizationId == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.OrganizationId, id));
            // The platform owner has no organization, so only non-SuperAdmin users are moved.
            await db.Users.IgnoreQueryFilters()
                .Where(x => x.OrganizationId == null && x.Role != UserRole.SuperAdmin)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.OrganizationId, id));

            // Platform owner account, taken from user-secrets (SuperAdmin:Username / SuperAdmin:Password).
            var username = config["SuperAdmin:Username"];
            var password = config["SuperAdmin:Password"];
            if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrWhiteSpace(password) && password.Length >= 8)
            {
                bool exists = await db.Users.IgnoreQueryFilters().AnyAsync(u => u.Username == username);
                if (!exists)
                {
                    var owner = new User
                    {
                        Username = username,
                        FullName = "Platform Owner",
                        Role = UserRole.SuperAdmin,
                        IsActive = true
                    };
                    owner.PasswordHash = new PasswordHasher<User>().HashPassword(owner, password);
                    db.Users.Add(owner);
                    await db.SaveChangesAsync();
                    logger.LogInformation("Created platform owner account '{Username}'.", username);
                }
            }
        }
    }
}
