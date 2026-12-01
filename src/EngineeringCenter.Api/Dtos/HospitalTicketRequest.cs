namespace EngineeringCenter.Api.Dtos;

public class HospitalTicketRequest
{
    public int LinkId { get; set; }
    public int DeviceId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
}
