namespace EngineeringCenter.Api.Dtos;

public class SetPurchaseStatusRequest
{
    public int Status { get; set; }   // 1 ordered, 2 received, 3 cancelled
}
