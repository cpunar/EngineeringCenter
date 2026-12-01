namespace EngineeringCenter.Application.Enums;

public enum StockMovementType
{
    In = 0,          // received into stock
    Out = 1,         // issued to an engineer
    Return = 2,      // unused part came back
    Adjustment = 3   // counted difference (needs a reason)
}
