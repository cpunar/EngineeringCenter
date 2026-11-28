using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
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
        private async Task<List<int>?> GetAllowedDepartmentIdsAsync()
        {
            if (User.IsInRole("Admin")) return null;

            var username = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(username)) return new List<int>();

            var user = await _context.Users
                .Include(u => u.UserDepartments)
                .FirstOrDefaultAsync(u => u.Username == username);

            if (user == null) return new List<int>();

            return user.UserDepartments.Select(ud => ud.DepartmentId).ToList();
        }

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

        [HttpGet]
        public async Task<IActionResult> GetAllDevices(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? search = null,
            [FromQuery] int? departmentId = null,
            [FromQuery] int? brandId = null,
            [FromQuery] int? deviceTypeId = null,
            [FromQuery] int? deviceState = null)
        {
            var query = _context.Devices
                .Include(d => d.Brand)
                .Include(d => d.DeviceType)
                .AsQueryable();

            // Apply Department Security
            query = await ApplyDepartmentFilter(query);

            // Apply Advanced Filters
            if (departmentId.HasValue)
                query = query.Where(d => d.DepartmentId == departmentId.Value);

            if (brandId.HasValue)
                query = query.Where(d => d.BrandId == brandId.Value);

            if (deviceTypeId.HasValue)
                query = query.Where(d => d.DeviceTypeId == deviceTypeId.Value);

            if (deviceState.HasValue)
                query = query.Where(d => (int)d.DeviceState == deviceState.Value);

            // Apply Search
            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.ToLower();
                query = query.Where(d =>
                    d.InternalId.ToLower().Contains(search) ||
                    d.Model.ToLower().Contains(search) ||
                    (d.Serial != null && d.Serial.ToLower().Contains(search)) ||
                    d.Brand.Name.ToLower().Contains(search) ||
                    d.DeviceType.NameAr.Contains(search)
                );
            }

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
                    DepartmentName = _context.Departments
                        .Where(x => x.Id == d.DepartmentId)
                        .Select(x => x.NameAr)
                        .FirstOrDefault(),
                    BrandName = d.Brand.Name,
                    DeviceTypeName = d.DeviceType.NameAr
                })
                .ToListAsync();

            return Ok(new
            {
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                Devices = devices
            });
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
                    device.HasMaintenanceContract,
                    device.WarrantyEnd,
                    device.DepartmentId,
                    DepartmentName = departmentName,
                    BrandName = device.Brand.Name,
                    DeviceTypeName = device.DeviceType.NameAr,
                    BuildingName = device.Building != null ? device.Building.NameAr : null,
                    RoomName = device.Room != null ? device.Room.Name : null,
                    CompanyName = device.MaintenanceCompany != null ? device.MaintenanceCompany.Name : null
                },
                Documents = documents
            });
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateDevice(int id, [FromBody] UpdateDeviceDto dto)
        {
            var query = _context.Devices.AsQueryable();
            query = await ApplyDepartmentFilter(query);

            var device = await query.FirstOrDefaultAsync(d => d.Id == id);
            if (device == null) return NotFound("Device not found or access denied.");

            device.Model = dto.Model;
            device.Serial = dto.Serial;
            device.Notes = dto.Notes;
            device.CustodianName = string.IsNullOrWhiteSpace(dto.CustodianName) ? null : dto.CustodianName.Trim();
            device.CustodianPhone = string.IsNullOrWhiteSpace(dto.CustodianPhone) ? null : dto.CustodianPhone.Trim();
            device.DeviceState = dto.DeviceState;
            device.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return Ok(new { Message = "Device updated successfully." });
        }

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
                MaintenanceCompanyId = dto.MaintenanceCompanyId
            };

            _context.Devices.Add(device);
            await _context.SaveChangesAsync();

            return Ok(new { Message = "Device added successfully", InternalId = newInternalId, DepartmentId = deptId });
        }

        [HttpGet("stats")]
        public async Task<IActionResult> GetDashboardStats()
        {
            var query = _context.Devices.AsQueryable();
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

            // Apply Filters
            if (request.DepartmentId.HasValue)
                query = query.Where(d => d.DepartmentId == request.DepartmentId.Value);

            if (request.BrandId.HasValue)
                query = query.Where(d => d.BrandId == request.BrandId.Value);

            if (request.DeviceTypeId.HasValue)
                query = query.Where(d => d.DeviceTypeId == request.DeviceTypeId.Value);

            if (request.DeviceState.HasValue)
                query = query.Where(d => (int)d.DeviceState == request.DeviceState.Value);

            // Apply Search
            if (!string.IsNullOrWhiteSpace(request.Search))
            {
                var search = request.Search.ToLower();
                query = query.Where(d =>
                    d.InternalId.ToLower().Contains(search) ||
                    d.Model.ToLower().Contains(search) ||
                    (d.Serial != null && d.Serial.ToLower().Contains(search)) ||
                    d.Brand.Name.ToLower().Contains(search) ||
                    d.DeviceType.NameAr.Contains(search)
                );
            }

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
    }

    public class UpdateDeviceDto
    {
        public string Model { get; set; } = string.Empty;
        public string? Serial { get; set; }
        public string? Notes { get; set; }
        public string? CustodianName { get; set; }
        public string? CustodianPhone { get; set; }
        public DeviceState DeviceState { get; set; }
    }

    public class MoveDeviceDto
    {
        public int DepartmentId { get; set; }
    }

    public class ExportRequestDto
    {
        public string? Search { get; set; }
        public int? DepartmentId { get; set; }
        public int? BrandId { get; set; }
        public int? DeviceTypeId { get; set; }
        public int? DeviceState { get; set; }
        public List<string> Columns { get; set; } = new();
    }
}