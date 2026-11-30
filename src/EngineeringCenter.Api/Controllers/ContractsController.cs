using EngineeringCenter.Api.Tenancy;
using EngineeringCenter.Application.Entities;
using EngineeringCenter.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EngineeringCenter.Api.Controllers
{
    // Contracts and warranties. Visible to admins and to users with the overview permission.
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ContractsController : ControllerBase
    {
        private readonly AppDbContext _context;

        public ContractsController(AppDbContext context)
        {
            _context = context;
        }

        private static string StatusOf(DateOnly end, DateOnly today)
        {
            int days = end.DayNumber - today.DayNumber;
            return days < 0 ? "expired" : days <= 60 ? "expiring" : "active";
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            if (!Access.Has(User, Access.Overview)) return Forbid();
            var today = DateOnly.FromDateTime(DateTime.UtcNow);

            var list = await _context.Contracts
                .OrderBy(c => c.EndDate)
                .Select(c => new
                {
                    c.Id, c.Number, c.Type, c.StartDate, c.EndDate, c.Notes, c.CompanyId,
                    CompanyName = c.Company.Name,
                    DeviceCount = c.Devices.Count
                })
                .ToListAsync();

            return Ok(list.Select(c => new
            {
                c.Id, c.Number, c.Type, c.StartDate, c.EndDate, c.Notes, c.CompanyId, c.CompanyName, c.DeviceCount,
                Status = StatusOf(c.EndDate, today)
            }));
        }

        [HttpGet("{id:int}")]
        public async Task<IActionResult> Get(int id)
        {
            if (!Access.Has(User, Access.Overview)) return Forbid();

            var c = await _context.Contracts
                .Where(x => x.Id == id)
                .Select(x => new
                {
                    x.Id, x.Number, x.Type, x.StartDate, x.EndDate, x.Notes, x.CompanyId,
                    CompanyName = x.Company.Name,
                    Devices = x.Devices.Select(cd => new
                    {
                        cd.DeviceId,
                        cd.Device.InternalId,
                        Name = cd.Device.DeviceType.NameAr + " " + cd.Device.Brand.Name + " " + cd.Device.Model
                    }).ToList()
                })
                .FirstOrDefaultAsync();

            return c == null ? NotFound("Contract not found.") : Ok(c);
        }

        // Contracts and warranties ending within the next N days.
        [HttpGet("expiring")]
        public async Task<IActionResult> Expiring([FromQuery] int days = 90)
        {
            if (!Access.Has(User, Access.Overview)) return Forbid();
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var until = today.AddDays(Math.Clamp(days, 1, 730));

            var contracts = await _context.Contracts
                .Where(c => c.EndDate >= today && c.EndDate <= until)
                .OrderBy(c => c.EndDate)
                .Select(c => new { c.Id, c.Number, CompanyName = c.Company.Name, c.EndDate, DeviceCount = c.Devices.Count })
                .ToListAsync();

            var warranties = await _context.Devices
                .Where(d => d.DeviceState != Application.Enums.DeviceState.OutOfService
                            && d.WarrantyEnd != null && d.WarrantyEnd >= today && d.WarrantyEnd <= until)
                .OrderBy(d => d.WarrantyEnd)
                .Select(d => new { d.Id, d.InternalId, Name = d.DeviceType.NameAr + " " + d.Brand.Name + " " + d.Model, d.WarrantyEnd })
                .ToListAsync();

            return Ok(new { Contracts = contracts, Warranties = warranties });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] ContractDto dto)
        {
            var error = await ValidateAsync(dto);
            if (error != null) return BadRequest(error);

            var contract = new Contract
            {
                Number = dto.Number.Trim(),
                CompanyId = dto.CompanyId,
                Type = dto.Type,
                StartDate = dto.StartDate,
                EndDate = dto.EndDate,
                Notes = dto.Notes
            };
            foreach (var deviceId in (dto.DeviceIds ?? Array.Empty<int>()).Distinct())
                contract.Devices.Add(new ContractDevice { DeviceId = deviceId });

            _context.Contracts.Add(contract);
            await _context.SaveChangesAsync();
            return Ok(new { contract.Id });
        }

        [Authorize(Roles = "Admin")]
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] ContractDto dto)
        {
            var contract = await _context.Contracts.Include(c => c.Devices).FirstOrDefaultAsync(c => c.Id == id);
            if (contract == null) return NotFound("Contract not found.");

            var error = await ValidateAsync(dto);
            if (error != null) return BadRequest(error);

            contract.Number = dto.Number.Trim();
            contract.CompanyId = dto.CompanyId;
            contract.Type = dto.Type;
            contract.StartDate = dto.StartDate;
            contract.EndDate = dto.EndDate;
            contract.Notes = dto.Notes;

            var wanted = (dto.DeviceIds ?? Array.Empty<int>()).Distinct().ToList();
            _context.ContractDevices.RemoveRange(contract.Devices.Where(cd => !wanted.Contains(cd.DeviceId)));
            var have = contract.Devices.Select(cd => cd.DeviceId).ToHashSet();
            foreach (var deviceId in wanted.Where(w => !have.Contains(w)))
                contract.Devices.Add(new ContractDevice { DeviceId = deviceId });

            await _context.SaveChangesAsync();
            return Ok(new { Message = "Contract updated." });
        }

        [Authorize(Roles = "Admin")]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var contract = await _context.Contracts.FirstOrDefaultAsync(c => c.Id == id);
            if (contract == null) return NotFound("Contract not found.");
            _context.Contracts.Remove(contract);
            await _context.SaveChangesAsync();
            return Ok(new { Message = "Contract deleted." });
        }

        private async Task<string?> ValidateAsync(ContractDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Number)) return "Contract number is required.";
            if (dto.EndDate < dto.StartDate) return "The end date must be after the start date.";
            if (!await _context.Companies.AnyAsync(c => c.Id == dto.CompanyId)) return "Please choose a valid company.";

            var ids = (dto.DeviceIds ?? Array.Empty<int>()).Distinct().ToList();
            if (ids.Count > 0 && await _context.Devices.CountAsync(d => ids.Contains(d.Id)) != ids.Count)
                return "One or more devices are invalid.";
            return null;
        }
    }

    public class ContractDto
    {
        public string Number { get; set; } = string.Empty;
        public int CompanyId { get; set; }
        public string? Type { get; set; }
        public DateOnly StartDate { get; set; }
        public DateOnly EndDate { get; set; }
        public string? Notes { get; set; }
        public int[]? DeviceIds { get; set; }
    }
}
