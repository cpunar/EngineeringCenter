using EngineeringCenter.Application.Enums;

namespace EngineeringCenter.Application.Entities;

// Working hours of the vendor (set by its administrator). Used by the overdue clock.
public class VendorSettings : ITenantEntity
{
    public int Id { get; set; }
    public int? OrganizationId { get; set; }
    public int WorkStartMinute { get; set; } = 8 * 60;         // minutes after midnight, local time
    public int WorkEndMinute { get; set; } = 16 * 60;
    public int WorkDays { get; set; } = 0b0011111;             // bit n = DayOfWeek n (Sunday = bit 0); default Sunday to Thursday
    public int UtcOffsetMinutes { get; set; } = 120;
}
