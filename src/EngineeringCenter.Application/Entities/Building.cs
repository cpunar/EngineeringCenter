using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Application.Entities
{
    public class Building : ITenantEntity
    {
        public int Id { get; set; }
        public int? OrganizationId { get; set; }
        public string Code { get; set; } = null!;        // B1
        public string NameAr { get; set; } = null!;
        public string? Notes { get; set; }
        public bool IsActive { get; set; } = true;

        public ICollection<Room> Rooms { get; set; } = new List<Room>();
        public ICollection<Device> Devices { get; set; } = new List<Device>();
    }
}
