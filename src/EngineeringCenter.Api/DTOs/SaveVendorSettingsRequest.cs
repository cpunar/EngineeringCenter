namespace EngineeringCenter.Api.Dtos;

public class SaveVendorSettingsRequest
{
    public int WorkStartMinute { get; set; }
    public int WorkEndMinute { get; set; }
    public int WorkDays { get; set; }
    public int UtcOffsetMinutes { get; set; }
}
