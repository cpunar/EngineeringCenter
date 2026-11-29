using EngineeringCenter.Application.Entities;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace EngineeringCenter.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class CompaniesController : ControllerBase
    {
        private readonly AppDbContext _context;

        public CompaniesController(AppDbContext context)
        {
            _context = context;
        }

        // Department ids the logged-in user may see. null = Admin (all departments).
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

        [HttpGet]
        public async Task<IActionResult> GetCompanies()
        {
            var companies = await _context.Companies
                .OrderBy(c => c.Name)
                .Select(c => new { c.Id, c.Name, c.ContactInfo, c.Notes })
                .ToListAsync();

            return Ok(companies);
        }

        // GET api/companies/5  -> feeds the company details page
        [HttpGet("{id}")]
        public async Task<IActionResult> GetCompanyDetails(int id)
        {
            var company = await _context.Companies
                .Where(c => c.Id == id)
                .Select(c => new { c.Id, c.Name, c.ContactInfo })
                .FirstOrDefaultAsync();

            if (company == null) return NotFound("Company not found.");

            // Same department security as the devices list
            var allowedDeptIds = await GetAllowedDepartmentIdsAsync();
            var devices = _context.Devices.AsQueryable();
            if (allowedDeptIds != null)
                devices = devices.Where(d => allowedDeptIds.Contains(d.DepartmentId));

            // Devices this company maintains under a maintenance contract
            var maintainedDevices = await devices
                .Where(d => d.MaintenanceCompanyId == id)
                .OrderBy(d => d.InternalId)
                .Select(d => new
                {
                    d.Id,
                    d.InternalId,
                    DeviceName = d.DeviceType.NameAr + " " + d.Brand.Name + " " + d.Model
                })
                .ToListAsync();

            // Devices made by this company: matched by brand name (brands are stored in upper case)
            var brandName = company.Name.ToUpper();
            var originDevices = await devices
                .Where(d => d.Brand.Name == brandName)
                .OrderBy(d => d.InternalId)
                .Select(d => new
                {
                    d.Id,
                    d.InternalId,
                    DeviceName = d.DeviceType.NameAr + " " + d.Brand.Name + " " + d.Model
                })
                .ToListAsync();

            return Ok(new
            {
                Company = company,
                MaintainedDevices = maintainedDevices,
                OriginDevices = originDevices
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        public async Task<IActionResult> AddCompany([FromBody] CompanyDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest("Company name is required.");

            // Check if it already exists
            var exists = await _context.Companies.AnyAsync(c => c.Name.ToLower() == dto.Name.ToLower());
            if (exists) return BadRequest("Company already exists.");

            var company = new Company
            {
                Name = dto.Name.Trim(),
                ContactInfo = dto.ContactInfo,
                Notes = dto.Notes,
                IsActive = true
            };

            _context.Companies.Add(company);
            await _context.SaveChangesAsync();

            return Ok(new { Message = "Company added successfully", Id = company.Id });
        }

        // Edit name, contact info and notes (Admin only)
        [Authorize(Roles = "Admin")]
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateCompany(int id, [FromBody] CompanyDto dto)
        {
            var company = await _context.Companies.FirstOrDefaultAsync(c => c.Id == id);
            if (company == null) return NotFound("Company not found.");

            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest("Company name is required.");

            var name = dto.Name.Trim();
            if (await _context.Companies.AnyAsync(c => c.Id != id && c.Name.ToLower() == name.ToLower()))
                return BadRequest("Company already exists.");

            if (dto.ContactInfo != null && dto.ContactInfo.Length > 500)
                return BadRequest("Contact info is too long (max 500 characters).");

            company.Name = name;
            company.ContactInfo = string.IsNullOrWhiteSpace(dto.ContactInfo) ? null : dto.ContactInfo.Trim();
            company.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim();

            await _context.SaveChangesAsync();
            return Ok(new { Message = "Company updated successfully" });
        }
    }

    public class CompanyDto
    {
        public string Name { get; set; } = string.Empty;
        public string? ContactInfo { get; set; }
        public string? Notes { get; set; }
    }
}