namespace EngineeringCenter.Api.Dtos;

public class CreatePartRequestRequest
{
    public int PartId { get; set; }
    public int Quantity { get; set; } = 1;
    public string? TicketNumber { get; set; }
    public string? Note { get; set; }
}
