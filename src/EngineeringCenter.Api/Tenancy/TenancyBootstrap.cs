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

            // ---- data upgrades for the company / brand / contract model (safe to repeat) ----
            // Old companies had no type: treat them as maintenance companies.
            await db.Companies.IgnoreQueryFilters()
                .Where(c => !c.IsManufacturer && !c.IsMaintenance)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.IsMaintenance, true));

            // Link brands to the company with the same name, and mark that company as a manufacturer.
            var unlinkedBrands = await db.Brands.IgnoreQueryFilters().Where(b => b.CompanyId == null).ToListAsync();
            if (unlinkedBrands.Count > 0)
            {
                var companies = await db.Companies.IgnoreQueryFilters().ToListAsync();
                foreach (var brand in unlinkedBrands)
                {
                    var match = companies.FirstOrDefault(c => c.OrganizationId == brand.OrganizationId &&
                        string.Equals(c.Name?.Trim(), brand.Name.Trim(), StringComparison.OrdinalIgnoreCase));
                    if (match != null) { brand.CompanyId = match.Id; match.IsManufacturer = true; }
                }
                await db.SaveChangesAsync();
            }

            // Turn the contract dates stored on devices into real contract records.
            var pending = await db.Devices.IgnoreQueryFilters()
                .Where(d => d.HasMaintenanceContract && d.ContractStart != null && d.ContractEnd != null
                            && d.MaintenanceCompanyId != null
                            && !db.ContractDevices.IgnoreQueryFilters().Any(cd => cd.DeviceId == d.Id))
                .Select(d => new { d.Id, d.OrganizationId, CompanyId = d.MaintenanceCompanyId!.Value, Start = d.ContractStart!.Value, End = d.ContractEnd!.Value })
                .ToListAsync();
            foreach (var grp in pending.GroupBy(p => new { p.OrganizationId, p.CompanyId, p.Start, p.End }))
            {
                var contract = new Contract
                {
                    OrganizationId = grp.Key.OrganizationId,
                    Number = "غير محدد",
                    CompanyId = grp.Key.CompanyId,
                    Type = "صيانة",
                    StartDate = grp.Key.Start,
                    EndDate = grp.Key.End,
                    Notes = "أُنشئ تلقائيًا من بيانات الأجهزة، يرجى تحديث الرقم"
                };
                foreach (var p in grp)
                    contract.Devices.Add(new ContractDevice { OrganizationId = grp.Key.OrganizationId, DeviceId = p.Id });
                db.Contracts.Add(contract);
            }
            if (pending.Count > 0) await db.SaveChangesAsync();

            // Vendors may only hold vendor roles: their old "Admin" accounts become VendorIT.
            var vendorOrgIds = db.Organizations.Where(o => o.Type == OrganizationType.Vendor).Select(o => o.Id);
            await db.Users.IgnoreQueryFilters()
                .Where(u => u.Role == UserRole.Admin && u.OrganizationId != null && vendorOrgIds.Contains(u.OrganizationId.Value))
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Role, UserRole.VendorIT));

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
