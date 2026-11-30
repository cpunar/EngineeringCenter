using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace EngineeringCenter.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class DevicesController : ControllerBase
    {
        private readonly AppDbContext _context;

        public DevicesController(AppDbContext context)
        {
            _context = context;
        }

        // HELPER: department ids the logged-in user may work with.
        // Returns null for Admin (meaning "all departments").
        private Task<List<int>?> GetAllowedDepartmentIdsAsync() => Access.AllowedDepartmentIdsAsync(_context, User);

        // HELPER: Restricts data based on the logged-in user's department
        private async Task<IQueryable<Device>> ApplyDepartmentFilter(IQueryable<Device> query)
        {
            var allowedDeptIds = await GetAllowedDepartmentIdsAsync();

            if (allowedDeptIds == null) return query;

            return query.Where(d => allowedDeptIds.Contains(d.DepartmentId));
        }

        [HttpGet("allowed-departments")]
        public async Task<IActionResult> GetAllowedDepartments()
        {
            var allowedDeptIds = await GetAllowedDepartmentIdsAsync();

            var query = _context.Departments.AsQueryable();
            if (allowedDeptIds != null)
                query = query.Where(d => allowedDeptIds.Contains(d.Id));

            var departments = await query
                .OrderBy(d => d.NameAr)
                .Select(d => new { d.Id, d.NameAr, d.Code })
                .ToListAsync();

            return Ok(departments);
        }

        private static readonly Dictionary<int, string> StateLabels = new()
        {
            { 0, "في الخدمة" }, { 1, "عطلان" }, { 2, "تحت التقييم" }, { 3, "خارج المستشفى - صيانة" }, { 4, "خارج الخدمة" }
        };

        // One place that applies every filter. "skip" leaves one group out, so a facet
        // group is never restricted by its own selection.
        private static IQueryable<Device> FilterDevices(IQueryable<Device> q, DeviceFilter f, string? skip)
        {
            var dep = f.DepartmentIds; var brand = f.BrandIds; var type = f.TypeIds;
            var state = f.States; var comp = f.CompanyIds; var bld = f.BuildingIds;

            if (skip != "department" && dep is { Length: > 0 }) q = q.Where(d => dep.Contains(d.DepartmentId));
            if (skip != "brand" && brand is { Length: > 0 }) q = q.Where(d => brand.Contains(d.BrandId));
            if (skip != "type" && type is { Length: > 0 }) q = q.Where(d => type.Contains(d.DeviceTypeId));
            if (skip != "company" && comp is { Length: > 0 }) q = q.Where(d => d.MaintenanceCompanyId != null && comp.Contains(d.MaintenanceCompanyId.Value));
            if (skip != "building" && bld is { Length: > 0 }) q = q.Where(d => d.BuildingId != null && bld.Contains(d.BuildingId.Value));

            if (skip != "state")
            {
                if (state is { Length: > 0 }) q = q.Where(d => state.Contains((int)d.DeviceState));
                else q = q.Where(d => d.DeviceState != DeviceState.OutOfService);   // out-of-service devices live in مخزن الكهنة
            }

            if (!string.IsNullOrWhiteSpace(f.Search))
            {
                var search = f.Search.ToLower();
                q = q.Where(d =>
                    d.InternalId.ToLower().Contains(search) ||
                    d.Model.ToLower().Contains(search) ||
                    (d.Serial != null && d.Serial.ToLower().Contains(search)) ||
                    d.Brand.Name.ToLower().Contains(search) ||
                    d.DeviceType.NameAr.Contains(search));
            }
            return q;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllDevices([FromQuery] DeviceFilter f, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            var query = _context.Devices.AsQueryable();
            query = await ApplyDepartmentFilter(query);
            query = FilterDevices(query, f, null);

            var totalCount = await query.CountAsync();

            var devices = await query
                .OrderBy(d => d.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(d => new
                {
                    d.Id,
                    d.InternalId,
                    d.Model,
                    d.Serial,
                    d.DeviceState,
                    d.DepartmentId,
                    d.DeviceTypeId,
                    DepartmentName = _context.Departments.Where(x => x.Id == d.DepartmentId).Select(x => x.NameAr).FirstOrDefault(),
                    BrandName = d.Brand.Name,
                    DeviceTypeName = d.DeviceType.NameAr,
                    CompanyName = d.MaintenanceCompany != null ? d.MaintenanceCompany.Name : null
                })
                .ToListAsync();

            return Ok(new { TotalCount = totalCount, Page = page, PageSize = pageSize, Devices = devices });
        }

        // Facet counts: for each filter group, count devices that match ALL OTHER groups' selections.
        // One grouped query per group (6 total), no per-row queries.
        [HttpGet("facets")]
        public async Task<IActionResult> GetFacets([FromQuery] DeviceFilter f)
        {
            var baseQ = await ApplyDepartmentFilter(_context.Devices.AsQueryable());

            async Task<List<FacetItem>> Facet(string group, Expression<Func<Device, int?>> key, int[]? selected,
                Func<List<int>, Task<Dictionary<int, string>>> names)
            {
                var counts = await FilterDevices(baseQ, f, group)
                    .GroupBy(key)
                    .Select(g => new { Key = g.Key, Count = g.Count() })
                    .ToListAsync();

                var dict = counts.Where(c => c.Key != null).ToDictionary(c => c.Key!.Value, c => c.Count);
                foreach (var sel in selected ?? Array.Empty<int>())
                    if (!dict.ContainsKey(sel)) dict[sel] = 0;          // keep a selected option visible

                var labels = await names(dict.Keys.ToList());
                return dict
                    .Select(kv => new FacetItem(kv.Key, labels.GetValueOrDefault(kv.Key) ?? "—", kv.Value))
                    .OrderBy(x => x.Name)
                    .ToList();
            }

            var departments = await Facet("department", d => d.DepartmentId, f.DepartmentIds,
                async ids => await _context.Departments.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr));
            var brands = await Facet("brand", d => d.BrandId, f.BrandIds,
                async ids => await _context.Brands.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name));
            var types = await Facet("type", d => d.DeviceTypeId, f.TypeIds,
                async ids => await _context.DeviceTypes.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr));
            var companies = await Facet("company", d => d.MaintenanceCompanyId, f.CompanyIds,
                async ids => await _context.Companies.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.Name));
            var buildings = await Facet("building", d => d.BuildingId, f.BuildingIds,
                async ids => await _context.Buildings.Where(x => ids.Contains(x.Id)).ToDictionaryAsync(x => x.Id, x => x.NameAr));
            var states = await Facet("state", d => (int?)(int)d.DeviceState, f.States,
                ids => Task.FromResult(StateLabels));

            var total = await FilterDevices(baseQ, f, null).CountAsync();

            return Ok(new { Total = total, Departments = departments, Brands = brands, Types = types, Companies = companies, Buildings = buildings, States = states });
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetDeviceDetails(int id)
        {
            var query = _context.Devices
                .Include(d => d.Brand)
                .Include(d => d.DeviceType)
                .Include(d => d.Building)
                .Include(d => d.Room)
                .Include(d => d.MaintenanceCompany)
                .AsQueryable();

            query = await ApplyDepartmentFilter(query);

            var device = await query.FirstOrDefaultAsync(d => d.Id == id);
            if (device == null) return NotFound("Device not found or access denied.");

            var departmentName = await _context.Departments
                .Where(x => x.Id == device.DepartmentId)
                .Select(x => x.NameAr)
                .FirstOrDefaultAsync();

            var documents = await _context.Documents
                .Include(doc => doc.DocumentType)
                .Where(doc => doc.DeviceId == id)
                .Select(doc => new
                {
                    doc.Id,
                    doc.OriginalFileName,
                    doc.FilePath,
                    DocumentTypeName = doc.DocumentType.NameAr,
                    doc.CreatedAt
                })
                .ToListAsync();

            var events = await _context.MaintenanceEvents
                .Where(e => e.DeviceId == id)
                .OrderByDescending(e => e.Date).ThenByDescending(e => e.Id)
                .Take(30)
                .Select(e => new
                {
                    e.Id,
                    Action = (int)e.Action,
                    e.PartName,
                    e.Date,
                    CompanyName = e.Company != null ? e.Company.Name : null,
                    e.Cost,
                    e.Notes,
                    e.NextDueDate
                })
                .ToListAsync();

            var contracts = await _context.ContractDevices
                .Where(cd => cd.DeviceId == id)
                .Select(cd => new
                {
                    cd.Contract.Id,
                    cd.Contract.Number,
                    CompanyName = cd.Contract.Company.Name,
                    cd.Contract.StartDate,
                    cd.Contract.EndDate
                })
                .ToListAsync();

            var parts = await _context.PartCatalogs
                .Where(p => p.DeviceTypeId == device.DeviceTypeId)
                .OrderBy(p => p.Name)
                .Select(p => p.Name)
                .ToListAsync();

            var today = DateOnly.FromDateTime(DateTime.UtcNow);

            return Ok(new
            {
                Device = new
                {
                    device.Id,
                    device.InternalId,
                    device.Model,
                    device.Serial,
                    device.Notes,
                    device.CustodianName,
                    device.CustodianPhone,
                    device.DeviceState,
                    device.WarrantyStart,
                    device.WarrantyEnd,
                    UnderWarranty = device.WarrantyEnd != null && device.WarrantyEnd >= today,
                    device.DepartmentId,
                    DepartmentName = departmentName,
                    device.DeviceTypeId,
                    BrandName = device.Brand.Name,
                    DeviceTypeName = device.DeviceType.NameAr,
                    BuildingName = device.Building != null ? device.Building.NameAr : null,
                    RoomName = device.Room != null ? device.Room.Name : null,
                    device.MaintenanceCompanyId,
                    CompanyName = device.MaintenanceCompany != null ? device.MaintenanceCompany.Name : null
                },
                Documents = documents,
                Events = events,
                Contracts = contracts,
                Parts = parts
            });
        }

        // The department can't be changed here. Maintenance company, warranty and state can.
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateDevice(int id, [FromBody] UpdateDeviceDto dto)
        {
            var query = _context.Devices.Include(d => d.Brand).Include(d => d.DeviceType).AsQueryable();
            query = await ApplyDepartmentFilter(query);

            var device = await query.FirstOrDefaultAsync(d => d.Id == id);
            if (device == null) return NotFound("Device not found or access denied.");

            if (dto.MaintenanceCompanyId.HasValue &&
                !await _context.Companies.AnyAsync(c => c.Id == dto.MaintenanceCompanyId.Value))
                return BadRequest("Please choose a valid maintenance company.");

            var previousState = device.DeviceState;

            device.Model = dto.Model;
            device.Serial = dto.Serial;
            device.Notes = dto.Notes;
            device.CustodianName = string.IsNullOrWhiteSpace(dto.CustodianName) ? null : dto.CustodianName.Trim();
            device.CustodianPhone = string.IsNullOrWhiteSpace(dto.CustodianPhone) ? null : dto.CustodianPhone.Trim();
            device.DeviceState = dto.DeviceState;
            device.MaintenanceCompanyId = dto.MaintenanceCompanyId;
            device.WarrantyStart = dto.WarrantyStart;
            device.WarrantyEnd = dto.WarrantyEnd;
            device.UpdatedAt = DateTime.UtcNow;

            // A device that goes fully out of service is recorded in مخزن الكهنة (it leaves the main list).
            if (dto.DeviceState == DeviceState.OutOfService && previousState != DeviceState.OutOfService &&
                !await _context.StoreItems.AnyAsync(s => s.SourceDeviceId == device.Id))
            {
                _context.StoreItems.Add(new StoreItem
                {
                    Name = $"{device.DeviceType.NameAr} {device.Brand.Name} {device.Model}".Trim(),
                    Quantity = 1,
                    SourceDeviceId = device.Id,
                    SourceLabel = device.InternalId,
                    CreatedByUsername = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                });
            }

            await _context.SaveChangesAsync();
            return Ok(new { Message = "Device updated successfully." });
        }

        [Authorize(Roles = "Admin")]
        [HttpPut("{id}/department")]
        public async Task<IActionResult> MoveToDepartment(int id, [FromBody] MoveDeviceDto dto)
        {
            var query = _context.Devices.AsQueryable();
            query = await ApplyDepartmentFilter(query);

            var device = await query.FirstOrDefaultAsync(d => d.Id == id);
            if (device == null) return NotFound("Device not found or access denied.");

            if (!await _context.Departments.AnyAsync(d => d.Id == dto.DepartmentId))
                return BadRequest("Please choose a valid department.");

            var allowedDeptIds = await GetAllowedDepartmentIdsAsync();
            if (allowedDeptIds != null && !allowedDeptIds.Contains(dto.DepartmentId))
                return StatusCode(403, "You are not allowed to move devices to this department.");

            device.DepartmentId = dto.DepartmentId;
            device.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return Ok(new { Message = "Device moved successfully.", device.DepartmentId });
        }

        [HttpPost]
        public async Task<IActionResult> CreateDevice([FromBody] CreateDeviceDto dto)
        {
            var allowedDeptIds = await GetAllowedDepartmentIdsAsync();
            int deptId;

            if (dto.DepartmentId.HasValue)
            {
                deptId = dto.DepartmentId.Value;

                if (!await _context.Departments.AnyAsync(d => d.Id == deptId))
                    return BadRequest("Please choose a valid department.");

                if (allowedDeptIds != null && !allowedDeptIds.Contains(deptId))
                    return StatusCode(403, "You are not allowed to add devices to this department.");
            }
            else
            {
                if (allowedDeptIds == null)
                    return BadRequest("Please choose a department.");

                if (allowedDeptIds.Count == 0)
                    return BadRequest("You are not assigned to any department.");

                if (allowedDeptIds.Count > 1)
                    return BadRequest("Please choose a department.");

                deptId = allowedDeptIds[0];
            }

            if (dto.MaintenanceCompanyId.HasValue &&
                !await _context.Companies.AnyAsync(c => c.Id == dto.MaintenanceCompanyId.Value))
                return BadRequest("Please choose a valid maintenance company.");

            var lastDevice = await _context.Devices.OrderByDescending(d => d.Id).FirstOrDefaultAsync();
            int nextId = lastDevice != null ? lastDevice.Id + 1 : 1;
            string newInternalId = $"MEQ-{nextId:D4}";

            var brand = await _context.Brands.FirstOrDefaultAsync(b => b.Name == dto.BrandName.ToUpper());
            if (brand == null)
            {
                brand = new Brand { Name = dto.BrandName.ToUpper() };
                _context.Brands.Add(brand);
                await _context.SaveChangesAsync();
            }

            var deviceType = await _context.DeviceTypes.FirstOrDefaultAsync(t => t.NameAr == dto.DeviceTypeName);
            if (deviceType == null)
            {
                int nextTypeNumber = await _context.DeviceTypes.CountAsync() + 1;
                string typeCode = $"T{nextTypeNumber:D3}";
                while (await _context.DeviceTypes.AnyAsync(t => t.Code == typeCode))
                {
                    nextTypeNumber++;
                    typeCode = $"T{nextTypeNumber:D3}";
                }

                deviceType = new DeviceType { NameAr = dto.DeviceTypeName, Code = typeCode };
                _context.DeviceTypes.Add(deviceType);
                await _context.SaveChangesAsync();
            }

            var device = new Device
            {
                InternalId = newInternalId,
                DepartmentId = deptId,
                DeviceTypeId = deviceType.Id,
                BrandId = brand.Id,
                Model = string.IsNullOrEmpty(dto.Model) ? "UNKNOWN" : dto.Model.ToUpper(),
                Serial = dto.Serial,
                Notes = dto.Notes,
                CustodianName = string.IsNullOrWhiteSpace(dto.CustodianName) ? null : dto.CustodianName.Trim(),
                CustodianPhone = string.IsNullOrWhiteSpace(dto.CustodianPhone) ? null : dto.CustodianPhone.Trim(),
                DeviceState = dto.DeviceState,
                HasMaintenanceContract = dto.HasMaintenanceContract,
                MaintenanceCompanyId = dto.MaintenanceCompanyId,
                WarrantyStart = dto.WarrantyStart,
                WarrantyEnd = dto.WarrantyEnd
            };

            _context.Devices.Add(device);
            await _context.SaveChangesAsync();

            return Ok(new { Message = "Device added successfully", InternalId = newInternalId, DepartmentId = deptId });
        }

        [HttpGet("stats")]
        public async Task<IActionResult> GetDashboardStats()
        {
            var query = _context.Devices.Where(d => d.DeviceState != DeviceState.OutOfService);
            query = await ApplyDepartmentFilter(query);

            var totalDevices = await query.CountAsync();

            var allowedDeviceIds = await query.Select(d => d.Id).ToListAsync();
            var devicesWithDocs = await _context.Documents
                .Where(d => d.DeviceId != null && allowedDeviceIds.Contains(d.DeviceId.Value))
                .Select(d => d.DeviceId)
                .Distinct()
                .CountAsync();

            var devicesMissingDocs = totalDevices - devicesWithDocs;

            var inService = await query.CountAsync(d => d.DeviceState == DeviceState.InService);
            var faulty = await query.CountAsync(d => d.DeviceState == DeviceState.Faulty);
            var underAssessment = await query.CountAsync(d => d.DeviceState == DeviceState.UnderAssessment);
            var outForMaintenance = await query.CountAsync(d => d.DeviceState == DeviceState.OutForMaintenance);

            return Ok(new
            {
                TotalDevices = totalDevices,
                DevicesWithDocs = devicesWithDocs,
                DevicesMissingDocs = devicesMissingDocs,
                InService = inService,
                Faulty = faulty,
                UnderAssessment = underAssessment,
                OutForMaintenance = outForMaintenance
            });
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteDevice(int id)
        {
            var query = _context.Devices.AsQueryable();
            query = await ApplyDepartmentFilter(query);

            var device = await query.FirstOrDefaultAsync(d => d.Id == id);
            if (device == null) return NotFound("Device not found or access denied.");

            var documents = await _context.Documents.Where(doc => doc.DeviceId == id).ToListAsync();
            _context.Documents.RemoveRange(documents);

            _context.Devices.Remove(device);
            await _context.SaveChangesAsync();

            return Ok(new { Message = "Device deleted successfully." });
        }

        [HttpPost("export")]
        public async Task<IActionResult> ExportDevices([FromBody] ExportRequestDto request)
        {
            var query = _context.Devices
                .Include(d => d.Brand)
                .Include(d => d.DeviceType)
                .Include(d => d.Department)
                .Include(d => d.MaintenanceCompany)
                .AsQueryable();

            query = await ApplyDepartmentFilter(query);

            query = FilterDevices(query, request, null);

            var devices = await query.OrderBy(d => d.Id).ToListAsync();

            using var workbook = new ClosedXML.Excel.XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Devices");

            int col = 1;
            if (request.Columns.Contains("ID")) worksheet.Cell(1, col++).Value = "ID";
            if (request.Columns.Contains("Type")) worksheet.Cell(1, col++).Value = "الجهاز (Type)";
            if (request.Columns.Contains("Brand")) worksheet.Cell(1, col++).Value = "الماركة (Brand)";
            if (request.Columns.Contains("Model")) worksheet.Cell(1, col++).Value = "الموديل (Model)";
            if (request.Columns.Contains("Serial")) worksheet.Cell(1, col++).Value = "رقم مسلسل (Serial)";
            if (request.Columns.Contains("Department")) worksheet.Cell(1, col++).Value = "القسم (Department)";
            if (request.Columns.Contains("State")) worksheet.Cell(1, col++).Value = "الحالة (State)";
            if (request.Columns.Contains("Company")) worksheet.Cell(1, col++).Value = "الشركة (Company)";
            if (request.Columns.Contains("Notes")) worksheet.Cell(1, col++).Value = "ملاحظات (Notes)";
            if (request.Columns.Contains("Custodian")) worksheet.Cell(1, col++).Value = "صاحب/ة العهدة (Custodian)";
            if (request.Columns.Contains("Phone")) worksheet.Cell(1, col++).Value = "رقم التواصل (Contact)";

            int row = 2;
            foreach (var d in devices)
            {
                col = 1;
                if (request.Columns.Contains("ID")) worksheet.Cell(row, col++).Value = d.InternalId;
                if (request.Columns.Contains("Type")) worksheet.Cell(row, col++).Value = d.DeviceType.NameAr;
                if (request.Columns.Contains("Brand")) worksheet.Cell(row, col++).Value = d.Brand.Name;
                if (request.Columns.Contains("Model")) worksheet.Cell(row, col++).Value = d.Model;
                if (request.Columns.Contains("Serial")) worksheet.Cell(row, col++).Value = d.Serial;
                if (request.Columns.Contains("Department")) worksheet.Cell(row, col++).Value = d.Department.NameAr;
                if (request.Columns.Contains("State")) worksheet.Cell(row, col++).Value = d.DeviceState.ToString();
                if (request.Columns.Contains("Company")) worksheet.Cell(row, col++).Value = d.MaintenanceCompany?.Name ?? "";
                if (request.Columns.Contains("Notes")) worksheet.Cell(row, col++).Value = d.Notes;
                if (request.Columns.Contains("Custodian")) worksheet.Cell(row, col++).Value = d.CustodianName ?? "";
                if (request.Columns.Contains("Phone")) worksheet.Cell(row, col++).Value = d.CustodianPhone ?? "";
                row++;
            }

            worksheet.Row(1).Style.Font.Bold = true;
            worksheet.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            var content = stream.ToArray();

            return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Devices_Export.xlsx");
        }
    }

    public class CreateDeviceDto
    {
        public int? DepartmentId { get; set; }
        public string DeviceTypeName { get; set; } = string.Empty;
        public string BrandName { get; set; } = string.Empty;
        public string? Model { get; set; }
        public string? Serial { get; set; }
        public string? Notes { get; set; }
        public string? CustodianName { get; set; }
        public string? CustodianPhone { get; set; }
        public DeviceState DeviceState { get; set; }
        public bool HasMaintenanceContract { get; set; }
        public int? MaintenanceCompanyId { get; set; }
        public DateOnly? WarrantyStart { get; set; }
        public DateOnly? WarrantyEnd { get; set; }
    }

    public class UpdateDeviceDto
    {
        public string Model { get; set; } = string.Empty;
        public string? Serial { get; set; }
        public string? Notes { get; set; }
        public string? CustodianName { get; set; }
        public string? CustodianPhone { get; set; }
        public DeviceState DeviceState { get; set; }
        public int? MaintenanceCompanyId { get; set; }
        public DateOnly? WarrantyStart { get; set; }
        public DateOnly? WarrantyEnd { get; set; }
    }

    public class MoveDeviceDto
    {
        public int DepartmentId { get; set; }
    }

    public class DeviceFilter
    {
        public string? Search { get; set; }
        public int[]? DepartmentIds { get; set; }
        public int[]? BrandIds { get; set; }
        public int[]? TypeIds { get; set; }
        public int[]? States { get; set; }
        public int[]? CompanyIds { get; set; }
        public int[]? BuildingIds { get; set; }
    }

    public class ExportRequestDto : DeviceFilter
    {
        public List<string> Columns { get; set; } = new();
    }

    public record FacetItem(int Id, string Name, int Count);
}
