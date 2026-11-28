using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Application.Entities
{
    public class Room : ITenantEntity
    {
        public int Id { get; set; }
        public int? OrganizationId { get; set; }
        public int BuildingId { get; set; }
        public Building Building { get; set; } = null!;
        public string Name { get; set; } = null!;
        public bool IsActive { get; set; } = true;

        public ICollection<Device> Devices { get; set; } = new List<Device>();
    }
}
