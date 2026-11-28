using System.Globalization;

namespace Insomnia.Core.Helpers;

public readonly record struct DurationValidationResult(bool IsValid, TimeSpan Duration, string? Error)
{
    public static DurationValidationResult Ok(TimeSpan duration) => new(true, duration, null);
    public static DurationValidationResult Fail(string error) => new(false, TimeSpan.Zero, error);
}

/// <summary>Validates custom session durations entered as hours and minutes.</summary>
public static class DurationValidator
{
    public const int MaxHours = 168;
    public static readonly TimeSpan MinDuration = TimeSpan.FromMinutes(1);
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(MaxHours);

    public static DurationValidationResult Validate(int hours, int minutes)
    {
        if (hours < 0 || minutes < 0)
        {
            return DurationValidationResult.Fail("Hours and minutes cannot be negative.");
        }

        if (minutes > 59)
        {
            return DurationValidationResult.Fail("Minutes must be between 0 and 59.");
        }

        if (hours > MaxHours)
        {
            return DurationValidationResult.Fail($"Maximum custom duration is {MaxHours} hours.");
        }

        var duration = new TimeSpan(hours, minutes, 0);
        if (duration < MinDuration)
        {
            return DurationValidationResult.Fail("Duration must be at least 1 minute.");
        }

        if (duration > MaxDuration)
        {
            return DurationValidationResult.Fail($"Maximum custom duration is {MaxHours} hours.");
        }

        return DurationValidationResult.Ok(duration);
    }

    public static DurationValidationResult Validate(string? hoursText, string? minutesText)
    {
        var hoursInput = string.IsNullOrWhiteSpace(hoursText) ? "0" : hoursText.Trim();
        var minutesInput = string.IsNullOrWhiteSpace(minutesText) ? "0" : minutesText.Trim();

        if (!int.TryParse(hoursInput, NumberStyles.None, CultureInfo.InvariantCulture, out var hours))
        {
            return DurationValidationResult.Fail("Hours must be a whole number.");
        }

        if (!int.TryParse(minutesInput, NumberStyles.None, CultureInfo.InvariantCulture, out var minutes))
        {
            return DurationValidationResult.Fail("Minutes must be a whole number.");
        }

        return Validate(hours, minutes);
    }
}
