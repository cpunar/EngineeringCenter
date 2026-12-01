using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using EngineeringCenter.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EngineeringCenter.Tests;

public class InventoryServiceTests
{
    private static AppDbContext Make(string db, int? org) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(db).Options, new FakeTenant { OrganizationId = org });

    // Vendor org 1 with a keeper, plus a plain part (min 5) and a serial part. Org 2 is another vendor.
    private static void Seed(string name)
    {
        using var db = Make(name, null);
        db.Organizations.AddRange(new Organization { Id = 1, Name = "V1" }, new Organization { Id = 2, Name = "V2" });
        db.Users.Add(new User { Id = 1, Username = "keeper", PasswordHash = "x", Role = UserRole.VendorInventory, OrganizationId = 1 });
        db.Parts.AddRange(
            new Part { Id = 1, OrganizationId = 1, PartNumber = "P-1", Name = "Fuse", MinimumQuantity = 5 },
            new Part { Id = 2, OrganizationId = 1, PartNumber = "P-2", Name = "Board", TracksSerials = true },
            new Part { Id = 3, OrganizationId = 2, PartNumber = "P-1", Name = "Other vendor fuse" });
        db.SaveChanges();
    }

    private static async Task<(AppDbContext db, InventoryService svc, Part fuse, Part board)> Open(string name)
    {
        Seed(name);
        var db = Make(name, 1);
        return (db, new InventoryService(db), await db.Parts.FirstAsync(p => p.Id == 1), await db.Parts.FirstAsync(p => p.Id == 2));
    }

    [Fact]
    public async Task Quantity_is_the_sum_of_the_ledger()
    {
        var (db, svc, fuse, _) = await Open(nameof(Quantity_is_the_sum_of_the_ledger));
        Assert.Null(await svc.ReceiveAsync(fuse, 10, null, "keeper", null)); await db.SaveChangesAsync();
        Assert.Null(await svc.IssueAsync(fuse, 3, null, "keeper", "T-1", null, "keeper")); await db.SaveChangesAsync();
        Assert.Null(await svc.AdjustAsync(fuse, -1, "count", "keeper")); await db.SaveChangesAsync();
        Assert.Equal(6, await svc.OnHandAsync(fuse.Id));
        Assert.Equal(3, db.StockMovements.Count());
    }

    [Fact]
    public async Task Stock_cannot_go_negative()
    {
        var (db, svc, fuse, _) = await Open(nameof(Stock_cannot_go_negative));
        await svc.ReceiveAsync(fuse, 2, null, "keeper", null); await db.SaveChangesAsync();
        Assert.NotNull(await svc.IssueAsync(fuse, 3, null, "keeper", null, null, "keeper"));
        Assert.NotNull(await svc.AdjustAsync(fuse, -3, "x", "keeper"));
        Assert.Equal(2, await svc.OnHandAsync(fuse.Id));
    }

    [Fact]
    public async Task Adjustment_needs_a_reason()
    {
        var (db, svc, fuse, _) = await Open(nameof(Adjustment_needs_a_reason));
        Assert.NotNull(await svc.AdjustAsync(fuse, 1, "  ", "keeper"));
    }

    [Fact]
    public async Task Crossing_below_the_minimum_notifies_the_keeper_once()
    {
        var (db, svc, fuse, _) = await Open(nameof(Crossing_below_the_minimum_notifies_the_keeper_once));
        await svc.ReceiveAsync(fuse, 6, null, "keeper", null); await db.SaveChangesAsync();
        Assert.Equal(0, db.Notifications.Count());
        await svc.IssueAsync(fuse, 2, null, "keeper", null, null, "keeper"); await db.SaveChangesAsync();   // 6 -> 4: crosses 5
        Assert.Equal(1, db.Notifications.Count());
        await svc.IssueAsync(fuse, 1, null, "keeper", null, null, "keeper"); await db.SaveChangesAsync();   // 4 -> 3: already below
        Assert.Equal(1, db.Notifications.Count());
    }

    [Fact]
    public async Task Serial_parts_need_one_distinct_serial_per_unit_and_follow_their_status()
    {
        var (db, svc, _, board) = await Open(nameof(Serial_parts_need_one_distinct_serial_per_unit_and_follow_their_status));
        Assert.NotNull(await svc.ReceiveAsync(board, 2, new[] { "A" }, "keeper", null));
        Assert.NotNull(await svc.ReceiveAsync(board, 2, new[] { "A", "A" }, "keeper", null));
        Assert.Null(await svc.ReceiveAsync(board, 2, new[] { "A", "B" }, "keeper", null)); await db.SaveChangesAsync();
        Assert.NotNull(await svc.ReceiveAsync(board, 1, new[] { "A" }, "keeper", null));              // already registered

        Assert.Null(await svc.IssueAsync(board, 1, new[] { "A" }, "keeper", "T-9", null, "keeper")); await db.SaveChangesAsync();
        Assert.Equal(PartSerialStatus.Issued, db.PartSerials.Single(s => s.SerialNumber == "A").Status);
        Assert.NotNull(await svc.IssueAsync(board, 1, new[] { "A" }, "keeper", null, null, "keeper")); // not in stock any more
        Assert.Equal(1, await svc.OnHandAsync(board.Id));
    }

    [Fact]
    public async Task Return_puts_unused_back_in_stock_and_records_faulty_separately()
    {
        var (db, svc, fuse, _) = await Open(nameof(Return_puts_unused_back_in_stock_and_records_faulty_separately));
        await svc.ReceiveAsync(fuse, 10, null, "keeper", null);
        await svc.IssueAsync(fuse, 4, null, "keeper", "T-1", null, "keeper"); await db.SaveChangesAsync();   // 6 on hand
        Assert.Null(await svc.ReturnAsync(fuse, 3, 1, null, null, "keeper", "T-1", "keeper", null)); await db.SaveChangesAsync();
        Assert.Equal(9, await svc.OnHandAsync(fuse.Id));                 // 6 + 3 unused, the faulty one is not stock
        var f = db.FaultyPartRecords.Single();
        Assert.Equal(1, f.Quantity); Assert.Equal("T-1", f.TicketNumber);
    }

    [Fact]
    public async Task Serial_return_marks_faulty_serials_faulty()
    {
        var (db, svc, _, board) = await Open(nameof(Serial_return_marks_faulty_serials_faulty));
        await svc.ReceiveAsync(board, 2, new[] { "A", "B" }, "keeper", null);
        await svc.IssueAsync(board, 2, new[] { "A", "B" }, "keeper", "T-2", null, "keeper"); await db.SaveChangesAsync();
        Assert.Null(await svc.ReturnAsync(board, 1, 1, new[] { "A" }, new[] { "B" }, "keeper", "T-2", "keeper", null)); await db.SaveChangesAsync();
        Assert.Equal(PartSerialStatus.InStock, db.PartSerials.Single(s => s.SerialNumber == "A").Status);
        Assert.Equal(PartSerialStatus.Faulty, db.PartSerials.Single(s => s.SerialNumber == "B").Status);
        Assert.Equal(1, await svc.OnHandAsync(board.Id));
    }

    [Fact]
    public async Task A_stock_change_and_its_audit_row_are_saved_together()
    {
        var (db, svc, fuse, _) = await Open(nameof(A_stock_change_and_its_audit_row_are_saved_together));
        await svc.ReceiveAsync(fuse, 3, null, "keeper", null);
        Assert.Empty(db.StockMovements.AsNoTracking().ToList());          // nothing saved yet
        await db.SaveChangesAsync();
        Assert.Equal(1, db.AuditLogs.Count(a => a.Action == "stock.in"));
    }

    [Fact]
    public async Task Another_vendor_cannot_see_these_parts_or_movements()
    {
        var (db, svc, fuse, _) = await Open(nameof(Another_vendor_cannot_see_these_parts_or_movements));
        await svc.ReceiveAsync(fuse, 3, null, "keeper", null); await db.SaveChangesAsync();
        using var other = Make(nameof(Another_vendor_cannot_see_these_parts_or_movements), 2);
        Assert.Equal(new[] { 3 }, other.Parts.Select(p => p.Id).ToArray());
        Assert.Empty(other.StockMovements);
        Assert.Empty(other.PartSerials);
    }
}
