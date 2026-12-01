namespace EngineeringCenter.Application.Enums;

public enum PartRequestStatus
{
    Pending = 0,
    Issued = 1,
    Rejected = 2,
    Cancelled = 3,
    OutOfStock = 4   // approved but not enough stock: a purchase request was created
}
