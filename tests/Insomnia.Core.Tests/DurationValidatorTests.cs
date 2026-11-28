using Insomnia.Core.Helpers;
using Insomnia.Core.Models;

namespace Insomnia.Core.Tests;

public class DurationValidatorTests
{
    [Theory]
    [InlineData(0, 1, 1)]
    [InlineData(1, 30, 90)]
    [InlineData(168, 0, 168 * 60)]
    [InlineData(23, 59, 23 * 60 + 59)]
    public void Valid_ReturnsDuration(int hours, int minutes, int expectedMinutes)
    {
        var result = DurationValidator.Validate(hours, minutes);

        Assert.True(result.IsValid);
        Assert.Null(result.Error);
        Assert.Equal(TimeSpan.FromMinutes(expectedMinutes), result.Duration);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, -5)]
    [InlineData(0, 60)]
    [InlineData(169, 0)]
    [InlineData(168, 1)]
    public void Invalid_ReturnsError(int hours, int minutes)
    {
        var result = DurationValidator.Validate(hours, minutes);

        Assert.False(result.IsValid);
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Theory]
    [InlineData("2", "15", 135)]
    [InlineData("", "45", 45)]
    [InlineData(" 3 ", null, 180)]
    public void Text_Valid(string? hours, string? minutes, int expectedMinutes)
    {
        var result = DurationValidator.Validate(hours, minutes);

        Assert.True(result.IsValid);
        Assert.Equal(TimeSpan.FromMinutes(expectedMinutes), result.Duration);
    }

    [Theory]
    [InlineData("abc", "0")]
    [InlineData("1.5", "0")]
    [InlineData("-1", "10")]
    [InlineData("1", "1e2")]
    [InlineData("", "")]
    [InlineData("99999999999", "0")]
    public void Text_Invalid(string hours, string minutes) =>
        Assert.False(DurationValidator.Validate(hours, minutes).IsValid);

    [Fact]
    public void Presets_MatchSpecification()
    {
        var expected = new TimeSpan?[]
        {
            TimeSpan.FromMinutes(30), TimeSpan.FromHours(1), TimeSpan.FromHours(2), TimeSpan.FromHours(3),
            TimeSpan.FromHours(5), TimeSpan.FromHours(10), TimeSpan.FromHours(24), null,
        };

        Assert.Equal(expected, DurationPreset.All.Select(p => p.Duration).ToArray());
        Assert.True(DurationPreset.Find("UNLIMITED")!.IsUnlimited);
        Assert.Null(DurationPreset.Find("custom"));
    }
}
