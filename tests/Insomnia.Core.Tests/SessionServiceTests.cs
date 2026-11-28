using Insomnia.Core.Models;
using Insomnia.Core.Services;
using Insomnia.Core.Tests.Fakes;

namespace Insomnia.Core.Tests;

public class SessionServiceTests
{
    private readonly SessionHarness _h = new();

    [Fact]
    public void Start_AppliesPowerRequestAndBecomesActive()
    {
        var started = 0;
        _h.Session.Started += (_, _) => started++;

        var ok = _h.Session.Start(TimeSpan.FromHours(1), PowerRequestMode.SystemOnly);

        Assert.True(ok);
        Assert.True(_h.Session.IsActive);
        Assert.Equal(PowerRequestMode.SystemOnly, _h.Power.ActiveMode);
        Assert.True(_h.Ticks.IsRunning);
        Assert.Equal(1, started);
        Assert.Equal(TimeSpan.FromHours(1), _h.Session.GetSnapshot().Remaining);
    }

    [Fact]
    public void Stop_ReleasesPowerRequestAndRaisesManualStop()
    {
        StopReason? reason = null;
        _h.Session.Stopped += (_, e) => reason = e.Reason;
        _h.Session.Start(TimeSpan.FromHours(1), PowerRequestMode.SystemAndDisplay);

        _h.Session.Stop();

        Assert.False(_h.Session.IsActive);
        Assert.Null(_h.Power.ActiveMode);
        Assert.False(_h.Ticks.IsRunning);
        Assert.Equal(StopReason.Manual, reason);
    }

    [Fact]
    public void Stop_WhenInactive_IsNoOp()
    {
        var stops = 0;
        _h.Session.Stopped += (_, _) => stops++;

        _h.Session.Stop();

        Assert.Equal(0, stops);
        Assert.Equal(0, _h.Power.ReleaseCount);
    }

    [Fact]
    public void Expiration_ReleasesRequestOnNextTick()
    {
        StopReason? reason = null;
        _h.Session.Stopped += (_, e) => reason = e.Reason;
        _h.Session.Start(TimeSpan.FromMinutes(30), PowerRequestMode.SystemOnly);

        _h.Advance(TimeSpan.FromMinutes(29));
        Assert.True(_h.Session.IsActive);

        _h.Advance(TimeSpan.FromMinutes(1));

        Assert.False(_h.Session.IsActive);
        Assert.Null(_h.Power.ActiveMode);
        Assert.Equal(StopReason.Expired, reason);
    }

    [Fact]
    public void Expiration_IsDetectedEvenIfTicksWereMissed()
    {
        _h.Session.Start(TimeSpan.FromMinutes(30), PowerRequestMode.SystemOnly);

        _h.Clock.Advance(TimeSpan.FromHours(5)); // no ticks while the app was starved or minimized
        _h.Ticks.Fire();

        Assert.False(_h.Session.IsActive);
    }

    [Fact]
    public void FiveMinuteWarning_FiresExactlyOnce()
    {
        var warnings = 0;
        _h.Session.WarningReached += (_, _) => warnings++;
        _h.Session.Start(TimeSpan.FromMinutes(30), PowerRequestMode.SystemOnly);

        _h.Advance(TimeSpan.FromMinutes(24));
        Assert.Equal(0, warnings);

        _h.Advance(TimeSpan.FromMinutes(1));
        _h.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(1, warnings);
    }

    [Fact]
    public void FiveMinuteWarning_SkippedForShortAndUnlimitedSessions()
    {
        var warnings = 0;
        _h.Session.WarningReached += (_, _) => warnings++;

        _h.Session.Start(TimeSpan.FromMinutes(4), PowerRequestMode.SystemOnly);
        _h.Advance(TimeSpan.FromMinutes(2));
        _h.Session.Start(null, PowerRequestMode.SystemOnly);
        _h.Advance(TimeSpan.FromDays(1));

        Assert.Equal(0, warnings);
    }

    [Fact]
    public void Extend_AddsTime_AndRearmsWarning()
    {
        var warnings = 0;
        _h.Session.WarningReached += (_, _) => warnings++;
        _h.Session.Start(TimeSpan.FromMinutes(30), PowerRequestMode.SystemOnly);
        _h.Advance(TimeSpan.FromMinutes(26)); // warning #1

        Assert.True(_h.Session.Extend(TimeSpan.FromMinutes(30)));
        Assert.Equal(TimeSpan.FromMinutes(34), _h.Session.GetSnapshot().Remaining);

        _h.Advance(TimeSpan.FromMinutes(30)); // warning #2
        Assert.Equal(2, warnings);
        Assert.True(_h.Session.IsActive);
    }

    [Fact]
    public void Extend_UnlimitedOrInactive_ReturnsFalse()
    {
        Assert.False(_h.Session.Extend(TimeSpan.FromMinutes(30)));
        _h.Session.Start(null, PowerRequestMode.SystemOnly);
        Assert.False(_h.Session.Extend(TimeSpan.FromMinutes(30)));
    }

    [Fact]
    public void UnlimitedSession_StaysActiveIndefinitely()
    {
        _h.Session.Start(null, PowerRequestMode.SystemOnly);

        _h.Advance(TimeSpan.FromDays(10));

        var snapshot = _h.Session.GetSnapshot();
        Assert.True(snapshot.IsActive);
        Assert.True(snapshot.IsUnlimited);
        Assert.Null(snapshot.Remaining);
        Assert.Null(snapshot.ExpectedEnd);
        Assert.Equal(TimeSpan.FromDays(10), snapshot.Elapsed);
    }

    [Fact]
    public void StartFailure_LeavesSessionInactiveAndReportsError()
    {
        PowerErrorEventArgs? error = null;
        _h.Session.PowerError += (_, e) => error = e;
        _h.Power.FailApply = true;

        var ok = _h.Session.Start(TimeSpan.FromHours(1), PowerRequestMode.SystemOnly);

        Assert.False(ok);
        Assert.False(_h.Session.IsActive);
        Assert.False(_h.Session.GetSnapshot().IsActive);
        Assert.False(_h.Ticks.IsRunning);
        Assert.NotNull(error);
        Assert.Equal("start", error!.Operation);
        Assert.Equal(87, error.Error.Win32Error);
    }

    [Fact]
    public void RestartFailure_WhileActive_DropsToInactive()
    {
        _h.Session.Start(TimeSpan.FromHours(1), PowerRequestMode.SystemOnly);
        _h.Power.FailApply = true;

        var ok = _h.Session.Start(TimeSpan.FromHours(2), PowerRequestMode.SystemOnly);

        Assert.False(ok);
        Assert.False(_h.Session.IsActive);
        Assert.Null(_h.Power.ActiveMode);
    }

    [Fact]
    public void ReleaseFailure_StillEndsSessionAndReportsError()
    {
        var errors = 0;
        _h.Session.PowerError += (_, _) => errors++;
        _h.Session.Start(TimeSpan.FromHours(1), PowerRequestMode.SystemOnly);
        _h.Power.FailRelease = true;

        _h.Session.Stop();

        Assert.False(_h.Session.IsActive);
        Assert.Equal(1, errors);
    }

    [Fact]
    public void SetMode_WhileActive_ReappliesRequest()
    {
        _h.Session.Start(TimeSpan.FromHours(1), PowerRequestMode.SystemOnly);

        Assert.True(_h.Session.SetMode(PowerRequestMode.SystemAndDisplay));

        Assert.Equal(PowerRequestMode.SystemAndDisplay, _h.Power.ActiveMode);
        Assert.Equal(PowerRequestMode.SystemAndDisplay, _h.Session.Mode);
        Assert.Equal(TimeSpan.FromHours(1), _h.Session.GetSnapshot().Remaining);
    }

    [Fact]
    public void SetMode_WhileInactive_OnlyRecordsPreference()
    {
        Assert.True(_h.Session.SetMode(PowerRequestMode.SystemAndDisplay));

        Assert.Equal(0, _h.Power.ApplyCount);
        Assert.Equal(PowerRequestMode.SystemAndDisplay, _h.Session.Mode);
    }

    [Fact]
    public void SetMode_Failure_KeepsPreviousModeAndSessionActive()
    {
        _h.Session.Start(TimeSpan.FromHours(1), PowerRequestMode.SystemOnly);
        _h.Power.FailApply = true;

        Assert.False(_h.Session.SetMode(PowerRequestMode.SystemAndDisplay));

        Assert.True(_h.Session.IsActive);
        Assert.Equal(PowerRequestMode.SystemOnly, _h.Session.Mode);
        Assert.Equal(PowerRequestMode.SystemOnly, _h.Power.ActiveMode);
    }

    [Fact]
    public void Resume_AfterExpiry_StopsImmediately()
    {
        StopReason? reason = null;
        _h.Session.Stopped += (_, e) => reason = e.Reason;
        _h.Session.Start(TimeSpan.FromHours(1), PowerRequestMode.SystemOnly);

        _h.Clock.Advance(TimeSpan.FromHours(3)); // machine slept past the end
        _h.Session.HandleResume();

        Assert.False(_h.Session.IsActive);
        Assert.Equal(StopReason.Expired, reason);
    }

    [Fact]
    public void Resume_BeforeExpiry_ReassertsRequest()
    {
        _h.Session.Start(TimeSpan.FromHours(2), PowerRequestMode.SystemAndDisplay);
        var appliesBefore = _h.Power.ApplyCount;

        _h.Clock.Advance(TimeSpan.FromMinutes(30));
        _h.Session.HandleResume();

        Assert.True(_h.Session.IsActive);
        Assert.Equal(appliesBefore + 1, _h.Power.ApplyCount);
        Assert.Equal(TimeSpan.FromMinutes(90), _h.Session.GetSnapshot().Remaining);
    }

    [Fact]
    public void Resume_ReassertFailure_StopsWithPowerFailure()
    {
        StopReason? reason = null;
        _h.Session.Stopped += (_, e) => reason = e.Reason;
        _h.Session.Start(TimeSpan.FromHours(2), PowerRequestMode.SystemOnly);
        _h.Power.FailApply = true;

        _h.Session.HandleResume();

        Assert.False(_h.Session.IsActive);
        Assert.Equal(StopReason.PowerFailure, reason);
    }

    [Fact]
    public void Dispose_ReleasesActiveRequest()
    {
        StopReason? reason = null;
        _h.Session.Stopped += (_, e) => reason = e.Reason;
        _h.Session.Start(null, PowerRequestMode.SystemOnly);

        _h.Session.Dispose();

        Assert.Null(_h.Power.ActiveMode);
        Assert.Equal(StopReason.ApplicationExit, reason);
    }

    [Fact]
    public void Start_InvalidDuration_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _h.Session.Start(TimeSpan.Zero, PowerRequestMode.SystemOnly));
        Assert.False(_h.Session.IsActive);
    }
}
