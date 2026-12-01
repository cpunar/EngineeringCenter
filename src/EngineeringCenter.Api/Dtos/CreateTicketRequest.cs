namespace EngineeringCenter.Api.Dtos;

public class CreateTicketRequest
{
    public int VendorClientId { get; set; }
    public int? JobTypeId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int? HospitalDeviceId { get; set; }
    public string? DeviceDescription { get; set; }
    public string? DeviceSerial { get; set; }
    public string? DeviceLocation { get; set; }
}
