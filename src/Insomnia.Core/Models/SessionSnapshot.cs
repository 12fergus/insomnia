namespace Insomnia.Core.Models;

/// <summary>Immutable view of the session at one moment. All times are computed from a monotonic clock.</summary>
public sealed record SessionSnapshot(
    SessionStatus Status,
    PowerRequestMode Mode,
    bool IsUnlimited,
    TimeSpan? TotalDuration,
    TimeSpan Elapsed,
    TimeSpan? Remaining,
    DateTimeOffset? StartedAt,
    DateTimeOffset? ExpectedEnd)
{
    public bool IsActive => Status == SessionStatus.Active;

    public static SessionSnapshot Inactive(PowerRequestMode mode) =>
        new(SessionStatus.Inactive, mode, false, null, TimeSpan.Zero, null, null, null);
}
