namespace Insomnia.Core.Models;

public enum SessionStatus
{
    Inactive,
    Active,
}

public enum StopReason
{
    Manual,
    Expired,
    PowerFailure,
    ApplicationExit,
}
