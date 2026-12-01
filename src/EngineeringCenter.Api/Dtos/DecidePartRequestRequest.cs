namespace EngineeringCenter.Api.Dtos;

public class DecidePartRequestRequest
{
    public string[] Serials { get; set; } = Array.Empty<string>();   // for parts with serial numbers
    public string? Note { get; set; }
}
