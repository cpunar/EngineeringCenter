using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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

        [HttpGet]
        public async Task<IActionResult> GetCompanies()
        {
            var companies = await _context.Companies
                .OrderBy(c => c.Name)
                .Select(c => new
                {
                    c.Id,
                    c.Name,
                    c.ContactInfo,
                    c.Notes,
                    c.IsManufacturer,
                    c.IsMaintenance,
                    Contacts = c.Contacts.OrderBy(x => x.Name).Select(x => new { x.Id, x.Name, x.Role, x.Phone, x.Email }).ToList()
                })
                .ToListAsync();

            return Ok(companies);
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> GetCompanyDetails(int id)
        {
            var company = await _context.Companies
                .Where(c => c.Id == id)
                .Select(c => new
                {
                    c.Id,
                    c.Name,
                    c.ContactInfo,
                    c.Notes,
                    c.IsManufacturer,
                    c.IsMaintenance,
                    Contacts = c.Contacts.OrderBy(x => x.Name).Select(x => new { x.Id, x.Name, x.Role, x.Phone, x.Email }).ToList()
                })
                .FirstOrDefaultAsync();

            if (company == null) return NotFound("Company not found.");

            var allowedDeptIds = await Access.AllowedDepartmentIdsAsync(_context, User);
            var devices = _context.Devices.AsQueryable();
            if (allowedDeptIds != null)
                devices = devices.Where(d => allowedDeptIds.Contains(d.DepartmentId));

            var maintainedDevices = await devices
                .Where(d => d.MaintenanceCompanyId == id)
                .OrderBy(d => d.InternalId)
                .Select(d => new { d.Id, d.InternalId, DeviceName = d.DeviceType.NameAr + " " + d.Brand.Name + " " + d.Model })
                .ToListAsync();

            var brandName = company.Name.ToUpper();
            var originDevices = await devices
                .Where(d => d.Brand.CompanyId == id || d.Brand.Name == brandName)
                .OrderBy(d => d.InternalId)
                .Select(d => new { d.Id, d.InternalId, DeviceName = d.DeviceType.NameAr + " " + d.Brand.Name + " " + d.Model })
                .ToListAsync();

            // Contracts are visible to admins and to users with the overview permission.
            object contracts = Array.Empty<object>();
            if (Access.Has(User, Access.Overview))
            {
                contracts = await _context.Contracts
                    .Where(c => c.CompanyId == id)
                    .OrderByDescending(c => c.EndDate)
                    .Select(c => new { c.Id, c.Number, c.Type, c.StartDate, c.EndDate, DeviceCount = c.Devices.Count })
                    .ToListAsync();
            }

            return Ok(new { Company = company, MaintainedDevices = maintainedDevices, OriginDevices = originDevices, Contracts = contracts });
        }

        // Any signed-in user may add a maintenance company while working on a device.
        [HttpPost]
        public async Task<IActionResult> AddCompany([FromBody] CompanyDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest("Company name is required.");

            var name = dto.Name.Trim();
            if (await _context.Companies.AnyAsync(c => c.Name.ToLower() == name.ToLower()))
                return BadRequest("Company already exists.");

            var company = new Company
            {
                Name = name,
                ContactInfo = dto.ContactInfo,
                Notes = dto.Notes,
                IsActive = true,
                IsManufacturer = dto.IsManufacturer,
                IsMaintenance = dto.IsMaintenance || !dto.IsManufacturer
            };

            _context.Companies.Add(company);
            await _context.SaveChangesAsync();
            await EnsureBrandAsync(company);

            return Ok(new { Message = "Company added successfully", Id = company.Id });
        }

        [Authorize(Roles = "Admin")]
        [HttpPut("{id:int}")]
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
            company.IsManufacturer = dto.IsManufacturer;
            company.IsMaintenance = dto.IsMaintenance || !dto.IsManufacturer;

            await _context.SaveChangesAsync();
            await EnsureBrandAsync(company);
            return Ok(new { Message = "Company updated successfully" });
        }

        // ---- contact persons ----
        [Authorize(Roles = "Admin")]
        [HttpPost("{id:int}/contacts")]
        public async Task<IActionResult> AddContact(int id, [FromBody] ContactDto dto)
        {
            if (!await _context.Companies.AnyAsync(c => c.Id == id)) return NotFound("Company not found.");
            if (string.IsNullOrWhiteSpace(dto.Name)) return BadRequest("Contact name is required.");

            var contact = new CompanyContact
            {
                CompanyId = id,
                Name = dto.Name.Trim(),
                Role = dto.Role?.Trim(),
                Phone = dto.Phone?.Trim(),
                Email = dto.Email?.Trim()
            };
            _context.CompanyContacts.Add(contact);
            await _context.SaveChangesAsync();
            return Ok(new { contact.Id });
        }

        [Authorize(Roles = "Admin")]
        [HttpPut("contacts/{contactId:int}")]
        public async Task<IActionResult> UpdateContact(int contactId, [FromBody] ContactDto dto)
        {
            var contact = await _context.CompanyContacts.FirstOrDefaultAsync(c => c.Id == contactId);
            if (contact == null) return NotFound("Contact not found.");
            if (string.IsNullOrWhiteSpace(dto.Name)) return BadRequest("Contact name is required.");

            contact.Name = dto.Name.Trim();
            contact.Role = dto.Role?.Trim();
            contact.Phone = dto.Phone?.Trim();
            contact.Email = dto.Email?.Trim();
            await _context.SaveChangesAsync();
            return Ok(new { Message = "Contact updated." });
        }

        [Authorize(Roles = "Admin")]
        [HttpDelete("contacts/{contactId:int}")]
        public async Task<IActionResult> DeleteContact(int contactId)
        {
            var contact = await _context.CompanyContacts.FirstOrDefaultAsync(c => c.Id == contactId);
            if (contact == null) return NotFound("Contact not found.");
            _context.CompanyContacts.Remove(contact);
            await _context.SaveChangesAsync();
            return Ok(new { Message = "Contact deleted." });
        }

        // A manufacturer company gets a matching brand, so devices can be filtered by it.
        private async Task EnsureBrandAsync(Company company)
        {
            if (!company.IsManufacturer) return;

            var brandName = company.Name.ToUpper();
            var brand = await _context.Brands.FirstOrDefaultAsync(b => b.Name == brandName);
            if (brand == null)
            {
                _context.Brands.Add(new Brand { Name = brandName, CompanyId = company.Id });
            }
            else if (brand.CompanyId == null)
            {
                brand.CompanyId = company.Id;
            }
            await _context.SaveChangesAsync();
        }
    }

    public class CompanyDto
    {
        public string Name { get; set; } = string.Empty;
        public string? ContactInfo { get; set; }
        public string? Notes { get; set; }
        public bool IsManufacturer { get; set; }
        public bool IsMaintenance { get; set; } = true;
    }

    public class ContactDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Role { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
    }
}
