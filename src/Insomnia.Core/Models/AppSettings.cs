namespace Insomnia.Core.Models;

/// <summary>User preferences persisted to %APPDATA%\Insomnia\settings.json.</summary>
public sealed record AppSettings
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public bool LaunchWithWindows { get; init; }
    public bool StartMinimized { get; init; }
    public bool RememberLastDuration { get; init; } = true;

    /// <summary>Key of a <see cref="DurationPreset"/> or <see cref="DurationPreset.CustomKey"/>.</summary>
    public string? LastDurationKey { get; init; } = "1h";
    public int LastCustomHours { get; init; } = 1;
    public int LastCustomMinutes { get; init; } = 30;

    public bool KeepDisplayOnByDefault { get; init; }
    public bool NotificationsEnabled { get; init; } = true;
    public ThemePreference Theme { get; init; } = ThemePreference.System;
    public bool MinimizeToTrayOnClose { get; init; } = true;
    public bool MinimizeToTrayOnMinimize { get; init; } = true;

    /// <summary>Keep the tray icon next to the clock instead of under the ^ overflow (Windows 11).</summary>
    public bool KeepTrayIconVisible { get; init; } = true;

    /// <summary>Returns a copy with out-of-range values replaced by defaults.</summary>
    public AppSettings Normalize()
    {
        var defaults = new AppSettings();
        var key = LastDurationKey;
        if (key is not null && key != DurationPreset.CustomKey && DurationPreset.Find(key) is null)
        {
            key = defaults.LastDurationKey;
        }

        var validCustom = Helpers.DurationValidator.Validate(LastCustomHours, LastCustomMinutes).IsValid;

        return this with
        {
            SchemaVersion = CurrentSchemaVersion,
            LastDurationKey = key ?? defaults.LastDurationKey,
            LastCustomHours = validCustom ? LastCustomHours : defaults.LastCustomHours,
            LastCustomMinutes = validCustom ? LastCustomMinutes : defaults.LastCustomMinutes,
            Theme = Enum.IsDefined(Theme) ? Theme : ThemePreference.System,
        };
    }
}
