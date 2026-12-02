using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using EngineeringCenter.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace EngineeringCenter.Api;

// Sends the reminders and late alerts of periodic maintenance even when nobody opens the screen.
// It runs without a logged-in user, so the services filter on each vendor organization explicitly.
public class PeriodicMaintenanceWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<PeriodicMaintenanceWorker> _log;
    public PeriodicMaintenanceWorker(IServiceScopeFactory scopes, ILogger<PeriodicMaintenanceWorker> log) { _scopes = scopes; _log = log; }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try { await Task.Delay(TimeSpan.FromMinutes(1), stop); } catch (OperationCanceledException) { return; }
        while (!stop.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var svc = scope.ServiceProvider.GetRequiredService<PeriodicMaintenanceService>();
                var today = DateOnly.FromDateTime(DateTime.UtcNow);
                var access = scope.ServiceProvider.GetRequiredService<ModuleAccess>();
                var vendors = await db.Organizations.Where(o => o.Type == OrganizationType.Vendor && o.IsActive).Select(o => o.Id).ToListAsync(stop);
                foreach (var id in vendors)
                {
                    if (!await access.IsEnabledAsync(id, "plans")) continue;      // the owner switched this feature off for the vendor
                    if (await svc.RunAsync(id, today) > 0) await db.SaveChangesAsync(stop);
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex) { _log.LogError(ex, "Periodic maintenance run failed"); }
            try { await Task.Delay(TimeSpan.FromHours(6), stop); } catch (OperationCanceledException) { return; }
        }
    }
}
