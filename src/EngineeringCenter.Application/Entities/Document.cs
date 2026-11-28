using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Application.Entities
{
    public class Document : ITenantEntity
    {
        public int Id { get; set; }
        public int? OrganizationId { get; set; }
        public string InternalId { get; set; } = null!;   // DOC-0000007

        public int DepartmentId { get; set; }
        public Department Department { get; set; } = null!;

        public int? DeviceId { get; set; }                // nullable = standalone
        public Device? Device { get; set; }

        public int DocumentTypeId { get; set; }
        public DocumentType DocumentType { get; set; } = null!;

        public string FilePath { get; set; } = null!;     // MEQ/MEQ-0001/0000007.pdf
        public string? OriginalFileName { get; set; }
        public string DisplayNameAr { get; set; } = null!;
        public string? Notes { get; set; }

        public int? UploadedByUserId { get; set; }
        public User? UploadedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
