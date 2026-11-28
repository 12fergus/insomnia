# Insomnia

Insomnia is a small Windows 10/11 tray app that keeps your PC from going to sleep for a period you choose: 30 minutes to 24 hours, a custom length, or until you stop it. When the time is up, Windows power management takes over again.

It never changes power plans, registry power settings or sleep configuration. It holds a temporary `SetThreadExecutionState` request, the same mechanism video players use, and releases it when the session ends or the app exits. If the app crashes, Windows drops the request on its own. It does not block sleep, shutdown or hibernate when you trigger them yourself.

## Install

You do not need .NET installed for any of these.

| Option | How |
| --- | --- |
| Installer | Run `Insomnia-1.0.0-win-x64-setup.exe`. It installs for your user only, into `%LOCALAPPDATA%\Programs\Insomnia`, with no admin prompt. |
| Portable | Unzip `Insomnia-1.0.0-win-x64-portable.zip` anywhere and run `Insomnia.exe`. |
| Single file | Run `artifacts\publish\win-x64\Insomnia.exe` straight after building. |

The executable is not code-signed, so SmartScreen may show "Windows protected your PC". Click **More info → Run anyway**, or sign the file with your own certificate.

## Use

1. Pick a duration (preset or **Custom** hours and minutes, up to 168 h).
2. Optionally tick **Keep the display on**. If it's off, only sleep is blocked and the monitor can still turn off.
3. Click **Start session**. The status turns green and the countdown starts.
4. While a session is running you can **+30 min**, **+1 hour** or **Stop session**. You can switch the display option mid-session.

**Tray icon:** a green moon means active, a gray moon means inactive. Hover over it to see the remaining time. Left-click opens the window. Right-click gives the quick menu: 1/2/5/10 hours, indefinitely, stop, exit. Picking a tray duration while a session runs restarts it with the new length.

**Notifications** appear when a session starts, at five minutes left, when it ends and when you stop it. You can turn them off in Settings. Power-management errors are always shown, because they mean your PC may sleep after all.

### Settings

| Setting | Effect |
| --- | --- |
| Launch with Windows | Adds `HKCU\...\CurrentVersion\Run\Insomnia`. It only opens the app at sign-in and never starts a session. |
| Start minimized | Starts in the tray (or minimized to the taskbar if tray minimizing is off). |
| Remember last selected duration | Restores your last preset or custom value. |
| Keep the display on by default | Initial state of the display checkbox. |
| Show notifications | Turns notifications on or off. Error notifications always show. |
| Keep running in the tray when closed | Closing the window hides it instead of exiting. |
| Minimize to the system tray | Minimizing hides the window to the tray. |
| Always show the tray icon next to the clock | On Windows 11, keeps the moon icon out of the ^ overflow area. |
| Theme | System, Light or Dark. System follows the Windows app theme live. |

Settings are stored in `%APPDATA%\Insomnia\settings.json`. If that file is damaged, it is backed up as `settings.corrupt-<timestamp>.json` and replaced with defaults. Errors are logged to `%APPDATA%\Insomnia\error.log`.

### Behaviour details

- **Timekeeping:** remaining time is computed from the system's monotonic tick count, not by counting timer ticks. Changing the system clock or time zone does not shorten or extend a session. Only the displayed start and end times shift.
- **Sleep and resume:** if you put the PC to sleep yourself during a session, time spent asleep counts. On resume, a session that is past its end time stops immediately. Otherwise the request is re-applied.
- **One instance:** launching Insomnia again brings the running window to the front.

## Build from source

Requirements: Windows 10/11 x64, the [.NET 8 SDK](https://dotnet.microsoft.com/download) or newer, and optionally [Inno Setup 6](https://jrsoftware.org/isinfo.php) for the installer (`winget install JRSoftware.InnoSetup`).

```powershell
.\build.ps1                 # restore, build, test, publish exe, portable zip, installer
.\build.ps1 -SkipInstaller  # without Inno Setup
.\build.ps1 -SkipTests
```

If script execution is blocked, run it once with `powershell -ExecutionPolicy Bypass -File .\build.ps1`.

Output:

```
artifacts\publish\win-x64\Insomnia.exe                         self-contained single file
artifacts\portable\Insomnia-1.0.0-win-x64-portable.zip
artifacts\installer\Insomnia-1.0.0-win-x64-setup.exe
```

Manual equivalents:

```powershell
dotnet build Insomnia.sln -c Release
dotnet test  Insomnia.sln -c Release
dotnet publish src\Insomnia.App\Insomnia.App.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
```

The manual Windows test pass is in [docs/MANUAL_TEST_CHECKLIST.md](docs/MANUAL_TEST_CHECKLIST.md). To check that the power request is active, run `powercfg /requests` in an admin terminal. `Insomnia.exe` should be listed under `SYSTEM` (and `DISPLAY` when the display option is on).

## Uninstall

Use **Settings → Apps → Insomnia → Uninstall**, or delete the portable folder. Turn off **Launch with Windows** first if you used the portable version. The installer's uninstaller removes the startup entry itself. To remove your settings too, delete `%APPDATA%\Insomnia`.
