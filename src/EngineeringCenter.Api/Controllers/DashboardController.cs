using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringCenter.Api.Controllers
{
    [Authorize(Roles = "Admin,Engineer,Manager")]
    [RequireManagement]
    [RequireModule("dashboard")]
    [ApiController]
    [Route("api/[controller]")]
    public class DashboardController : ControllerBase
    {
        private readonly AppDbContext _context;

        public DashboardController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> Get()
        {
            var allowed = await AccessRules.AllowedDepartmentIdsAsync(_context, User);
            IQueryable<Device> scoped = _context.Devices;
            if (allowed != null) scoped = scoped.Where(d => allowed.Contains(d.DepartmentId));

            var active = scoped.Where(d => d.DeviceState != DeviceState.OutOfService);
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var in30 = today.AddDays(30);
            var in90 = today.AddDays(90);

            // ---- devices ----
            var total = await active.CountAsync();
            var byStatus = await active.GroupBy(d => (int)d.DeviceState)
                .Select(g => new { State = g.Key, Count = g.Count() }).ToListAsync();
            var byBrand = await active.GroupBy(d => d.Brand.Name)
                .Select(g => new { Name = g.Key, Count = g.Count() }).OrderByDescending(x => x.Count).Take(10).ToListAsync();
            var byType = await active.GroupBy(d => d.DeviceType.NameAr)
                .Select(g => new { Name = g.Key, Count = g.Count() }).OrderByDescending(x => x.Count).Take(10).ToListAsync();
            var deptCounts = await active.GroupBy(d => d.DepartmentId)
                .Select(g => new { Id = g.Key, Count = g.Count() }).ToListAsync();
            var deptNames = await _context.Departments.ToDictionaryAsync(d => d.Id, d => d.NameAr);
            var byDepartment = deptCounts
                .Select(x => new { Name = deptNames.GetValueOrDefault(x.Id) ?? "—", x.Count })
                .OrderByDescending(x => x.Count).Take(10).ToList();
            var byCompany = await active.Where(d => d.MaintenanceCompanyId != null)
                .GroupBy(d => d.MaintenanceCompany!.Name)
                .Select(g => new { Name = g.Key, Count = g.Count() }).OrderByDescending(x => x.Count).Take(10).ToListAsync();

            // manufacturer x building matrix
            var matrixRows = await active.Where(d => d.BuildingId != null)
                .GroupBy(d => new { Brand = d.Brand.Name, Building = d.Building!.NameAr })
                .Select(g => new { g.Key.Brand, g.Key.Building, Count = g.Count() })
                .ToListAsync();
            var topBrands = matrixRows.GroupBy(r => r.Brand).OrderByDescending(g => g.Sum(x => x.Count)).Take(8).Select(g => g.Key).ToList();
            var matrix = matrixRows.Where(r => topBrands.Contains(r.Brand)).ToList();

            var underWarranty = await active.CountAsync(d => d.WarrantyEnd != null && d.WarrantyEnd >= today);
            var warrantyExpiring = await active.CountAsync(d => d.WarrantyEnd != null && d.WarrantyEnd >= today && d.WarrantyEnd <= in90);

            // ---- contracts (admin / overview) ----
            object? contracts = null;
            if (AccessRules.Has(User, AccessRules.Overview))
            {
                contracts = new
                {
                    Total = await _context.Contracts.CountAsync(),
                    Active = await _context.Contracts.CountAsync(c => c.EndDate >= today),
                    Expiring = await _context.Contracts.CountAsync(c => c.EndDate >= today && c.EndDate <= in90),
                    Expired = await _context.Contracts.CountAsync(c => c.EndDate < today)
                };
            }

            // ---- maintenance ----
            var ev = _context.MaintenanceEvents.Where(e => scoped.Select(d => d.Id).Contains(e.DeviceId));
            var totalEvents = await ev.CountAsync();
            var totalCost = await ev.SumAsync(e => (decimal?)e.Cost) ?? 0m;
            var byAction = await ev.GroupBy(e => (int)e.Action).Select(g => new { Action = g.Key, Count = g.Count() }).ToListAsync();
            var eventsByCompany = await ev.Where(e => e.CompanyId != null)
                .GroupBy(e => e.Company!.Name)
                .Select(g => new { Name = g.Key, Count = g.Count(), Cost = g.Sum(x => (decimal?)x.Cost) ?? 0m })
                .OrderByDescending(x => x.Count).Take(10).ToListAsync();

            // Everything below is computed from the lightweight list of dates.
            var rows = await ev.Select(e => new { e.Id, e.DeviceId, e.Date, e.NextDueDate }).ToListAsync();

            var monthStart = new DateOnly(today.Year, today.Month, 1).AddMonths(-11);
            var timeline = Enumerable.Range(0, 12).Select(i =>
            {
                var m = monthStart.AddMonths(i);
                return new { Month = $"{m.Year}-{m.Month:D2}", Count = rows.Count(r => r.Date.Year == m.Year && r.Date.Month == m.Month) };
            }).ToList();

            // latest record of each device decides whether it is overdue
            var latest = rows.GroupBy(r => r.DeviceId)
                .Select(g => g.OrderByDescending(r => r.Date).ThenByDescending(r => r.Id).First())
                .Where(r => r.NextDueDate != null).ToList();
            var overdue = latest.Count(r => r.NextDueDate < today);
            var upcoming = latest.Count(r => r.NextDueDate >= today && r.NextDueDate <= in30);

            // mean time between maintenance (days), per device with 2+ records
            var gaps = new List<int>();
            foreach (var g in rows.GroupBy(r => r.DeviceId))
            {
                var dates = g.Select(r => r.Date).Distinct().OrderBy(x => x).ToList();
                for (int i = 1; i < dates.Count; i++) gaps.Add(dates[i].DayNumber - dates[i - 1].DayNumber);
            }
            double? mtbm = gaps.Count > 0 ? Math.Round(gaps.Average(), 1) : null;

            var topIds = rows.GroupBy(r => r.DeviceId).OrderByDescending(g => g.Count()).Take(10)
                .Select(g => new { DeviceId = g.Key, Count = g.Count() }).ToList();
            var topIdList = topIds.Select(t => t.DeviceId).ToList();
            var labels = await _context.Devices.Where(d => topIdList.Contains(d.Id))
                .Select(d => new { d.Id, d.InternalId, Name = d.DeviceType.NameAr + " " + d.Brand.Name }).ToListAsync();
            var topDevices = topIds.Select(t =>
            {
                var l = labels.FirstOrDefault(x => x.Id == t.DeviceId);
                return new { Name = l == null ? "—" : $"{l.InternalId} {l.Name}", t.Count };
            }).ToList();
            int devicesWithEvents = rows.Select(r => r.DeviceId).Distinct().Count();

            // ---- requests and store ----
            var reqQuery = _context.SupplyRequests.Where(r => !r.IsArchived);
            if (allowed != null && !AccessRules.Has(User, AccessRules.Requests)) reqQuery = reqQuery.Where(r => allowed.Contains(r.DepartmentId));
            var requestCounts = await reqQuery.GroupBy(r => (int)r.Stage).Select(g => new { Stage = g.Key, Count = g.Count() }).ToListAsync();
            int? storeCount = AccessRules.Has(User, AccessRules.Store) ? await _context.StoreItems.CountAsync() : null;

            return Ok(new
            {
                Devices = new { Total = total, UnderWarranty = underWarranty, WarrantyExpiring = warrantyExpiring },
                ByStatus = byStatus, ByBrand = byBrand, ByType = byType, ByDepartment = byDepartment, ByCompany = byCompany,
                Matrix = matrix,
                Contracts = contracts,
                Maintenance = new
                {
                    TotalEvents = totalEvents,
                    TotalCost = totalCost,
                    Overdue = overdue,
                    Upcoming30 = upcoming,
                    MeanDaysBetween = mtbm,
                    DevicesWithEvents = devicesWithEvents,
                    PerDevice = devicesWithEvents == 0 ? 0 : Math.Round((double)totalEvents / devicesWithEvents, 1),
                    ByAction = byAction,
                    Timeline = timeline,
                    ByCompany = eventsByCompany,
                    TopDevices = topDevices
                },
                Requests = requestCounts,
                StoreCount = storeCount
            });
        }
    }
}
