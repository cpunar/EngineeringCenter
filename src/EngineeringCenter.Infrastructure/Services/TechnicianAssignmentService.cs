using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EngineeringCenter.Infrastructure.Services;

// All changes to device <-> technician assignments go through here, so every change
// writes its audit row. The caller commits everything with ONE SaveChangesAsync.
public class TechnicianAssignmentService
{
    private readonly AppDbContext _db;
    public TechnicianAssignmentService(AppDbContext db) { _db = db; }

    // Replaces the technicians of one device. Returns an error text, or null when staged.
    public async Task<string?> SetForDeviceAsync(int deviceId, IEnumerable<int> technicianIds, string? actor)
    {
        var wanted = technicianIds.Distinct().ToHashSet();
        if (!await _db.Devices.AnyAsync(d => d.Id == deviceId)) return "Device not found.";

        var validCount = await _db.Users.CountAsync(u => wanted.Contains(u.Id) && u.IsActive && u.Role == UserRole.DepartmentTechnician);
        if (validCount != wanted.Count) return "Choose active department technicians only.";

        var rows = await _db.DeviceTechnicianAssignments.Where(a => a.DeviceId == deviceId).ToListAsync();

        // Rows of deactivated technicians are replaced once a new technician is chosen.
        if (wanted.Count > 0)
            foreach (var orphan in rows.Where(r => r.IsOrphaned).ToList())
            {
                _db.DeviceTechnicianAssignments.Remove(orphan);
                _db.Audit(actor, "assignment.replace", nameof(Device), deviceId, $"technician={orphan.TechnicianUserId} replaced");
                rows.Remove(orphan);
            }

        foreach (var row in rows.Where(r => !r.IsOrphaned && !wanted.Contains(r.TechnicianUserId)).ToList())
        {
            _db.DeviceTechnicianAssignments.Remove(row);
            _db.Audit(actor, "assignment.remove", nameof(Device), deviceId, $"technician={row.TechnicianUserId}");
        }
        var have = rows.Select(r => r.TechnicianUserId).ToHashSet();
        foreach (var tid in wanted.Where(t => !have.Contains(t)))
        {
            _db.DeviceTechnicianAssignments.Add(new DeviceTechnicianAssignment { DeviceId = deviceId, TechnicianUserId = tid, AssignedByUsername = actor });
            _db.Audit(actor, "assignment.add", nameof(Device), deviceId, $"technician={tid}");
        }
        return null;
    }

    // Replaces the devices of one technician, but only inside the devices the caller may manage
    // (manageableDepartmentIds == null means all departments).
    public async Task<string?> SetForTechnicianAsync(int technicianId, IEnumerable<int> deviceIds, string? actor, List<int>? manageableDepartmentIds)
    {
        if (!await _db.Users.AnyAsync(u => u.Id == technicianId && u.IsActive && u.Role == UserRole.DepartmentTechnician))
            return "Technician not found or not active.";

        var wanted = deviceIds.Distinct().ToHashSet();
        IQueryable<Device> scope = _db.Devices;
        if (manageableDepartmentIds != null) scope = scope.Where(d => manageableDepartmentIds.Contains(d.DepartmentId));

        var allowedIds = await scope.Where(d => wanted.Contains(d.Id)).Select(d => d.Id).ToListAsync();
        if (allowedIds.Count != wanted.Count) return "Some devices are not in your departments.";

        var rows = await _db.DeviceTechnicianAssignments
            .Where(a => a.TechnicianUserId == technicianId && scope.Any(d => d.Id == a.DeviceId)).ToListAsync();

        foreach (var row in rows.Where(r => !wanted.Contains(r.DeviceId)))
        {
            _db.DeviceTechnicianAssignments.Remove(row);
            _db.Audit(actor, "assignment.remove", nameof(Device), row.DeviceId, $"technician={technicianId}");
        }
        var have = rows.Select(r => r.DeviceId).ToHashSet();
        foreach (var did in wanted.Where(d => !have.Contains(d)))
        {
            _db.DeviceTechnicianAssignments.Add(new DeviceTechnicianAssignment { DeviceId = did, TechnicianUserId = technicianId, AssignedByUsername = actor });
            _db.Audit(actor, "assignment.add", nameof(Device), did, $"technician={technicianId}");
        }
        var orphans = await _db.DeviceTechnicianAssignments.Where(a => a.IsOrphaned && wanted.Contains(a.DeviceId)).ToListAsync();
        _db.DeviceTechnicianAssignments.RemoveRange(orphans);
        return null;
    }

    // Technician deactivated: keep the rows, mark them "needs a technician".
    public async Task OrphanForUserAsync(int userId, string? actor)
    {
        var rows = await _db.DeviceTechnicianAssignments.Where(a => a.TechnicianUserId == userId && !a.IsOrphaned).ToListAsync();
        foreach (var r in rows)
        {
            r.IsOrphaned = true;
            _db.Audit(actor, "assignment.orphan", nameof(Device), r.DeviceId, $"technician={userId} deactivated");
        }
    }

    // Technician reactivated before a replacement was chosen: give the devices back.
    public async Task RestoreForUserAsync(int userId, string? actor)
    {
        var rows = await _db.DeviceTechnicianAssignments.Where(a => a.TechnicianUserId == userId && a.IsOrphaned).ToListAsync();
        foreach (var r in rows)
        {
            r.IsOrphaned = false;
            _db.Audit(actor, "assignment.restore", nameof(Device), r.DeviceId, $"technician={userId} reactivated");
        }
    }

    // Technician deleted (or no longer a technician): remove every assignment.
    public async Task RemoveForUserAsync(int userId, string? actor)
    {
        var rows = await _db.DeviceTechnicianAssignments.Where(a => a.TechnicianUserId == userId).ToListAsync();
        foreach (var r in rows)
        {
            _db.DeviceTechnicianAssignments.Remove(r);
            _db.Audit(actor, "assignment.remove", nameof(Device), r.DeviceId, $"technician={userId} removed");
        }
    }
}
