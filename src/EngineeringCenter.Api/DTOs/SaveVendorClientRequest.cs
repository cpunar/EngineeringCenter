namespace EngineeringCenter.Api.Dtos;

public class SaveVendorClientRequest
{
    public string Name { get; set; } = string.Empty;
    public int Kind { get; set; } = 2;                 // ClientKind
    public int ActivationRule { get; set; }            // ActivationRule
    public int LetterExpiryDays { get; set; } = 14;
    public int? DefaultJobTypeId { get; set; }
    public DateOnly? ContractStart { get; set; }
    public DateOnly? ContractEnd { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
}
