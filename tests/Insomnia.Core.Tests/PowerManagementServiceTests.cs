using Insomnia.Core.Models;
using Insomnia.Core.Native;
using Insomnia.Core.Services;
using Insomnia.Core.Tests.Fakes;

namespace Insomnia.Core.Tests;

public class PowerManagementServiceTests
{
    private const uint Continuous = (uint)ExecutionStateFlags.ES_CONTINUOUS;
    private const uint SystemRequired = (uint)ExecutionStateFlags.ES_SYSTEM_REQUIRED;
    private const uint Display = (uint)ExecutionStateFlags.ES_DISPLAY_REQUIRED;

    [Fact]
    public void Apply_SystemOnly_UsesContinuousAndSystemRequired()
    {
        var api = new FakeNativePowerApi();
        using var service = new PowerManagementService(api);

        service.Apply(PowerRequestMode.SystemOnly);

        Assert.Equal(Continuous | SystemRequired, api.CurrentState);
        Assert.Equal(PowerRequestMode.SystemOnly, service.ActiveMode);
    }

    [Fact]
    public void Apply_SystemAndDisplay_AddsDisplayRequired()
    {
        var api = new FakeNativePowerApi();
        using var service = new PowerManagementService(api);

        service.Apply(PowerRequestMode.SystemAndDisplay);

        Assert.Equal(Continuous | SystemRequired | Display, api.CurrentState);
    }

    [Fact]
    public void Release_ClearsToContinuousOnly()
    {
        var api = new FakeNativePowerApi();
        using var service = new PowerManagementService(api);
        service.Apply(PowerRequestMode.SystemAndDisplay);

        service.Release();

        Assert.Equal(Continuous, api.CurrentState);
        Assert.False(service.IsRequestActive);
    }

    [Fact]
    public void Release_WithoutActiveRequest_DoesNotCallWindows()
    {
        var api = new FakeNativePowerApi();
        using var service = new PowerManagementService(api);

        service.Release();

        Assert.Empty(api.Calls);
    }

    [Fact]
    public async Task AllNativeCalls_RunOnTheSameDedicatedThread_RegardlessOfCaller()
    {
        var api = new FakeNativePowerApi();
        using var service = new PowerManagementService(api);

        service.Apply(PowerRequestMode.SystemOnly);
        await Task.Run(() => service.Apply(PowerRequestMode.SystemAndDisplay));
        await Task.Run(service.Release);

        Assert.Equal(3, api.Calls.Count);
        Assert.All(api.Calls, c => Assert.Equal(service.WorkerThreadId, c.ThreadId));
        Assert.NotEqual(Environment.CurrentManagedThreadId, service.WorkerThreadId);
    }

    [Fact]
    public void Apply_NativeFailure_ThrowsWithWin32Error_AndStaysInactive()
    {
        var api = new FakeNativePowerApi { FailWithError = 87 };
        using var service = new PowerManagementService(api);

        var ex = Assert.Throws<PowerManagementException>(() => service.Apply(PowerRequestMode.SystemOnly));

        Assert.Equal(87, ex.Win32Error);
        Assert.False(service.IsRequestActive);
    }

    [Fact]
    public void Release_NativeFailure_ThrowsButMarksInactive()
    {
        var api = new FakeNativePowerApi();
        using var service = new PowerManagementService(api);
        service.Apply(PowerRequestMode.SystemOnly);
        api.FailWithError = 6;

        Assert.Throws<PowerManagementException>(service.Release);
        Assert.False(service.IsRequestActive);
    }

    [Fact]
    public void Dispose_ReleasesActiveRequestOnWorkerThread()
    {
        var api = new FakeNativePowerApi();
        var service = new PowerManagementService(api);
        service.Apply(PowerRequestMode.SystemOnly);
        var worker = service.WorkerThreadId;

        service.Dispose();

        Assert.Equal(Continuous, api.CurrentState);
        Assert.Equal(worker, api.Calls[^1].ThreadId);
        Assert.Throws<ObjectDisposedException>(() => service.Apply(PowerRequestMode.SystemOnly));
    }

    [Fact]
    public void Dispose_IsIdempotent()
    {
        var service = new PowerManagementService(new FakeNativePowerApi());
        service.Dispose();
        service.Dispose();
    }

    [Fact]
    public void FlagsFor_UnknownMode_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PowerManagementService.FlagsFor((PowerRequestMode)42));

    [Fact]
    public void SessionService_WithRealPowerService_NeverShowsActiveAfterNativeFailure()
    {
        var api = new FakeNativePowerApi { FailWithError = 5 };
        using var power = new PowerManagementService(api);
        var clock = new FakeClock();
        using var session = new SessionService(power, new CountdownService(clock), new ManualTickSource());

        var ok = session.Start(TimeSpan.FromHours(1), PowerRequestMode.SystemOnly);

        Assert.False(ok);
        Assert.Equal(SessionStatus.Inactive, session.GetSnapshot().Status);
    }
}
