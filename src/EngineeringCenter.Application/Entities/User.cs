using EngineeringCenter.Application.Enums;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EngineeringCenter.Application.Entities
{
    public class User : ITenantEntity
    {
        public int Id { get; set; }
        public int? OrganizationId { get; set; }
        public string Username { get; set; } = null!;
        public string PasswordHash { get; set; } = null!;
        public string? FullName { get; set; }
        public UserRole Role { get; set; } = UserRole.Engineer;
        public bool IsActive { get; set; } = true;

        // Permissions the admin can switch on for this user
        public bool HasOverview { get; set; }        // second view: all departments, contracts, companies
        public bool IsRequestsOfficer { get; set; }  // creates and moves department requests
        public bool IsStoreKeeper { get; set; }      // runs مخزن الكهنة
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<UserDepartment> UserDepartments { get; set; } = new List<UserDepartment>();
        public ICollection<Document> UploadedDocuments { get; set; } = new List<Document>();
    }
}
