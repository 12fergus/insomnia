using System;
using System.Drawing;
using System.IO;
using System.Windows;
using Insomnia.App.Helpers;
using Insomnia.Core.Models;
using Insomnia.Core.Services;
using Forms = System.Windows.Forms;

namespace Insomnia.App.Services;

/// <summary>
/// System tray icon, context menu and Windows notifications (balloon tips are shown as toast notifications
/// on Windows 10/11). All NotifyIcon access happens on the UI thread.
/// </summary>
public sealed class TrayIconService : INotificationPresenter, IDisposable
{
    private const int NotifyIconTextLimit = 127;
    private const int BalloonTimeoutMs = 5000;

    private readonly IUiDispatcher _ui;
    private readonly Forms.NotifyIcon _notifyIcon;
    private readonly Icon _activeIcon;
    private readonly Icon _inactiveIcon;
    private readonly Forms.ToolStripMenuItem _stopItem;
    private bool? _lastActive;
    private bool _disposed;

    public TrayIconService(IUiDispatcher ui)
    {
        _ui = ui ?? throw new ArgumentNullException(nameof(ui));
        _activeIcon = LoadIcon("tray-active.ico");
        _inactiveIcon = LoadIcon("tray-inactive.ico");

        var menu = new Forms.ContextMenuStrip();
        var open = new Forms.ToolStripMenuItem("Open Insomnia", null, (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty))
        {
            Font = new Font(Forms.SystemInformation.MenuFont, System.Drawing.FontStyle.Bold),
        };
        menu.Items.Add(open);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(PresetItem("Stay awake for 1 hour", "1h"));
        menu.Items.Add(PresetItem("Stay awake for 2 hours", "2h"));
        menu.Items.Add(PresetItem("Stay awake for 5 hours", "5h"));
        menu.Items.Add(PresetItem("Stay awake for 10 hours", "10h"));
        menu.Items.Add(PresetItem("Stay awake indefinitely", DurationPreset.UnlimitedKey));
        menu.Items.Add(new Forms.ToolStripSeparator());
        _stopItem = new Forms.ToolStripMenuItem("Stop current session", null, (_, _) => StopRequested?.Invoke(this, EventArgs.Empty))
        {
            Enabled = false,
        };
        menu.Items.Add(_stopItem);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(new Forms.ToolStripMenuItem("Exit application", null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty)));

        _notifyIcon = new Forms.NotifyIcon
        {
            Icon = _inactiveIcon,
            Text = "Insomnia — Inactive",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
            {
                OpenRequested?.Invoke(this, EventArgs.Empty);
            }
        };
        _notifyIcon.BalloonTipClicked += (_, _) => OpenRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? OpenRequested;
    public event EventHandler<string>? StartPresetRequested;
    public event EventHandler? StopRequested;
    public event EventHandler? ExitRequested;

    /// <summary>Updates icon, tooltip and menu state. Call on the UI thread.</summary>
    public void Update(SessionSnapshot snapshot, string tooltip)
    {
        if (_disposed)
        {
            return;
        }

        if (_lastActive != snapshot.IsActive)
        {
            _notifyIcon.Icon = snapshot.IsActive ? _activeIcon : _inactiveIcon;
            _stopItem.Enabled = snapshot.IsActive;
            _lastActive = snapshot.IsActive;
        }

        var text = tooltip.Length > NotifyIconTextLimit ? tooltip[..NotifyIconTextLimit] : tooltip;
        if (!string.Equals(_notifyIcon.Text, text, StringComparison.Ordinal))
        {
            _notifyIcon.Text = text;
        }
    }

    public void Show(string title, string message, NotificationKind kind) =>
        _ui.Post(() =>
        {
            if (_disposed)
            {
                return;
            }

            var icon = kind switch
            {
                NotificationKind.Error => Forms.ToolTipIcon.Error,
                NotificationKind.Warning => Forms.ToolTipIcon.Warning,
                _ => Forms.ToolTipIcon.Info,
            };
            _notifyIcon.ShowBalloonTip(BalloonTimeoutMs, title, message, icon);
        });

    private Forms.ToolStripMenuItem PresetItem(string text, string presetKey) =>
        new(text, null, (_, _) => StartPresetRequested?.Invoke(this, presetKey));

    private static Icon LoadIcon(string fileName)
    {
        var info = Application.GetResourceStream(new Uri($"pack://application:,,,/Resources/{fileName}"))
            ?? throw new FileNotFoundException($"Embedded icon '{fileName}' was not found.");
        using var stream = info.Stream;
        return new Icon(stream, Forms.SystemInformation.SmallIconSize);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
        _activeIcon.Dispose();
        _inactiveIcon.Dispose();
    }
}
