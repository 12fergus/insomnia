# Manual Windows integration test checklist

Run on a real Windows 10 and Windows 11 machine with the published `Insomnia.exe`. Use an **admin** terminal for `powercfg /requests`. Shortening the Windows sleep timeout to 1–2 minutes (Settings → System → Power) makes the sleep tests practical. Restore it afterwards.

## Install / launch
- [ ] Fresh machine without the .NET runtime: the single-file exe starts.
- [ ] Installer runs without a UAC prompt, creates a Start menu entry and launches the app.
- [ ] Portable zip: extract, run, works the same.
- [ ] Starting a second copy brings the existing window to the front. Only one tray icon.

## Power management
- [ ] Inactive: `powercfg /requests` does not list Insomnia.
- [ ] 30-min session, display option off: listed under **SYSTEM** only. With the sleep timeout at 1 min, the PC does not sleep and the monitor turns off on schedule.
- [ ] Display option on: listed under **SYSTEM** and **DISPLAY**. Monitor stays on.
- [ ] Toggling the display option mid-session updates `powercfg /requests` within seconds. The countdown is unaffected.
- [ ] Stop session: Insomnia disappears from `powercfg /requests`. The PC sleeps at the normal timeout.
- [ ] Custom 1-minute session expires: request released, "session ended" notification shown, status gray.
- [ ] Exit from the tray during a session: request released.
- [ ] End the process in Task Manager during a session: Windows drops the request (`powercfg /requests` is clean).
- [ ] Start/Sleep from the Start menu during a session: the PC goes to sleep (Insomnia does not block it).
- [ ] Shutdown or sign-out during a session: not blocked, no "app is preventing shutdown" screen.

## Timer
- [ ] Countdown updates every second without skipping, in HH:mm:ss.
- [ ] Unlimited: shows elapsed time, "Until stopped", no extend buttons.
- [ ] +30 min / +1 hour change the remaining time and end time.
- [ ] Change the system time by +2 h during a session (Settings → Time → set manually): remaining time unchanged. Start and end times shift by 2 h.
- [ ] Change the time zone: same as above.
- [ ] 10-min session, sleep the PC manually, wake after 15 min: the session ends immediately on resume.
- [ ] 60-min session, sleep 5 min, wake: about 55 min left, request re-applied (check `powercfg /requests`).
- [ ] Minimized or hidden to the tray for the whole session: still expires on time.

## Tray and notifications
- [ ] Green tray icon when active, gray when inactive. Tooltip shows status and remaining time.
- [ ] Every tray menu item works. "Stop current session" is disabled when inactive.
- [ ] Left-click on the tray icon opens the window.
- [ ] Notifications: start, five minutes remaining (30-min session), expired, manually stopped.
- [ ] Notifications off in Settings: none appear except errors.
- [ ] Windows Focus Assist / Do Not Disturb: notifications are suppressed by Windows (expected).

## Window behaviour
- [ ] Close button with "keep running in tray" on: window hides, one-time hint shown, session continues.
- [ ] Same setting off: closing exits the app and releases the request.
- [ ] Minimize with "minimize to tray" on: window hides. Off: it goes to the taskbar.
- [ ] Start disabled while active. Stop and extend disabled while inactive. Presets disabled while active.
- [ ] Custom: `0 h 0 m`, `0 h 75 m` and `200 h` show an error and Start is disabled. Letters can't be typed.
- [ ] Keyboard: Tab through every control, Space toggles chips and checkboxes, Enter starts a session, Alt+H / Alt+M focus the custom fields.
- [ ] Narrator reads the status, countdown and button names.
- [ ] 100 %, 150 % and 200 % display scaling: layout is sharp and nothing is clipped.

## Settings
- [ ] Launch with Windows on: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\Insomnia` = `"<path>\Insomnia.exe" --startup`. After sign-out and sign-in the app opens and **no session is active**.
- [ ] Launch with Windows off: the value is removed.
- [ ] Start minimized: the app starts in the tray only.
- [ ] Remember last duration: restart the app and the last preset or custom value is selected.
- [ ] Theme Light, Dark and System. System follows a Windows theme change live. Dark title bar in dark mode.
- [ ] Corrupt `%APPDATA%\Insomnia\settings.json` by hand: the app starts with defaults, shows a "Settings were reset" notification and keeps a `settings.corrupt-*.json` backup.
- [ ] Make `settings.json` read-only and change a setting: an error appears in the Settings window and the app keeps running.

## Uninstall
- [ ] Uninstall while running: the installer asks to close Insomnia.
- [ ] After uninstall: the startup registry value is gone and the program folder is removed. `%APPDATA%\Insomnia` remains by design.
