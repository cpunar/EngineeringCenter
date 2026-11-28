using EngineeringCenter.Application.Entities;
using EngineeringCenter.Application.Enums;
using EngineeringCenter.Infrastructure.Persistence;
using ExcelDataReader;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Api.Controllers
{
    [Authorize(Roles = "Admin")]
    [ApiController]
    [Route("api/[controller]")]
    public class ImportController : ControllerBase
    {
        private readonly AppDbContext _context;

        public ImportController(AppDbContext context)
        {
            _context = context;
        }

        [HttpPost("excel")]
        public async Task<IActionResult> ImportExcel(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest("No file uploaded.");

            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

            using var stream = file.OpenReadStream();
            using var reader = ExcelReaderFactory.CreateReader(stream);
            var result = reader.AsDataSet(new ExcelDataSetConfiguration()
            {
                ConfigureDataTable = (_) => new ExcelDataTableConfiguration() { UseHeaderRow = true }
            });

            var table = result.Tables[0];
            int importedCount = 0;
            int skippedCount = 0;

            var devicesToAdd = new List<Device>();

            // Optional columns: the sheet may or may not contain them.
            string? Optional(DataRow r, params string[] names)
            {
                foreach (var n in names)
                    if (table.Columns.Contains(n))
                    {
                        var v = r[n]?.ToString()?.Trim();
                        return string.IsNullOrEmpty(v) ? null : v;
                    }
                return null;
            }

            foreach (DataRow row in table.Rows)
            {
                string deviceTypeName = row["الجهاز"]?.ToString()?.Trim();
                string deptName = row["القسم"]?.ToString()?.Trim(); // Read the department column
                string brandName = row["الماركة"]?.ToString()?.Trim();
                string modelName = row["الموديل"]?.ToString()?.Trim();
                string serial = row["رقم مسلسل"]?.ToString()?.Trim();
                string notes = row["ملاحظات"]?.ToString()?.Trim();
                string technicalState = row["الحالة الفنية"]?.ToString()?.Trim();
                string? custodianName = Optional(row, "صاحب/ة العهدة", "صاحب العهدة", "صاحبة العهدة");
                string? custodianPhone = Optional(row, "رقم التواصل");

                if (string.IsNullOrEmpty(deviceTypeName))
                {
                    skippedCount++;
                    continue;
                }

                // 1. Handle Department (Auto-create if missing)
                if (string.IsNullOrEmpty(deptName)) deptName = "غير محدد";

                var department = await _context.Departments.FirstOrDefaultAsync(d => d.NameAr == deptName);
                if (department == null)
                {
                    // Sequential ASCII code (D001, D002, ...) instead of Arabic characters
                    int nextNumber = await _context.Departments.CountAsync() + 1;
                    string code = $"D{nextNumber:D3}";

                    // Guarantee uniqueness even if rows were deleted
                    while (await _context.Departments.AnyAsync(d => d.Code == code))
                    {
                        nextNumber++;
                        code = $"D{nextNumber:D3}";
                    }

                    department = new Department { NameAr = deptName, Code = code };
                    _context.Departments.Add(department);
                    await _context.SaveChangesAsync();
                }

                // 2. Auto-create Device Type
                var deviceType = await _context.DeviceTypes.FirstOrDefaultAsync(t => t.NameAr == deviceTypeName);
                if (deviceType == null)
                {
                    int nextTypeNumber = await _context.DeviceTypes.CountAsync() + 1;
                    string typeCode = $"T{nextTypeNumber:D3}";

                    while (await _context.DeviceTypes.AnyAsync(t => t.Code == typeCode))
                    {
                        nextTypeNumber++;
                        typeCode = $"T{nextTypeNumber:D3}";
                    }

                    deviceType = new DeviceType { NameAr = deviceTypeName, Code = typeCode };
                    _context.DeviceTypes.Add(deviceType);
                    await _context.SaveChangesAsync();
                }

                // 3. Auto-create Brand
                if (string.IsNullOrEmpty(brandName)) brandName = "غير معروف";
                brandName = brandName.ToUpper();

                var brand = await _context.Brands.FirstOrDefaultAsync(b => b.Name == brandName);
                if (brand == null)
                {
                    brand = new Brand { Name = brandName };
                    _context.Brands.Add(brand);
                    await _context.SaveChangesAsync();
                }

                // 4. Auto-create Company
                string companyName = row["الشركة"]?.ToString()?.Trim();
                int? maintenanceCompanyId = null;
                if (!string.IsNullOrEmpty(companyName))
                {
                    var company = await _context.Companies.FirstOrDefaultAsync(c => c.Name == companyName);
                    if (company == null)
                    {
                        company = new Company { Name = companyName };
                        _context.Companies.Add(company);
                        await _context.SaveChangesAsync();
                    }
                    maintenanceCompanyId = company.Id;
                }

                // 5. Handle Device State
                var deviceState = DeviceState.InService;
                if (technicalState == "خارج الخدمة" || technicalState == "تحت الإخراج") deviceState = DeviceState.OutOfService;
                else if (technicalState == "تحت الصيانة") deviceState = DeviceState.OutForMaintenance;
                else if (technicalState == "عطلان") deviceState = DeviceState.Faulty;

                DateTime? warrantyEnd = DateTime.TryParse(row["تاريخ انتهاء الضمان"]?.ToString(), out DateTime wDate) ? wDate : null;

                string contractText = row["عقد الصيانه"]?.ToString()?.Trim();
                bool hasContract = !string.IsNullOrEmpty(contractText) && (contractText == "نعم" || contractText.ToLower() == "yes");

                DateTime? contractStart = DateTime.TryParse(row["تاريخ بدء عقد الصيانة"]?.ToString(), out DateTime csDate) ? csDate : null;
                DateTime? contractEnd = DateTime.TryParse(row["تاريخ انتهاء عقد الصيانة"]?.ToString(), out DateTime ceDate) ? ceDate : null;

                // 5.5 DUPLICATE CHECK
                bool isDuplicate = false;

                if (!string.IsNullOrEmpty(serial))
                {
                    // If it has a serial number, check if that serial already exists in the database
                    isDuplicate = await _context.Devices.AnyAsync(d => d.Serial == serial);
                }
                else
                {
                    // If no serial, check if the exact same Model and Brand already exist in this department
                    isDuplicate = await _context.Devices.AnyAsync(d =>
                        d.Model == (string.IsNullOrEmpty(modelName) ? "UNKNOWN" : modelName.ToUpper()) &&
                        d.BrandId == brand.Id &&
                        d.DepartmentId == department.Id);
                }

                if (isDuplicate)
                {
                    skippedCount++;
                    continue; // Skip this row and move to the next one
                }

                // 6. Generate Internal ID (e.g., D001-0001)
                // We get the count of devices in this department + 1
                var deptDeviceCount = await _context.Devices.CountAsync(d => d.DepartmentId == department.Id) + devicesToAdd.Count(d => d.DepartmentId == department.Id) + 1;
                string newInternalId = $"{department.Code}-{deptDeviceCount:D4}";

                // 7. Create the Device
                var device = new Device
                {
                    InternalId = newInternalId,
                    DepartmentId = department.Id, // Assign the correct department
                    DeviceTypeId = deviceType.Id,
                    BrandId = brand.Id,
                    Model = string.IsNullOrEmpty(modelName) ? "UNKNOWN" : modelName.ToUpper(),
                    Serial = serial,
                    Notes = notes,
                    CustodianName = custodianName,
                    CustodianPhone = custodianPhone,
                    MaintenanceCompanyId = maintenanceCompanyId,
                    HasMaintenanceContract = hasContract,
                    ContractStart = contractStart.HasValue ? DateOnly.FromDateTime(contractStart.Value) : null,
                    ContractEnd = contractEnd.HasValue ? DateOnly.FromDateTime(contractEnd.Value) : null,
                    WarrantyEnd = warrantyEnd.HasValue ? DateOnly.FromDateTime(warrantyEnd.Value) : null,
                    DeviceState = deviceState
                };

                devicesToAdd.Add(device);
                importedCount++;

                // Save in batches of 100
                if (devicesToAdd.Count >= 100)
                {
                    _context.Devices.AddRange(devicesToAdd);
                    await _context.SaveChangesAsync();
                    _context.ChangeTracker.Clear();
                    devicesToAdd.Clear();
                }
            }

            if (devicesToAdd.Count > 0)
            {
                _context.Devices.AddRange(devicesToAdd);
                await _context.SaveChangesAsync();
            }

            return Ok(new { Message = $"Successfully imported {importedCount} devices. Skipped {skippedCount} empty or duplicate rows." });
        }
    }
}