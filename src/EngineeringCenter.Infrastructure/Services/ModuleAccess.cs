using EngineeringCenter.Application.Enums;
using EngineeringCenter.Application.Tenancy;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace EngineeringCenter.Infrastructure.Services;

public record OrgAccess(HashSet<string> Modules, int? MaxUsers, OrganizationType Type, bool SeparateDuties = false);

// What an organization may use. Read from the database (cached for a minute, and cleared when the owner changes it),
// so a change by the platform owner applies to everyone without logging in again.
public class ModuleAccess
{
    private readonly AppDbContext _db;
    private readonly IMemoryCache _cache;
    public ModuleAccess(AppDbContext db, IMemoryCache cache) { _db = db; _cache = cache; }
    private static string Key(int orgId) => $"orgaccess:{orgId}";

    public async Task<OrgAccess?> GetAsync(int orgId)
    {
        if (_cache.TryGetValue(Key(orgId), out OrgAccess? hit)) return hit;
        var org = await _db.Organizations.AsNoTracking().FirstOrDefaultAsync(o => o.Id == orgId);
        if (org == null) return null;
        var access = new OrgAccess(ModuleCatalog.Effective(org).ToHashSet(), ModuleCatalog.EffectiveMaxUsers(org), org.Type, org.SeparateDuties);
        _cache.Set(Key(orgId), access, TimeSpan.FromMinutes(1));
        return access;
    }

    public async Task<bool> IsSeparatedAsync(int orgId) => (await GetAsync(orgId))?.SeparateDuties ?? false;

    public void Invalidate(int orgId) => _cache.Remove(Key(orgId));

    public async Task<bool> IsEnabledAsync(int orgId, string module) => (await GetAsync(orgId))?.Modules.Contains(module) ?? false;

    // The user limit counts ACTIVE users; deactivating a user frees a place.
    public async Task<string?> CanActivateUserAsync(int orgId)
    {
        var access = await GetAsync(orgId);
        if (access?.MaxUsers == null) return null;
        var active = await _db.Users.IgnoreQueryFilters().CountAsync(u => u.OrganizationId == orgId && u.IsActive);
        return active >= access.MaxUsers ? $"The user limit of your plan ({access.MaxUsers}) has been reached. Deactivate a user or ask for a higher plan." : null;
    }
}
