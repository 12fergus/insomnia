using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Insomnia.App.Helpers;
using Insomnia.App.Services;
using Insomnia.App.ViewModels;
using Insomnia.App.Views;
using Insomnia.Core.Models;
using Insomnia.Core.Native;
using Insomnia.Core.Services;
using Microsoft.Win32;

namespace Insomnia.App;

/// <summary>Composition root and application lifetime (single instance, tray, system events, shutdown).</summary>
public partial class App : Application
{
    private SingleInstanceGuard? _guard;
    private SettingsService? _settings;
    private PowerManagementService? _power;
    private SessionService? _session;
    private TrayIconService? _tray;
    private NotificationService? _notifications;
    private StartupService? _startup;
    private MainViewModel? _mainViewModel;
    private MainWindow? _mainWindow;
    private SettingsWindow? _settingsWindow;
    private bool _exiting;
    private bool _trayHintShown;

    public const string HardwareRenderingArgument = "--hardware-rendering";

    protected override void OnStartup(StartupEventArgs e)
    {
        // Software rendering by default: the UI is tiny and mostly static, and some GPU drivers
        // (seen on Intel Iris Xe) draw WPF windows completely black. --hardware-rendering opts back in.
        if (!e.Args.Any(a => string.Equals(a, HardwareRenderingArgument, StringComparison.OrdinalIgnoreCase)))
        {
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        }

        base.OnStartup(e);

        _guard = new SingleInstanceGuard();
        if (!_guard.TryAcquire())
        {
            _guard.SignalExistingInstance();
            _guard.Dispose();
            _guard = null;
            Shutdown(0);
            return;
        }

        RegisterGlobalExceptionHandlers();

        // A sign-in launch (IStartupService.StartupArgument) behaves like a normal launch: it honours
        // "Start minimized" and never starts a session on its own.

        var settingsService = new SettingsService(SettingsService.DefaultDirectory);
        _settings = settingsService;
        var settings = settingsService.Load();
        ThemeManager.Apply(settings.Theme);

        var ui = new WpfUiDispatcher(Dispatcher);
        _power = new PowerManagementService(new Kernel32PowerApi());
        _session = new SessionService(
            _power,
            new CountdownService(new SystemClock()),
            new ThreadingTickSource(),
            settings.KeepDisplayOnByDefault ? PowerRequestMode.SystemAndDisplay : PowerRequestMode.SystemOnly);

        _tray = new TrayIconService(ui);
        _tray.OpenRequested += (_, _) => ShowMainWindow();
        _tray.StartPresetRequested += (_, key) => _mainViewModel?.StartPreset(key);
        _tray.StopRequested += (_, _) => _session?.Stop(StopReason.Manual);
        _tray.ExitRequested += (_, _) => Dispatcher.InvokeAsync(ExitApplication);

        _notifications = new NotificationService(_session, _tray, () => settingsService.Current.NotificationsEnabled);

        _startup = new StartupService();
        SyncStartupRegistration(settings);

        var mainViewModel = new MainViewModel(_session, settingsService, ui);
        _mainViewModel = mainViewModel;
        mainViewModel.SettingsRequested += (_, _) => ShowSettings();
        mainViewModel.SnapshotRefreshed += (_, snapshot) => _tray?.Update(snapshot, mainViewModel.TrayTooltip);
        mainViewModel.Refresh();

        _mainWindow = new MainWindow(mainViewModel);
        _mainWindow.Closing += OnMainWindowClosing;
        _mainWindow.StateChanged += OnMainWindowStateChanged;

        settingsService.Changed += (_, s) => ui.Post(() =>
        {
            ThemeManager.Apply(s.Theme);
            if (s.KeepTrayIconVisible)
            {
                TrayIconPromoter.TryPromote(Environment.ProcessPath);
            }
        });
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
        SystemEvents.TimeChanged += OnTimeChanged;
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        _guard.ListenForActivation(() => ui.Post(ShowMainWindow));
        PromoteTrayIconSoon();

        if (settings.StartMinimized)
        {
            if (!settings.MinimizeToTrayOnMinimize)
            {
                _mainWindow.WindowState = WindowState.Minimized;
                _mainWindow.Show();
            }

            // Otherwise stay in the tray only.
        }
        else
        {
            ShowMainWindow();
        }

        if (settingsService.LastLoadOutcome == SettingsLoadOutcome.RecoveredFromCorruption)
        {
            _tray.Show("Settings were reset",
                "The settings file was damaged and has been replaced with defaults. A backup was kept.",
                NotificationKind.Warning);
        }
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        // Windows is signing out or shutting down: release everything, never block it.
        base.OnSessionEnding(e);
        ExitApplication();
    }

    private void ShowMainWindow()
    {
        if (_mainWindow is null || _exiting)
        {
            return;
        }

        if (!_mainWindow.IsVisible)
        {
            _mainWindow.Show();
        }

        if (_mainWindow.WindowState == WindowState.Minimized)
        {
            _mainWindow.WindowState = WindowState.Normal;
        }

        _mainWindow.Activate();
        _mainWindow.Topmost = true;
        _mainWindow.Topmost = false;
        _mainWindow.Focus();
    }

    private void ShowSettings()
    {
        if (_settings is null || _startup is null)
        {
            return;
        }

        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        _settingsWindow = new SettingsWindow(new SettingsViewModel(_settings, _startup));
        if (_mainWindow is { IsVisible: true })
        {
            _settingsWindow.Owner = _mainWindow;
        }
        else
        {
            _settingsWindow.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        try
        {
            _settingsWindow.ShowDialog();
        }
        finally
        {
            _settingsWindow = null;
        }
    }

    private void OnMainWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_exiting)
        {
            return;
        }

        if (_settings?.Current.MinimizeToTrayOnClose == true)
        {
            e.Cancel = true;
            _mainWindow?.Hide();
            if (!_trayHintShown)
            {
                _trayHintShown = true;
                _tray?.Show("Insomnia is still running",
                    "Use the tray icon to reopen it or to exit.", NotificationKind.Info);
            }

            return;
        }

        e.Cancel = true;
        Dispatcher.InvokeAsync(ExitApplication);
    }

    private void OnMainWindowStateChanged(object? sender, EventArgs e)
    {
        if (_mainWindow is { WindowState: WindowState.Minimized } window && _settings?.Current.MinimizeToTrayOnMinimize == true)
        {
            window.Hide();
        }
    }

    private void OnPowerModeChanged(object sender, PowerModeChangedEventArgs e)
    {
        // Suspend is intentionally not handled: user-initiated sleep is never overridden.
        if (e.Mode == PowerModes.Resume && _session is { } session)
        {
            Task.Run(session.HandleResume);
        }
    }

    private void OnTimeChanged(object? sender, EventArgs e) =>
        Dispatcher.InvokeAsync(() => _mainViewModel?.Refresh());

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General && _settings?.Current.Theme == ThemePreference.System)
        {
            Dispatcher.InvokeAsync(() => ThemeManager.Apply(ThemePreference.System));
        }
    }

    /// <summary>Pins the tray icon next to the clock (Windows 11). Windows creates its entry a few seconds after the icon first appears.</summary>
    private async void PromoteTrayIconSoon()
    {
        foreach (var seconds in new[] { 3, 15 })
        {
            await Task.Delay(TimeSpan.FromSeconds(seconds));
            if (_exiting || _settings?.Current.KeepTrayIconVisible != true)
            {
                return;
            }

            if (TrayIconPromoter.TryPromote(Environment.ProcessPath))
            {
                return;
            }
        }
    }

    private void SyncStartupRegistration(AppSettings settings)
    {
        if (_startup is null)
        {
            return;
        }

        try
        {
            if (settings.LaunchWithWindows && !_startup.IsEnabled())
            {
                // Re-point the entry if the executable was moved.
                _startup.SetEnabled(true);
            }
            else if (!settings.LaunchWithWindows && _startup.HasAnyEntry())
            {
                _startup.SetEnabled(false);
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            ErrorLog.Write("Startup registration sync failed", ex);
        }
    }

    private void ExitApplication()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
        SystemEvents.TimeChanged -= OnTimeChanged;
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;

        try { _session?.Stop(StopReason.ApplicationExit); }
        catch (Exception ex) { ErrorLog.Write("Stopping session on exit failed", ex); }

        _notifications?.Dispose();
        _mainViewModel?.Dispose();
        _session?.Dispose();
        _power?.Dispose();
        _tray?.Dispose();
        _settingsWindow?.Close();
        _mainWindow?.Close();
        _guard?.Dispose();
        _guard = null;
        Shutdown(0);
    }

    private void RegisterGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            ErrorLog.Write("Unhandled exception", args.ExceptionObject as Exception);
            ReleasePowerQuietly();
        };
        AppDomain.CurrentDomain.ProcessExit += (_, _) => ReleasePowerQuietly();
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            ErrorLog.Write("Unobserved task exception", args.Exception);
            args.SetObserved();
        };
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        ErrorLog.Write("Unhandled UI exception", e.Exception);
        ReleasePowerQuietly();
        MessageBox.Show(
            $"Insomnia hit an unexpected error and will close. Windows power settings apply again.\n\n{e.Exception.Message}\n\nDetails: {ErrorLog.FilePath}",
            "Insomnia", MessageBoxButton.OK, MessageBoxImage.Error);
        ExitApplication();
    }

    private void ReleasePowerQuietly()
    {
        try { _power?.Dispose(); }
        catch (Exception) { /* the OS releases the thread's request when the process exits */ }
    }
}
