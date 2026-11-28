using EngineeringCenter.Application.Entities;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System;
using System.Linq;
using System.Threading.Tasks;

namespace EngineeringCenter.Api.Controllers
{
    // Reading the lists (GET) is open to any logged-in user because the filters and forms need them.
    // Adding, editing and deleting is Admin-only.
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class LookupsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public LookupsController(AppDbContext context)
        {
            _context = context;
        }

        // --- DEPARTMENTS ---
        [HttpGet("departments")]
        public async Task<IActionResult> GetDepartments()
        {
            return Ok(await _context.Departments.ToListAsync());
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("departments")]
        public async Task<IActionResult> AddDepartment([FromBody] LookupDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name)) return BadRequest("Name is required.");
            var name = dto.Name.Trim();

            var exists = await _context.Departments.AnyAsync(d => d.NameAr == name);
            if (exists) return BadRequest("Department already exists.");

            // Short sequential ASCII code (D001, D002, ...) - same scheme as the Excel import
            int nextNumber = await _context.Departments.CountAsync() + 1;
            string code = $"D{nextNumber:D3}";
            while (await _context.Departments.AnyAsync(d => d.Code == code))
            {
                nextNumber++;
                code = $"D{nextNumber:D3}";
            }

            var dept = new Department { NameAr = name, Code = code };
            _context.Departments.Add(dept);
            await _context.SaveChangesAsync();
            return Ok(dept);
        }

        // --- DEVICE TYPES ---
        [HttpGet("types")]
        public async Task<IActionResult> GetTypes()
        {
            return Ok(await _context.DeviceTypes.ToListAsync());
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("types")]
        public async Task<IActionResult> AddType([FromBody] LookupDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name)) return BadRequest("Name is required.");
            var name = dto.Name.Trim();

            var exists = await _context.DeviceTypes.AnyAsync(t => t.NameAr == name);
            if (exists) return BadRequest("Type already exists.");

            // Short sequential ASCII code (T001, T002, ...)
            int nextNumber = await _context.DeviceTypes.CountAsync() + 1;
            string code = $"T{nextNumber:D3}";
            while (await _context.DeviceTypes.AnyAsync(t => t.Code == code))
            {
                nextNumber++;
                code = $"T{nextNumber:D3}";
            }

            var type = new DeviceType { NameAr = name, Code = code };
            _context.DeviceTypes.Add(type);
            await _context.SaveChangesAsync();
            return Ok(type);
        }

        // --- BRANDS ---
        [HttpGet("brands")]
        public async Task<IActionResult> GetBrands()
        {
            return Ok(await _context.Brands.ToListAsync());
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("brands")]
        public async Task<IActionResult> AddBrand([FromBody] LookupDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name)) return BadRequest("Name is required.");
            var name = dto.Name.Trim().ToUpper();

            var exists = await _context.Brands.AnyAsync(b => b.Name == name);
            if (exists) return BadRequest("Brand already exists.");

            var brand = new Brand { Name = name };
            _context.Brands.Add(brand);
            await _context.SaveChangesAsync();
            return Ok(brand);
        }

        // --- COMPANIES ---
        [HttpGet("companies")]
        public async Task<IActionResult> GetCompanies()
        {
            return Ok(await _context.Companies.ToListAsync());
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("companies")]
        public async Task<IActionResult> AddCompany([FromBody] LookupDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name)) return BadRequest("Name is required.");
            var name = dto.Name.Trim();

            var exists = await _context.Companies.AnyAsync(c => c.Name == name);
            if (exists) return BadRequest("Company already exists.");

            var company = new Company { Name = name };
            _context.Companies.Add(company);
            await _context.SaveChangesAsync();
            return Ok(company);
        }

        // --- DELETE & EDIT ENDPOINTS ---

        [Authorize(Roles = "Admin")]
        [HttpDelete("companies/{id}")]
        public async Task<IActionResult> DeleteCompany(int id)
        {
            // Safety check: Don't delete if devices are using this company
            var isUsed = await _context.Devices.AnyAsync(d => d.MaintenanceCompanyId == id);
            if (isUsed) return BadRequest("لا يمكن حذف الشركة لأنها مرتبطة بأجهزة (Cannot delete, company is assigned to devices).");

            var company = await _context.Companies.FirstOrDefaultAsync(e => e.Id == id);
            if (company == null) return NotFound();

            _context.Companies.Remove(company);
            await _context.SaveChangesAsync();
            return Ok();
        }

        [Authorize(Roles = "Admin")]
        [HttpDelete("types/{id}")]
        public async Task<IActionResult> DeleteType(int id)
        {
            var isUsed = await _context.Devices.AnyAsync(d => d.DeviceTypeId == id);
            if (isUsed) return BadRequest("لا يمكن حذف النوع لأنه مرتبط بأجهزة (Cannot delete, type is assigned to devices).");

            var type = await _context.DeviceTypes.FirstOrDefaultAsync(e => e.Id == id);
            if (type == null) return NotFound();

            _context.DeviceTypes.Remove(type);
            await _context.SaveChangesAsync();
            return Ok();
        }

        [Authorize(Roles = "Admin")]
        [HttpDelete("brands/{id}")]
        public async Task<IActionResult> DeleteBrand(int id)
        {
            var isUsed = await _context.Devices.AnyAsync(d => d.BrandId == id);
            if (isUsed) return BadRequest("لا يمكن حذف الماركة لأنها مرتبطة بأجهزة (Cannot delete, brand is assigned to devices).");

            var brand = await _context.Brands.FirstOrDefaultAsync(e => e.Id == id);
            if (brand == null) return NotFound();

            _context.Brands.Remove(brand);
            await _context.SaveChangesAsync();
            return Ok();
        }

        [Authorize(Roles = "Admin")]
        [HttpPut("{type}/{id}")]
        public async Task<IActionResult> EditLookup(string type, int id, [FromBody] LookupDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name)) return BadRequest("Name is required.");
            var name = dto.Name.Trim();

            if (type == "companies")
            {
                var company = await _context.Companies.FirstOrDefaultAsync(e => e.Id == id);
                if (company == null) return NotFound();
                company.Name = name;
            }
            else if (type == "types")
            {
                var dType = await _context.DeviceTypes.FirstOrDefaultAsync(e => e.Id == id);
                if (dType == null) return NotFound();
                dType.NameAr = name;
            }
            else if (type == "brands")
            {
                var brand = await _context.Brands.FirstOrDefaultAsync(e => e.Id == id);
                if (brand == null) return NotFound();
                brand.Name = name.ToUpper();
            }
            else if (type == "departments")
            {
                var dept = await _context.Departments.FirstOrDefaultAsync(e => e.Id == id);
                if (dept == null) return NotFound();
                if (await _context.Departments.AnyAsync(d => d.NameAr == name && d.Id != id))
                    return BadRequest("Another department already has this name.");
                dept.NameAr = name;   // the Code is never changed
            }
            else
            {
                // Before, an unknown type silently returned Ok without changing anything
                return BadRequest("Unknown lookup type.");
            }

            await _context.SaveChangesAsync();
            return Ok();
        }
    }

    public class LookupDto
    {
        public string Name { get; set; } = string.Empty;
    }
}