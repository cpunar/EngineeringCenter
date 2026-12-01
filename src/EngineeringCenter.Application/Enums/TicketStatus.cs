namespace EngineeringCenter.Application.Enums;

public enum TicketStatus
{
    AwaitingLetter = 0,
    AwaitingApproval = 1,
    Requested = 2,
    Assigned = 3,
    Inspected = 4,        // inspection report written (محضر فحص)
    WaitingForPart = 5,
    Repaired = 6,
    Installed = 7,        // installed-and-running report written (محضر تركيب وتشغيل)
    Closed = 8,
    Declined = 9,
    Expired = 10
}
