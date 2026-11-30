using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Application.Entities
{
    public class Company : ITenantEntity
    {
        public int Id { get; set; }
        public int? OrganizationId { get; set; }
        public string Name { get; set; }
        public string? ContactInfo { get; set; }
        public string? Notes { get; set; }
        public bool IsActive { get; set; }
        public bool IsManufacturer { get; set; }   // makes devices (a brand)
        public bool IsMaintenance { get; set; }    // does maintenance / service
        public ICollection<CompanyContact> Contacts { get; set; } = new List<CompanyContact>();
        public ICollection<Device> Devices { get; set; } = new List<Device>();

    }
}
