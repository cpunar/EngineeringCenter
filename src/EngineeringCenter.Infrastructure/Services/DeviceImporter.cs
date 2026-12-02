using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace EngineeringCenter.Infrastructure.Services;

/// <summary>One spreadsheet row: 1-based sheet row number plus raw cell values by header text.</summary>
public class ImportRow
{
    public int RowNumber { get; set; }
    public Dictionary<string, object?> Cells { get; set; } = new();
}

/// <summary>Anything that is not a plain "imported" row: rejected, duplicate, or imported-with-a-fix.</summary>
public class ImportIssue
{
    public int Row { get; set; }
    public string Status { get; set; } = "";                 // rejected | duplicate | warning
    public List<string> Messages { get; set; } = new();
    public Dictionary<string, string> Values { get; set; } = new();   // the original cells, so nothing is lost
    public Dictionary<string, string> Fields { get; set; } = new();   // column header -> what is wrong in that cell
}

public class ImportReport
{
    public bool Committed { get; set; }
    public string? Fatal { get; set; }                       // the whole file was refused (nothing saved)
    public int Total { get; set; }
    public int Imported { get; set; }                        // rows saved (or that would be saved, in a preview)
    public int Duplicates { get; set; }
    public int Rejected { get; set; }
    public int NewDepartments { get; set; }
    public int NewDeviceTypes { get; set; }
    public int NewBrands { get; set; }
    public int NewCompanies { get; set; }
    public List<string> IgnoredColumns { get; set; } = new();
    public List<string> Columns { get; set; } = new();               // the recognised columns, in sheet order (for the fix screen)
    public List<string> Notes { get; set; } = new();
    public List<ImportIssue> Issues { get; set; } = new();
    public string Message { get; set; } = "";
}

/// <summary>
/// Imports devices from spreadsheet rows. Nothing is written in a preview; a real import stages every
/// change and saves once, so it either fully succeeds or leaves the database untouched. A row is never
/// silently changed or dropped: bad values reject the row with a reason, duplicates are listed, and every
/// row that is not imported is returned with its original values.
/// </summary>
public class DeviceImporter
{
    public const int MaxRows = 10000;
    private readonly AppDbContext _db;
    public DeviceImporter(AppDbContext db) { _db = db; }

    private static readonly Dictionary<string, string[]> Aliases = new()
    {
        ["type"] = new[] { "الجهاز" },
        ["dept"] = new[] { "القسم" },
        ["brand"] = new[] { "الماركة" },
        ["model"] = new[] { "الموديل" },
        ["serial"] = new[] { "رقم مسلسل", "الرقم المسلسل", "رقم تسلسلي" },
        ["notes"] = new[] { "ملاحظات" },
        ["state"] = new[] { "الحالة الفنية" },
        ["custodian"] = new[] { "صاحب/ة العهدة", "صاحب العهدة", "صاحبة العهدة" },
        ["phone"] = new[] { "رقم التواصل" },
        ["company"] = new[] { "الشركة" },
        ["warrantyEnd"] = new[] { "تاريخ انتهاء الضمان" },
        ["contract"] = new[] { "عقد الصيانه", "عقد الصيانة" },
        ["contractStart"] = new[] { "تاريخ بدء عقد الصيانة", "تاريخ بدء عقد الصيانه" },
        ["contractEnd"] = new[] { "تاريخ انتهاء عقد الصيانة", "تاريخ انتهاء عقد الصيانه" },
    };

    private static readonly Dictionary<string, DeviceState> States = new()
    {
        ["في الخدمة"] = DeviceState.InService, ["عطلان"] = DeviceState.Faulty, ["تحت التقييم"] = DeviceState.UnderAssessment,
        ["تحت الصيانة"] = DeviceState.OutForMaintenance, ["خارج المستشفى - صيانة"] = DeviceState.OutForMaintenance,
        ["خارج المستشفى-صيانة"] = DeviceState.OutForMaintenance, ["خارج الخدمة"] = DeviceState.OutOfService,
        ["تحت الإخراج"] = DeviceState.OutOfService,
        ["in service"] = DeviceState.InService, ["faulty"] = DeviceState.Faulty, ["out of service"] = DeviceState.OutOfService,
    };

    private static readonly string[] DateFormats =
        { "yyyy-MM-dd", "d/M/yyyy", "dd/MM/yyyy", "d-M-yyyy", "dd-MM-yyyy", "d.M.yyyy", "yyyy/MM/dd", "d/M/yy" };

    /// <summary>Normalises Arabic text for matching only (never for what is stored).</summary>
    public static string Key(string? s)
    {
        if (string.IsNullOrWhiteSpace(s)) return "";
        var sb = new StringBuilder();
        foreach (var ch in s.Trim())
        {
            if (ch >= 'ً' && ch <= 'ٟ' || ch == 'ـ') continue;         // tashkeel, tatweel
            sb.Append(ch is 'أ' or 'إ' or 'آ' or 'ٱ' ? 'ا' : ch == 'ى' ? 'ي' : char.ToLowerInvariant(ch));
        }
        return Regex.Replace(sb.ToString(), @"\s+", " ").Trim();
    }

    private static string Collapse(string s) => Regex.Replace(s.Trim(), @"\s+", " ");

    private static string? Text(object? v)
    {
        switch (v)
        {
            case null: case DBNull: return null;
            case double d: return Math.Abs(d - Math.Round(d)) < 1e-9 && Math.Abs(d) < 1e15 ? ((long)Math.Round(d)).ToString(CultureInfo.InvariantCulture) : d.ToString("R", CultureInfo.InvariantCulture);
            case DateTime dt: return dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            default:
                var s = v.ToString()?.Trim();
                return string.IsNullOrEmpty(s) ? null : s;
        }
    }

    private static bool TryDate(object? raw, out DateOnly? date, out string? error)
    {
        date = null; error = null;
        if (raw == null || raw is DBNull) return true;
        DateTime dt;
        if (raw is DateTime d) dt = d;
        else if (raw is double x)
        {
            if (x < 1 || x > 80000) { error = "تاريخ غير مفهوم"; return false; }
            dt = DateTime.FromOADate(x);
        }
        else
        {
            var s = raw.ToString()?.Trim();
            if (string.IsNullOrEmpty(s)) return true;
            if (!DateTime.TryParseExact(s, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
            { error = "تاريخ غير مفهوم"; return false; }
        }
        if (dt.Year < 1990 || dt.Year > 2100) { error = "تاريخ غير منطقي"; return false; }
        date = DateOnly.FromDateTime(dt);
        return true;
    }

    public async Task<ImportReport> RunAsync(IReadOnlyList<string> headers, IReadOnlyList<ImportRow> rows, bool commit, string? actor, string? fileName)
    {
        var report = new ImportReport();
        if (rows.Count > MaxRows)
        {
            report.Fatal = $"الملف يحتوي أكثر من {MaxRows} صف. قسّمه إلى عدة ملفات.";
            report.Message = report.Fatal;
            return report;
        }

        // ---- columns -------------------------------------------------------------------------------
        var col = new Dictionary<string, string>();                 // field -> actual header text
        var known = new HashSet<string>();
        foreach (var h in headers)
        {
            var hk = Key(h);
            foreach (var (field, names) in Aliases)
                if (names.Any(n => Key(n) == hk)) { col.TryAdd(field, h); known.Add(h); }
        }
        if (!col.ContainsKey("type"))
        {
            report.Fatal = "العمود \"الجهاز\" غير موجود في الصف الأول من الملف. لم يتم استيراد شيء.";
            report.Message = report.Fatal;
            return report;
        }
        report.Columns = headers.Where(known.Contains).ToList();
        foreach (var h in headers)
            if (!string.IsNullOrWhiteSpace(h) && !known.Contains(h) && !Regex.IsMatch(h, @"^Column\d+$"))
                report.IgnoredColumns.Add(h);                        // data in these columns is NOT imported — tell the user

        object? Raw(ImportRow r, string field) => col.TryGetValue(field, out var h) && r.Cells.TryGetValue(h, out var v) ? v : null;
        string? Txt(ImportRow r, string field) => Text(Raw(r, field));

        // ---- what already exists (this organization only: the global query filter applies) -----------
        var depts = new Dictionary<string, Department>();
        foreach (var d in await _db.Departments.ToListAsync()) depts.TryAdd(Key(d.NameAr), d);
        var types = new Dictionary<string, DeviceType>();
        foreach (var t in await _db.DeviceTypes.ToListAsync()) types.TryAdd(Key(t.NameAr), t);
        var brands = new Dictionary<string, Brand>();
        foreach (var b in await _db.Brands.ToListAsync()) brands.TryAdd(Key(b.Name), b);
        var companies = new Dictionary<string, Company>();
        foreach (var c in await _db.Companies.ToListAsync()) companies.TryAdd(Key(c.Name), c);

        var existing = await _db.Devices.Select(d => new { d.InternalId, d.Serial, d.Model, Brand = d.Brand.Name, Dept = d.Department.NameAr }).ToListAsync();
        var usedIds = new HashSet<string>(existing.Select(e => e.InternalId), StringComparer.OrdinalIgnoreCase);
        var serials = new Dictionary<string, int>();                 // serial -> 0 = already in database, n = first row in this file
        var noSerialExisting = new Dictionary<string, int>();        // model|brand|dept -> how many already stored
        foreach (var e in existing)
        {
            if (!string.IsNullOrWhiteSpace(e.Serial)) serials.TryAdd(e.Serial.Trim().ToUpperInvariant(), 0);
            else
            {
                var k = $"{Key(e.Model)}|{Key(e.Brand)}|{Key(e.Dept)}";
                noSerialExisting[k] = noSerialExisting.GetValueOrDefault(k) + 1;
            }
        }
        var noSerialSeen = new Dictionary<string, int>();
        int noSerialImported = 0;

        // next free numbers for new department / type codes and per-department device numbers
        int NextNumber(IEnumerable<string> codes, char prefix) =>
            codes.Select(c => Regex.Match(c ?? "", $"^{prefix}(\\d+)$")).Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).DefaultIfEmpty(0).Max() + 1;
        int nextDept = NextNumber(depts.Values.Select(d => d.Code), 'D');
        int nextType = NextNumber(types.Values.Select(t => t.Code), 'T');
        var deviceSeq = new Dictionary<string, int>();
        foreach (var id in usedIds)
        {
            var i = id.LastIndexOf('-');
            if (i > 0 && int.TryParse(id[(i + 1)..], out var n))
            {
                var p = id[..i];
                if (n > deviceSeq.GetValueOrDefault(p)) deviceSeq[p] = n;
            }
        }

        var newDepts = new List<Department>(); var newTypes = new List<DeviceType>();
        var newBrands = new List<Brand>(); var newCompanies = new List<Company>();
        var devices = new List<Device>();

        // ---- rows ------------------------------------------------------------------------------------
        foreach (var row in rows)
        {
            if (row.Cells.Values.All(v => Text(v) == null)) continue;           // a completely empty row is not a record
            report.Total++;

            var errors = new List<string>(); var warns = new List<string>(); var fieldErr = new Dictionary<string, string>();
            // records an error against the exact column so the screen can point at the cell
            void Err(string field, string msg)
            {
                errors.Add(msg);
                var h = col.GetValueOrDefault(field) ?? field;
                fieldErr[h] = fieldErr.TryGetValue(h, out var old) ? old + " · " + msg : msg;
            }

            var typeName = Txt(row, "type");
            if (typeName == null) Err("type", "اسم الجهاز فارغ");
            var deptName = Collapse(Txt(row, "dept") ?? "غير محدد");
            var brandName = Collapse(Txt(row, "brand") ?? "غير معروف").ToUpperInvariant();
            var modelRaw = Txt(row, "model");
            var model = modelRaw == null ? "UNKNOWN" : Collapse(modelRaw).ToUpperInvariant();
            var serial = Txt(row, "serial");
            var notes = Txt(row, "notes");
            var custodian = Txt(row, "custodian");
            var phone = Txt(row, "phone");
            var companyName = Txt(row, "company");

            if (serial != null && Regex.IsMatch(serial, @"^\d(\.\d+)?E[+-]?\d+$", RegexOptions.IgnoreCase))
                Err("serial", "الرقم المسلسل ظهر بصيغة علمية (E+). اجعل العمود \"نص\" في الإكسل ثم أعد إدخاله");
            if (typeName != null && typeName.Length > 200) Err("type", "اسم الجهاز أطول من 200 حرف");
            if (deptName.Length > 200) Err("dept", "اسم القسم أطول من 200 حرف");
            if (brandName.Length > 200) Err("brand", "الماركة أطول من 200 حرف");
            if (model.Length > 200) Err("model", "الموديل أطول من 200 حرف");
            if (serial != null && serial.Length > 100) Err("serial", "الرقم المسلسل أطول من 100 حرف");
            if (notes != null && notes.Length > 2000) Err("notes", "الملاحظات أطول من 2000 حرف");
            if (custodian != null && custodian.Length > 200) Err("custodian", "اسم صاحب العهدة أطول من 200 حرف");
            if (companyName != null && companyName.Length > 200) Err("company", "اسم الشركة أطول من 200 حرف");

            if (phone != null)
            {
                var digits = Regex.Replace(phone, @"\D", "");
                if (digits == phone && ((digits.Length == 10 && digits[0] == '1') || (digits.Length == 9 && digits[0] == '5')))
                { phone = "0" + phone; warns.Add("رقم التواصل فقد الصفر الأول في الإكسل، تمت إضافته"); }
                if (phone.Length > 50) Err("phone", "رقم التواصل أطول من 50 حرفًا");
            }

            var state = DeviceState.InService;
            var stateText = Txt(row, "state");
            if (stateText != null && !States.TryGetValue(Key(stateText), out state) && !States.TryGetValue(stateText, out state))
                Err("state", $"الحالة الفنية غير معروفة: \"{stateText}\"");

            DateOnly? warrantyEnd = null, contractStart = null, contractEnd = null;
            foreach (var (field, label) in new[] { ("warrantyEnd", "انتهاء الضمان"), ("contractStart", "بدء العقد"), ("contractEnd", "انتهاء العقد") })
            {
                if (!TryDate(Raw(row, field), out var dt, out var err)) Err(field, $"{err}: {label} \"{Text(Raw(row, field))}\"");
                else if (field == "warrantyEnd") warrantyEnd = dt;
                else if (field == "contractStart") contractStart = dt;
                else contractEnd = dt;
            }
            if (contractStart.HasValue && contractEnd.HasValue && contractEnd < contractStart) warns.Add("تاريخ انتهاء العقد قبل تاريخ بدئه");

            var contractText = Txt(row, "contract");
            bool hasContract = false;
            if (contractText == null) hasContract = contractStart.HasValue || contractEnd.HasValue;   // dates without a yes/no still mean a contract
            else
            {
                var ck = Key(contractText);
                if (ck is "نعم" or "yes" or "y" or "true" or "1" or "موجود") hasContract = true;
                else if (ck is "لا" or "no" or "n" or "false" or "0" or "لا يوجد") hasContract = false;
                else Err("contract", $"عقد الصيانة غير مفهوم: \"{contractText}\" (اكتب نعم أو لا)");
            }

            bool newDept = !depts.ContainsKey(Key(deptName));
            bool newType = typeName != null && !types.ContainsKey(Key(typeName));
            if (newDept && nextDept > 999) Err("dept", "تجاوز عدد الأقسام الحد المسموح (999)");

            if (errors.Count > 0) { report.Rejected++; report.Issues.Add(Issue(row, "rejected", errors.Concat(warns), fieldErr)); continue; }

            // ---- duplicates ----
            string? dupReason = null;
            if (serial != null)
            {
                var sk = serial.ToUpperInvariant();
                if (serials.TryGetValue(sk, out var first))
                    dupReason = first == 0 ? "الرقم المسلسل موجود مسبقًا في النظام" : $"الرقم المسلسل مكرر داخل الملف (أول ظهور في الصف {first})";
                else serials[sk] = row.RowNumber;
            }
            else
            {
                // several identical units without serials are normal; only the ones already stored count as duplicates
                var k = $"{Key(model)}|{Key(brandName)}|{Key(deptName)}";
                var seen = noSerialSeen[k] = noSerialSeen.GetValueOrDefault(k) + 1;
                if (seen <= noSerialExisting.GetValueOrDefault(k)) dupReason = "جهاز مماثل بدون رقم مسلسل موجود مسبقًا (نفس الموديل والماركة والقسم)";
                else noSerialImported++;
            }
            if (dupReason != null) { report.Duplicates++; report.Issues.Add(Issue(row, "duplicate", new[] { dupReason })); continue; }

            // ---- resolve or stage the related records ----
            if (!depts.TryGetValue(Key(deptName), out var dept))
            {
                dept = new Department { NameAr = deptName, Code = $"D{nextDept++:D3}" };
                depts[Key(deptName)] = dept; newDepts.Add(dept);
            }
            if (!types.TryGetValue(Key(typeName!), out var type))
            {
                type = new DeviceType { NameAr = Collapse(typeName!), Code = $"T{nextType++:D3}" };
                types[Key(typeName!)] = type; newTypes.Add(type);
            }
            if (!brands.TryGetValue(Key(brandName), out var brand))
            {
                brand = new Brand { Name = brandName };
                brands[Key(brandName)] = brand; newBrands.Add(brand);
            }
            Company? company = null;
            if (companyName != null && !companies.TryGetValue(Key(companyName), out company))
            {
                company = new Company { Name = Collapse(companyName), IsActive = true, IsMaintenance = true };
                companies[Key(companyName)] = company; newCompanies.Add(company);
            }

            // internal id: next free number for the department prefix (never collides, even after deletions)
            var seq = deviceSeq.GetValueOrDefault(dept.Code) + 1;
            string internalId;
            while (usedIds.Contains(internalId = $"{dept.Code}-{seq:D4}")) seq++;
            deviceSeq[dept.Code] = seq; usedIds.Add(internalId);

            devices.Add(new Device
            {
                InternalId = internalId, Department = dept, DeviceType = type, Brand = brand, Model = model, Serial = serial, Notes = notes,
                CustodianName = custodian, CustodianPhone = phone, MaintenanceCompany = company,
                HasMaintenanceContract = hasContract, ContractStart = contractStart, ContractEnd = contractEnd,
                WarrantyEnd = warrantyEnd, DeviceState = state
            });
            report.Imported++;
            if (warns.Count > 0) report.Issues.Add(Issue(row, "warning", warns));
        }

        report.NewDepartments = newDepts.Count; report.NewDeviceTypes = newTypes.Count;
        report.NewBrands = newBrands.Count; report.NewCompanies = newCompanies.Count;
        if (noSerialImported > 0) report.Notes.Add($"{noSerialImported} جهاز بدون رقم مسلسل (لا يمكن كشف تكراره مستقبلًا إلا بتطابق الموديل والماركة والقسم)");
        if (report.IgnoredColumns.Count > 0) report.Notes.Add("أعمدة لم يتعرف عليها النظام ولم تُستورد بياناتها: " + string.Join("، ", report.IgnoredColumns));

        // ---- save (once = all or nothing) ------------------------------------------------------------
        if (commit && devices.Count > 0)
        {
            try
            {
                _db.Departments.AddRange(newDepts); _db.DeviceTypes.AddRange(newTypes);
                _db.Brands.AddRange(newBrands); _db.Companies.AddRange(newCompanies);
                _db.Devices.AddRange(devices);
                _db.Audit(actor, "import.devices", "Device", fileName,
                    $"imported={report.Imported}; duplicates={report.Duplicates}; rejected={report.Rejected}; total={report.Total}");
                await _db.SaveChangesAsync();
                report.Committed = true;
            }
            catch (Exception ex)
            {
                report.Committed = false;
                report.Imported = 0;
                report.Fatal = "فشل الحفظ ولم يتم حفظ أي شيء: " + (ex.InnerException?.Message ?? ex.Message);
                report.Message = report.Fatal;
                return report;
            }
        }

        report.Message = commit
            ? $"تم استيراد {report.Imported} جهاز. مكرر: {report.Duplicates}. مرفوض: {report.Rejected}."
            : $"معاينة فقط (لم يُحفظ شيء): سيُستورد {report.Imported} جهاز. مكرر: {report.Duplicates}. مرفوض: {report.Rejected}.";
        return report;

        ImportIssue Issue(ImportRow r, string status, IEnumerable<string> msgs, Dictionary<string, string>? fields = null) => new()
        {
            Row = r.RowNumber, Status = status, Messages = msgs.ToList(), Fields = fields ?? new(),
            Values = r.Cells.Where(c => Text(c.Value) != null).ToDictionary(c => c.Key, c => Text(c.Value)!)
        };
    }
}
