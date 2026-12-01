namespace EngineeringCenter.Api.Dtos;

public class StockReturnRequest
{
    public int PartId { get; set; }
    public int UnusedQuantity { get; set; }
    public int FaultyQuantity { get; set; }
    public string[] UnusedSerials { get; set; } = Array.Empty<string>();
    public string[] FaultySerials { get; set; } = Array.Empty<string>();
    public string ReturnedBy { get; set; } = string.Empty;
    public string? TicketNumber { get; set; }
    public string? Note { get; set; }
}
