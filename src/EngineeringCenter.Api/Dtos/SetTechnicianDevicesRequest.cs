namespace EngineeringCenter.Api.Dtos;

public class SetTechnicianDevicesRequest
{
    public int[] DeviceIds { get; set; } = Array.Empty<int>();
}
