namespace EngineeringCenter.Api.Dtos;

public class SetDeviceTechniciansRequest
{
    public int[] TechnicianIds { get; set; } = Array.Empty<int>();
}
