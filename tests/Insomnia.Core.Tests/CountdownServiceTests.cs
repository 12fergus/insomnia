using Insomnia.Core.Services;
using Insomnia.Core.Tests.Fakes;

namespace Insomnia.Core.Tests;

public class CountdownServiceTests
{
    private readonly FakeClock _clock = new();

    [Fact]
    public void Remaining_IsDerivedFromElapsedMonotonicTime()
    {
        var countdown = new CountdownService(_clock);
        countdown.Start(TimeSpan.FromHours(1));

        _clock.Advance(TimeSpan.FromMinutes(20));

        Assert.Equal(TimeSpan.FromMinutes(40), countdown.Remaining);
        Assert.Equal(TimeSpan.FromMinutes(20), countdown.Elapsed);
        Assert.False(countdown.IsExpired);
    }

    [Fact]
    public void Remaining_NeverGoesNegative_AndReportsExpired()
    {
        var countdown = new CountdownService(_clock);
        countdown.Start(TimeSpan.FromMinutes(30));

        _clock.Advance(TimeSpan.FromMinutes(45));

        Assert.Equal(TimeSpan.Zero, countdown.Remaining);
        Assert.True(countdown.IsExpired);
    }

    [Fact]
    public void WallClockChange_DoesNotAffectRemaining_ButShiftsDisplayedTimes()
    {
        var countdown = new CountdownService(_clock);
        countdown.Start(TimeSpan.FromHours(2));
        _clock.Advance(TimeSpan.FromMinutes(30));
        var endBefore = countdown.ExpectedEnd;

        _clock.ChangeWallClock(TimeSpan.FromHours(3));

        Assert.Equal(TimeSpan.FromMinutes(90), countdown.Remaining);
        Assert.Equal(endBefore + TimeSpan.FromHours(3), countdown.ExpectedEnd);
        Assert.Equal(_clock.Now - TimeSpan.FromMinutes(30), countdown.StartedAt);
    }

    [Fact]
    public void Unlimited_HasNoRemainingAndNeverExpires()
    {
        var countdown = new CountdownService(_clock);
        countdown.Start(null);

        _clock.Advance(TimeSpan.FromDays(3));

        Assert.True(countdown.IsUnlimited);
        Assert.Null(countdown.Remaining);
        Assert.Null(countdown.ExpectedEnd);
        Assert.False(countdown.IsExpired);
        Assert.Equal(TimeSpan.FromDays(3), countdown.Elapsed);
    }

    [Fact]
    public void Extend_AddsToRemaining()
    {
        var countdown = new CountdownService(_clock);
        countdown.Start(TimeSpan.FromHours(1));
        _clock.Advance(TimeSpan.FromMinutes(50));

        countdown.Extend(TimeSpan.FromMinutes(30));

        Assert.Equal(TimeSpan.FromMinutes(40), countdown.Remaining);
        Assert.Equal(TimeSpan.FromMinutes(90), countdown.TotalDuration);
    }

    [Fact]
    public void Extend_AfterExpiry_CountsFromNow()
    {
        var countdown = new CountdownService(_clock);
        countdown.Start(TimeSpan.FromMinutes(10));
        _clock.Advance(TimeSpan.FromMinutes(25));

        countdown.Extend(TimeSpan.FromMinutes(30));

        Assert.Equal(TimeSpan.FromMinutes(30), countdown.Remaining);
    }

    [Fact]
    public void Extend_UnlimitedOrStopped_Throws()
    {
        var countdown = new CountdownService(_clock);
        Assert.Throws<InvalidOperationException>(() => countdown.Extend(TimeSpan.FromMinutes(5)));

        countdown.Start(null);
        Assert.Throws<InvalidOperationException>(() => countdown.Extend(TimeSpan.FromMinutes(5)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Extend_NonPositive_Throws(int minutes)
    {
        var countdown = new CountdownService(_clock);
        countdown.Start(TimeSpan.FromHours(1));
        Assert.Throws<ArgumentOutOfRangeException>(() => countdown.Extend(TimeSpan.FromMinutes(minutes)));
    }

    [Fact]
    public void Start_RejectsDurationsOutsideRange()
    {
        var countdown = new CountdownService(_clock);
        Assert.Throws<ArgumentOutOfRangeException>(() => countdown.Start(TimeSpan.FromSeconds(10)));
        Assert.Throws<ArgumentOutOfRangeException>(() => countdown.Start(TimeSpan.FromDays(31)));
    }

    [Fact]
    public void Extend_BeyondMaximum_Throws()
    {
        var countdown = new CountdownService(_clock);
        countdown.Start(TimeSpan.FromDays(29));
        Assert.Throws<ArgumentOutOfRangeException>(() => countdown.Extend(TimeSpan.FromDays(2)));
    }

    [Fact]
    public void Reset_StopsTheCountdown()
    {
        var countdown = new CountdownService(_clock);
        countdown.Start(TimeSpan.FromHours(1));
        countdown.Reset();

        Assert.False(countdown.IsRunning);
        Assert.Null(countdown.Remaining);
        Assert.Equal(TimeSpan.Zero, countdown.Elapsed);
    }
}
