namespace EngineeringCenter.Api.Dtos;

public class StockInRequest
{
    public int PartId { get; set; }
    public int Quantity { get; set; }
    public string[] Serials { get; set; } = Array.Empty<string>();
    public string? Note { get; set; }
}
