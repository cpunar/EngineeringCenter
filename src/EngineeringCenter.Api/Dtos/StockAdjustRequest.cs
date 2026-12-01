namespace EngineeringCenter.Api.Dtos;

public class StockAdjustRequest
{
    public int PartId { get; set; }
    public int Change { get; set; }       // + or -
    public string? Reason { get; set; }
}
