namespace EngineeringCenter.Api.Dtos;

public class SaveJobTypeRequest
{
    public string Name { get; set; } = string.Empty;
    public int TimeLimitMinutes { get; set; } = 480;
    public bool IsActive { get; set; } = true;
}
