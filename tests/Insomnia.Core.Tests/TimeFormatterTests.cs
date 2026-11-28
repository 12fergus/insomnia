using Insomnia.Core.Helpers;

namespace Insomnia.Core.Tests;

public class TimeFormatterTests
{
    [Theory]
    [InlineData(0, "00:00:00")]
    [InlineData(1000, "00:00:01")]
    [InlineData(400, "00:00:01")]
    [InlineData(59_999, "00:01:00")]
    [InlineData(3_600_000, "01:00:00")]
    [InlineData(90_061_000, "25:01:01")]
    [InlineData(-5000, "00:00:00")]
    public void FormatCountdown_RoundsUpToWholeSeconds(long milliseconds, string expected) =>
        Assert.Equal(expected, TimeFormatter.FormatCountdown(TimeSpan.FromMilliseconds(milliseconds)));

    [Theory]
    [InlineData(999, "00:00:00")]
    [InlineData(3_661_500, "01:01:01")]
    public void FormatElapsed_RoundsDown(long milliseconds, string expected) =>
        Assert.Equal(expected, TimeFormatter.FormatElapsed(TimeSpan.FromMilliseconds(milliseconds)));
}
