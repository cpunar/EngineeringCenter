using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using EngineeringCenter.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EngineeringCenter.Tests;

public class DeviceImporterTests
{
    private static readonly string[] Headers = { "الجهاز", "القسم", "الماركة", "الموديل", "رقم مسلسل", "الحالة الفنية", "تاريخ انتهاء الضمان", "عقد الصيانة", "رقم التواصل", "الشركة", "عمود غريب" };

    private static AppDbContext Make(string db) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(db).Options, new FakeTenant { OrganizationId = 1 });

    private static ImportRow Row(int n, string device, string? dept = "الأشعة", string? brand = "GE", string? model = "X1", object? serial = null,
        string? state = null, object? warranty = null, string? contract = null, object? phone = null, string? company = null)
    {
        var cells = new Dictionary<string, object?>
        {
            ["الجهاز"] = device, ["القسم"] = dept, ["الماركة"] = brand, ["الموديل"] = model, ["رقم مسلسل"] = serial, ["الحالة الفنية"] = state,
            ["تاريخ انتهاء الضمان"] = warranty, ["عقد الصيانة"] = contract, ["رقم التواصل"] = phone, ["الشركة"] = company, ["عمود غريب"] = null
        };
        return new ImportRow { RowNumber = n, Cells = cells };
    }

    private static Task<ImportReport> Run(AppDbContext db, bool commit, params ImportRow[] rows) =>
        new DeviceImporter(db).RunAsync(Headers, rows, commit, "admin", "f.xlsx");

    [Fact]
    public async Task A_preview_writes_nothing()
    {
        using var db = Make(nameof(A_preview_writes_nothing));
        var r = await Run(db, false, Row(2, "جهاز أشعة", serial: "S1"));
        Assert.Equal(1, r.Imported);
        Assert.False(r.Committed);
        Assert.Empty(db.Devices); Assert.Empty(db.Departments); Assert.Empty(db.AuditLogs);
    }

    [Fact]
    public async Task A_real_import_saves_rows_with_new_lookups_and_one_audit_row()
    {
        using var db = Make(nameof(A_real_import_saves_rows_with_new_lookups_and_one_audit_row));
        var r = await Run(db, true, Row(2, "جهاز أشعة", serial: "S1", company: "شركة س"), Row(3, "جهاز تنفس", serial: "S2"));
        Assert.True(r.Committed); Assert.Equal(2, r.Imported);
        Assert.Equal(2, db.Devices.Count()); Assert.Single(db.Departments); Assert.Equal(2, db.DeviceTypes.Count()); Assert.Single(db.Brands);
        var c = Assert.Single(db.Companies); Assert.True(c.IsActive); Assert.True(c.IsMaintenance);
        Assert.Equal(new[] { "D001-0001", "D001-0002" }, db.Devices.OrderBy(d => d.Id).Select(d => d.InternalId).ToArray());
        Assert.Single(db.AuditLogs);
    }

    [Fact]
    public async Task Bad_values_reject_the_row_with_a_reason_instead_of_being_changed_silently()
    {
        using var db = Make(nameof(Bad_values_reject_the_row_with_a_reason_instead_of_being_changed_silently));
        var r = await Run(db, true,
            Row(2, "ok", serial: "A"),
            Row(3, "x", serial: "B", state: "حالة غريبة"),
            Row(4, "x", serial: "C", warranty: "not a date"),
            Row(5, "x", serial: "D", contract: "ربما"),
            Row(6, "", serial: "E"),
            Row(7, "x", serial: "1.2E+11"));
        Assert.Equal(1, r.Imported); Assert.Equal(5, r.Rejected);
        Assert.Single(db.Devices);
        Assert.All(r.Issues.Where(i => i.Status == "rejected"), i => { Assert.NotEmpty(i.Messages); Assert.NotEmpty(i.Values); });   // the original data comes back
    }

    [Fact]
    public async Task Dates_are_read_from_real_dates_and_day_first_text_never_swapped()
    {
        using var db = Make(nameof(Dates_are_read_from_real_dates_and_day_first_text_never_swapped));
        await Run(db, true, Row(2, "a", serial: "A", warranty: new DateTime(2027, 4, 3)), Row(3, "b", serial: "B", warranty: "03/04/2027"), Row(4, "c", serial: "C", warranty: 46481.0));
        var d = db.Devices.OrderBy(x => x.Id).ToList();
        Assert.Equal(new DateOnly(2027, 4, 3), d[0].WarrantyEnd);
        Assert.Equal(new DateOnly(2027, 4, 3), d[1].WarrantyEnd);        // 3 April, not 4 March
        Assert.Equal(DateOnly.FromDateTime(DateTime.FromOADate(46481)), d[2].WarrantyEnd);
    }

    [Fact]
    public async Task Numbers_stored_as_numbers_keep_their_digits_and_phones_get_the_lost_zero_back()
    {
        using var db = Make(nameof(Numbers_stored_as_numbers_keep_their_digits_and_phones_get_the_lost_zero_back));
        var r = await Run(db, true, Row(2, "a", serial: 123456789012.0, phone: 1012345678.0));
        var d = Assert.Single(db.Devices);
        Assert.Equal("123456789012", d.Serial);
        Assert.Equal("01012345678", d.CustodianPhone);
        Assert.Contains(r.Issues, i => i.Status == "warning");           // the user is told the zero was added
    }

    [Fact]
    public async Task Duplicates_are_listed_with_a_reason_and_importing_the_same_file_twice_adds_nothing()
    {
        using var db = Make(nameof(Duplicates_are_listed_with_a_reason_and_importing_the_same_file_twice_adds_nothing));
        ImportRow[] file = { Row(2, "a", serial: "S1"), Row(3, "b", serial: "s1"), Row(4, "c", model: "PUMP"), Row(5, "c", model: "PUMP") };
        var first = await Run(db, true, file);
        Assert.Equal(3, first.Imported); Assert.Equal(1, first.Duplicates);            // repeated serial in the file; two identical unlabeled units are both real
        Assert.Equal(3, db.Devices.Count());
        var second = await Run(db, true, file);
        Assert.Equal(0, second.Imported); Assert.Equal(4, second.Duplicates);
        Assert.Equal(3, db.Devices.Count());
        Assert.All(second.Issues, i => Assert.Equal("duplicate", i.Status));
    }

    [Fact]
    public async Task Arabic_spelling_variants_reuse_the_same_department_and_type()
    {
        using var db = Make(nameof(Arabic_spelling_variants_reuse_the_same_department_and_type));
        await Run(db, true, Row(2, "جهاز أشعة", dept: "قسم الأشعة", serial: "A"), Row(3, "جهاز اشعة", dept: "قسم  الاشعة", serial: "B"));
        Assert.Single(db.Departments); Assert.Single(db.DeviceTypes);
    }

    [Fact]
    public async Task New_internal_ids_never_collide_even_after_devices_were_deleted()
    {
        using var db = Make(nameof(New_internal_ids_never_collide_even_after_devices_were_deleted));
        db.Departments.Add(new Department { Id = 1, OrganizationId = 1, Code = "D001", NameAr = "الأشعة" });
        db.DeviceTypes.Add(new DeviceType { Id = 1, OrganizationId = 1, Code = "T001", NameAr = "قديم" });
        db.Brands.Add(new Brand { Id = 1, OrganizationId = 1, Name = "OLD" });
        db.Devices.Add(new Device { OrganizationId = 1, InternalId = "D001-0007", DepartmentId = 1, DeviceTypeId = 1, BrandId = 1, Model = "M", Serial = "OLD1" });   // 1..6 were deleted earlier
        db.SaveChanges();
        await Run(db, true, Row(2, "جديد", serial: "N1"));
        Assert.Contains(db.Devices, d => d.InternalId == "D001-0008");
    }

    [Fact]
    public async Task A_file_without_the_device_column_is_refused_and_unknown_columns_are_reported()
    {
        using var db = Make(nameof(A_file_without_the_device_column_is_refused_and_unknown_columns_are_reported));
        var refused = await new DeviceImporter(db).RunAsync(new[] { "القسم" }, new[] { new ImportRow { RowNumber = 2, Cells = new() { ["القسم"] = "x" } } }, true, "a", "f");
        Assert.NotNull(refused.Fatal); Assert.Empty(db.Devices);

        var ok = await Run(db, false, Row(2, "a", serial: "S"));
        Assert.Contains("عمود غريب", ok.IgnoredColumns);
    }

    [Fact]
    public async Task Other_organizations_data_is_not_used_for_duplicate_checks()
    {
        var name = nameof(Other_organizations_data_is_not_used_for_duplicate_checks);
        using (var other = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseInMemoryDatabase(name).Options, new FakeTenant { OrganizationId = 2 }))
        {
            other.Departments.Add(new Department { Id = 9, OrganizationId = 2, Code = "D001", NameAr = "الأشعة" });
            other.DeviceTypes.Add(new DeviceType { Id = 9, OrganizationId = 2, Code = "T001", NameAr = "x" });
            other.Brands.Add(new Brand { Id = 9, OrganizationId = 2, Name = "GE" });
            other.Devices.Add(new Device { OrganizationId = 2, InternalId = "D001-0001", DepartmentId = 9, DeviceTypeId = 9, BrandId = 9, Model = "X1", Serial = "SAME" });
            other.SaveChanges();
        }
        using var db = Make(name);
        var r = await Run(db, true, Row(2, "a", serial: "SAME"));
        Assert.Equal(1, r.Imported); Assert.Equal(0, r.Duplicates);
    }

    [Fact]
    public async Task Each_error_names_the_exact_column_and_a_corrected_row_then_imports()
    {
        using var db = Make(nameof(Each_error_names_the_exact_column_and_a_corrected_row_then_imports));
        var bad = await Run(db, true, Row(2, "جهاز", serial: "S1", state: "غلط", warranty: "xx"));
        var issue = Assert.Single(bad.Issues);
        Assert.Contains("الحالة الفنية", issue.Fields.Keys);
        Assert.Contains("تاريخ انتهاء الضمان", issue.Fields.Keys);
        Assert.Contains("الجهاز", bad.Columns);
        Assert.Empty(db.Devices);

        // the engineer fixes the two cells on screen and sends the row again
        var fixedRow = Row(2, "جهاز", serial: "S1", state: "في الخدمة", warranty: "2027-01-31");
        var ok = await Run(db, true, fixedRow);
        Assert.Equal(1, ok.Imported); Assert.Single(db.Devices);
    }
}
