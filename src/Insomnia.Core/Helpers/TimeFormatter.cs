using System.Globalization;

namespace Insomnia.Core.Helpers;

public static class TimeFormatter
{
    /// <summary>
    /// Formats as HH:mm:ss. Hours are not wrapped at 24. Sub-second remainders are rounded up so a
    /// countdown shows 00:00:01 until it actually reaches zero.
    /// </summary>
    public static string FormatCountdown(TimeSpan value)
    {
        if (value < TimeSpan.Zero)
        {
            value = TimeSpan.Zero;
        }

        var totalSeconds = (long)Math.Ceiling(value.TotalSeconds - 1e-9);
        var hours = totalSeconds / 3600;
        var minutes = totalSeconds % 3600 / 60;
        var seconds = totalSeconds % 60;
        return string.Create(CultureInfo.InvariantCulture, $"{hours:00}:{minutes:00}:{seconds:00}");
    }

    /// <summary>Formats elapsed time (rounded down) as HH:mm:ss.</summary>
    public static string FormatElapsed(TimeSpan value)
    {
        if (value < TimeSpan.Zero)
        {
            value = TimeSpan.Zero;
        }

        var totalSeconds = (long)Math.Floor(value.TotalSeconds);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{totalSeconds / 3600:00}:{totalSeconds % 3600 / 60:00}:{totalSeconds % 60:00}");
    }
}
