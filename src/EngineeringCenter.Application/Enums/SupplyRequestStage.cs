namespace EngineeringCenter.Application.Enums;

// طلب إمداد -> قيد التقييم -> أمر التوريد (importing) -> تم التسليم, or cancelled
public enum SupplyRequestStage { Requested = 0, UnderReview = 1, Importing = 2, Delivered = 3, Cancelled = 4 }
