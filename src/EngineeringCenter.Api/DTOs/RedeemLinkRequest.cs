namespace EngineeringCenter.Api.Dtos;

public class RedeemLinkRequest
{
    public string Code { get; set; } = string.Empty;
    public int? VendorClientId { get; set; }        // an existing client of the vendor...
    public string? NewClientName { get; set; }      // ...or a new one
}
