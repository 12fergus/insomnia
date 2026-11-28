# Insomnia: notes for agents and contributors

WPF (.NET 8, MVVM) tray app that temporarily blocks automatic system sleep with `SetThreadExecutionState`. Windows 10/11 x64, no admin rights, no NuGet dependencies in the app.

## Layout

```
src/Insomnia.Core/          net8.0, platform-neutral, fully unit-tested
  Models/                   AppSettings, DurationPreset, SessionSnapshot, enums
  Native/                   INativePowerApi + Kernel32PowerApi (P/Invoke), ExecutionStateFlags
  Services/                 PowerManagementService, SessionService, CountdownService, SettingsService,
                            NotificationService, IClock, ITickSource, IStartupService
  Helpers/                  DurationValidator, TimeFormatter
src/Insomnia.App/           net8.0-windows, WPF + WinForms NotifyIcon only
  App.xaml.cs               composition root (manual DI), lifetime, SystemEvents, shutdown
  Views/ ViewModels/ Commands/ Helpers/ Services/ (TrayIconService, StartupService) Resources/
tests/Insomnia.Core.Tests/  xUnit, fakes in Fakes/Fakes.cs
installer/Insomnia.iss      Inno Setup 6, per-user
build.ps1                   build → test → single-file publish → zip → installer
tools/make_icons.py         regenerates icons (Pillow)
```

## Invariants: do not break these

1. **One thread owns the execution state.** Every `SetThreadExecutionState` call goes through `PowerManagementService`'s dedicated worker thread, set and clear alike. Never P/Invoke from anywhere else.
2. **Active means Windows accepted the request.** `SessionService` changes to `Active` only after `Apply` succeeds. Any failure ends in `Inactive` plus a `PowerError` event. A failed mode switch keeps the previous mode, because Windows leaves the old state in place.
3. **Time is computed, not counted.** Remaining time = duration − (monotonic now − monotonic start). Ticks (`ITickSource`, 250 ms) only trigger `Evaluate()`. `IClock.MonotonicMilliseconds` is `Environment.TickCount64` (GetTickCount64). It ignores wall-clock changes and includes time spent asleep. Wall-clock time is used only to display start and end times.
4. **No permanent system changes.** No power-plan, powercfg or registry power edits. The only registry write is the opt-in HKCU Run value.
5. **Never override the user.** Suspend events are not handled. Session ending (sign-out or shutdown) releases everything and never cancels.
6. **Sign-in launch never starts a session.**
7. **Events from `SessionService` arrive on pool threads.** View models marshal through `IUiDispatcher`. `NotifyIcon` is touched only on the UI thread.

## Conventions

- C# latest, nullable enabled (nullable warnings are errors), file-scoped namespaces.
- Core uses implicit usings. The App project disables them to avoid `System.Windows` / `System.Windows.Forms` ambiguity, so WinForms is imported as `using Forms = System.Windows.Forms;` only in `TrayIconService`.
- Theme brushes live in `Resources/Themes/{Light,Dark}.xaml` and are always used through `DynamicResource`. Don't add an implicit app-level `TextBlock` style: it leaks into control templates.
- Keep logic in Core where it can be tested. View models stay thin.
- Settings changes use `record with { }` through `ISettingsService.Update`.

## Commands

```powershell
dotnet build Insomnia.sln -c Release
dotnet test Insomnia.sln -c Release
.\build.ps1 [-SkipTests] [-SkipInstaller]
```

The WPF project builds only on Windows: the WindowsDesktop targeting pack comes from NuGet with `EnableWindowsTargeting`, and a real run needs Windows. Core and its tests build anywhere.

## Implementation phases (status)

1. Project initialization and architecture — done
2. Power management service — done (tested with fake native API, incl. same-thread and failure cases)
3. Session management and countdown — done
4. WPF UI and MVVM — done
5. Tray and notifications — done
6. Settings and startup integration — done
7. Automated tests — done (see tests/); manual pass: docs/MANUAL_TEST_CHECKLIST.md
8. Publishing and installer — build.ps1 + installer/Insomnia.iss
