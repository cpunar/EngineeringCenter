namespace EngineeringCenter.Api.Dtos;

public class StockOutRequest
{
    public int PartId { get; set; }
    public int Quantity { get; set; }
    public string[] Serials { get; set; } = Array.Empty<string>();
    public string TakenBy { get; set; } = string.Empty;   // username of the engineer
    public string? TicketNumber { get; set; }
}
