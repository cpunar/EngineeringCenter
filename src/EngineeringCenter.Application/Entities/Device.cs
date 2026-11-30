using EngineeringCenter.Application.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection.Metadata;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Application.Entities
{
    public class Device : ITenantEntity
    {
        public int Id { get; set; }
        public int? OrganizationId { get; set; }
        public string InternalId { get; set; } = null!;   // MEQ-0001
        public int DepartmentId { get; set; }
        public Department Department { get; set; } = null!;

        public int DeviceTypeId { get; set; }
        public DeviceType DeviceType { get; set; } = null!;

        public int BrandId { get; set; }
        public Brand Brand { get; set; } = null!;

        public string Model { get; set; } = null!;        // stored UPPERCASE
        public string? Serial { get; set; }

        public WarrantyStatus WarrantyStatus { get; set; } = WarrantyStatus.Unknown;
        public DateOnly? WarrantyStart { get; set; }
        public DateOnly? WarrantyEnd { get; set; }

        public int? MaintenanceCompanyId { get; set; }
        public Company? MaintenanceCompany { get; set; }

        public bool HasMaintenanceContract { get; set; }
        public DateOnly? ContractStart { get; set; }
        public DateOnly? ContractEnd { get; set; }

        public string? Notes { get; set; }

        // صاحب/ة العهدة and رقم التواصل: person responsible for the device (optional)
        public string? CustodianName { get; set; }
        public string? CustodianPhone { get; set; }

        public int? BuildingId { get; set; }
        public Building? Building { get; set; }
        public int? RoomId { get; set; }
        public Room? Room { get; set; }

        public DeviceState DeviceState { get; set; } = DeviceState.InService;

        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        public ICollection<Document> Documents { get; set; } = new List<Document>();
    }
}
