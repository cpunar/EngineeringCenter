namespace EngineeringCenter.Api.Dtos;

public class CreateInviteRequest
{
    public int Kind { get; set; } = 1;                 // 0 contract, 1 per call
    public DateOnly? ContractStart { get; set; }
    public DateOnly? ContractEnd { get; set; }
}
