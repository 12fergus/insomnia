namespace Insomnia.Core.Models;

/// <summary>A predefined session length. <see cref="Duration"/> is null for an unlimited session.</summary>
public sealed record DurationPreset(string Key, string Label, TimeSpan? Duration)
{
    public const string UnlimitedKey = "unlimited";
    public const string CustomKey = "custom";

    public bool IsUnlimited => Duration is null;

    public static IReadOnlyList<DurationPreset> All { get; } =
    [
        new("30m", "30 min", TimeSpan.FromMinutes(30)),
        new("1h", "1 hour", TimeSpan.FromHours(1)),
        new("2h", "2 hours", TimeSpan.FromHours(2)),
        new("3h", "3 hours", TimeSpan.FromHours(3)),
        new("5h", "5 hours", TimeSpan.FromHours(5)),
        new("10h", "10 hours", TimeSpan.FromHours(10)),
        new("24h", "24 hours", TimeSpan.FromHours(24)),
        new(UnlimitedKey, "Unlimited", null),
    ];

    public static DurationPreset? Find(string? key) =>
        key is null ? null : All.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));
}
