namespace EngineeringCenter.Api.Dtos;

public class SavePartRequest
{
    public string PartNumber { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int MinimumQuantity { get; set; }
    public bool TracksSerials { get; set; }
    public bool IsActive { get; set; } = true;
}
