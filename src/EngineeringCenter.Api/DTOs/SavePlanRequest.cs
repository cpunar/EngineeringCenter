namespace EngineeringCenter.Api.Dtos;

public class SavePlanRequest
{
    public int VendorClientId { get; set; }
    public string? DeviceInternalId { get; set; }
    public string? DeviceDescription { get; set; }
    public string? DeviceSerial { get; set; }
    public string? DeviceLocation { get; set; }
    public int IntervalMonths { get; set; } = 3;
    public DateOnly NextDueDate { get; set; }
    public int ReminderLeadDays { get; set; } = 14;
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
}
