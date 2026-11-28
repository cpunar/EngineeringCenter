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
        public UserRole Role { get; set; } = UserRole.User;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<UserDepartment> UserDepartments { get; set; } = new List<UserDepartment>();
        public ICollection<Document> UploadedDocuments { get; set; } = new List<Document>();
    }
}
