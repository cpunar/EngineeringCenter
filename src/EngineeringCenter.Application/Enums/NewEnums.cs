namespace EngineeringCenter.Application.Enums
{
    public enum MaintenanceAction { Preventive = 0, Repair = 1, ReplacePart = 2, Calibration = 3, Inspection = 4 }

    // طلب إمداد -> قيد التقييم -> أمر التوريد (importing) -> تم التسليم, or cancelled
    public enum RequestStage { Requested = 0, UnderReview = 1, Importing = 2, Delivered = 3, Cancelled = 4 }

    public enum RequestKind { Supplies = 0, Devices = 1 }
}
