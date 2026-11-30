using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

public class StoreItemDocument : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int StoreItemId { get; set; }
    public StoreItem StoreItem { get; set; } = null!;
    public string FilePath { get; set; } = null!;
    public string? OriginalFileName { get; set; }
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
