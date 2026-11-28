using Insomnia.Core.Helpers;
using Insomnia.Core.Models;

namespace Insomnia.Core.Services;

public enum NotificationKind
{
    Info,
    Warning,
    Error,
}

public interface INotificationPresenter
{
    void Show(string title, string message, NotificationKind kind);
}

/// <summary>
/// Translates session events into user notifications. Regular notifications follow the user's setting;
/// power errors are always shown, because they mean the computer may fall asleep unexpectedly.
/// </summary>
public sealed class NotificationService : IDisposable
{
    private readonly SessionService _session;
    private readonly INotificationPresenter _presenter;
    private readonly Func<bool> _isEnabled;

    public NotificationService(SessionService session, INotificationPresenter presenter, Func<bool> isEnabled)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _presenter = presenter ?? throw new ArgumentNullException(nameof(presenter));
        _isEnabled = isEnabled ?? throw new ArgumentNullException(nameof(isEnabled));

        _session.Started += OnStarted;
        _session.Stopped += OnStopped;
        _session.WarningReached += OnWarning;
        _session.PowerError += OnPowerError;
    }

    private void OnStarted(object? sender, SessionSnapshot s)
    {
        var message = s.IsUnlimited
            ? "Your computer will stay awake until you stop the session."
            : $"Your computer will stay awake until {s.ExpectedEnd:HH:mm} ({TimeFormatter.FormatCountdown(s.Remaining ?? TimeSpan.Zero)}).";
        if (s.Mode == PowerRequestMode.SystemAndDisplay)
        {
            message += " The display will stay on.";
        }

        ShowIfEnabled("Insomnia session started", message, NotificationKind.Info);
    }

    private void OnWarning(object? sender, SessionSnapshot s) =>
        ShowIfEnabled("Five minutes remaining",
            "Your Insomnia session ends soon. Extend it from the app if you need more time.",
            NotificationKind.Warning);

    private void OnStopped(object? sender, SessionStoppedEventArgs e)
    {
        switch (e.Reason)
        {
            case StopReason.Expired:
                ShowIfEnabled("Insomnia session ended", "Windows power settings apply again.", NotificationKind.Info);
                break;
            case StopReason.Manual:
                ShowIfEnabled("Insomnia session stopped", "Windows power settings apply again.", NotificationKind.Info);
                break;
            case StopReason.PowerFailure:
            case StopReason.ApplicationExit:
                break;
        }
    }

    private void OnPowerError(object? sender, PowerErrorEventArgs e) =>
        _presenter.Show("Insomnia could not keep your computer awake",
            $"Power management failed during {e.Operation}: {e.Error.Message}",
            NotificationKind.Error);

    private void ShowIfEnabled(string title, string message, NotificationKind kind)
    {
        if (_isEnabled())
        {
            _presenter.Show(title, message, kind);
        }
    }

    public void Dispose()
    {
        _session.Started -= OnStarted;
        _session.Stopped -= OnStopped;
        _session.WarningReached -= OnWarning;
        _session.PowerError -= OnPowerError;
    }
}
