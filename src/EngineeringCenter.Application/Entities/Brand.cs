using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Application.Entities
{
    public class Brand : ITenantEntity
    {
        public int Id { get; set; }
        public int? OrganizationId { get; set; }
        public string Name { get; set; } = null!;        // stored UPPERCASE
        public bool IsActive { get; set; } = true;
        public int? CompanyId { get; set; }                 // the company that makes this brand (optional)
        public Company? Company { get; set; }

        public ICollection<Device> Devices { get; set; } = new List<Device>();
    }
}
