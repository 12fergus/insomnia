using Insomnia.Core.Models;
using Insomnia.Core.Services;
using Insomnia.Core.Tests.Fakes;

namespace Insomnia.Core.Tests;

public class NotificationServiceTests
{
    private readonly SessionHarness _h = new();
    private readonly RecordingPresenter _presenter = new();
    private bool _enabled = true;

    public NotificationServiceTests()
    {
        _ = new NotificationService(_h.Session, _presenter, () => _enabled);
    }

    [Fact]
    public void FullSessionLifecycle_ShowsStartWarningAndExpiry()
    {
        _h.Session.Start(TimeSpan.FromMinutes(30), PowerRequestMode.SystemOnly);
        _h.Advance(TimeSpan.FromMinutes(26));
        _h.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(
            ["Insomnia session started", "Five minutes remaining", "Insomnia session ended"],
            _presenter.Shown.Select(n => n.Title));
    }

    [Fact]
    public void ManualStop_ShowsStoppedNotification()
    {
        _h.Session.Start(TimeSpan.FromHours(1), PowerRequestMode.SystemOnly);
        _h.Session.Stop();

        Assert.Equal("Insomnia session stopped", _presenter.Shown[^1].Title);
    }

    [Fact]
    public void ApplicationExit_IsSilent()
    {
        _h.Session.Start(TimeSpan.FromHours(1), PowerRequestMode.SystemOnly);
        _presenter.Shown.Clear();

        _h.Session.Stop(StopReason.ApplicationExit);

        Assert.Empty(_presenter.Shown);
    }

    [Fact]
    public void Disabled_SuppressesRegularNotifications()
    {
        _enabled = false;

        _h.Session.Start(TimeSpan.FromMinutes(30), PowerRequestMode.SystemOnly);
        _h.Advance(TimeSpan.FromMinutes(31));

        Assert.Empty(_presenter.Shown);
    }

    [Fact]
    public void PowerErrors_AreShownEvenWhenDisabled()
    {
        _enabled = false;
        _h.Power.FailApply = true;

        _h.Session.Start(TimeSpan.FromHours(1), PowerRequestMode.SystemOnly);

        var shown = Assert.Single(_presenter.Shown);
        Assert.Equal(NotificationKind.Error, shown.Kind);
    }
}
