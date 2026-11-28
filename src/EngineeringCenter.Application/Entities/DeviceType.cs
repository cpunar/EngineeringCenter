using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Application.Entities;

public class DeviceType : ITenantEntity
{
    public int Id { get; set; }
        public int? OrganizationId { get; set; }
    public string Code { get; set; } = null!;        // VENT
    public string NameAr { get; set; } = null!;      // جهاز تنفس
    public string? NameEn { get; set; }              // Ventilator
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Device> Devices { get; set; } = new List<Device>();
}