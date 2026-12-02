# Productivity Stopwatch

A small Windows stopwatch (C# / WPF on .NET 8).

**Website and downloads:** https://idyllic-cannoli-3deff1.netlify.app/

## Open it
- Double-click **Productivity Stopwatch** on the Desktop or in the Start menu, or
- run `app\ProductivityStopwatch.exe`.

## Use it
- **Start / Pause / Stop / Reset.** Pause keeps the time so Start resumes it. Stop ends the session and keeps the final time on screen; the next Start (shown as "New") begins from zero. Reset clears to zero at any time.
- Keys: `Space` start/pause, `S` stop, `R` reset.
- **Task title (optional):** type what you're working on in the box above the timer. It shows at the top of the floating card and is saved with the session.
- **History:** every session is saved when you press Stop, Reset a running/paused timer, or close the app (sessions under 1 second are ignored). Click **History** to see today's and the last 7 days' totals, sessions grouped by day, delete single entries, or clear all.
- **Themes:** click a colour dot in the top-right (Midnight, Daylight, Forest, Sunset, Ocean, Paper).
- **Floating card:** minimize the window, or click into another app, and a small always-on-top card appears (it hides again when you come back to the full window). Drag it anywhere; it stays there over other apps. Its buttons pause/resume and reopen the full window. Double-click it to reopen too, or right-click for Stop, Reset and Exit.

The theme, task title and card position are saved in `%APPDATA%\ProductivityStopwatch\settings.json`; the history is in `history.json` in the same folder. Set `PRODUCTIVITY_STOPWATCH_DATA` to another folder to keep test data separate.

## Share it (installer)
`dist\ProductivityStopwatch-Setup-1.0.2.exe` is a standalone installer for 64-bit Windows 10/11. It needs no .NET and no admin rights, installs per user, adds Start menu (and optional Desktop / start-at-sign-in) shortcuts, and appears in Settings > Apps for uninstalling. The installer isn't code-signed, so Windows SmartScreen may show "Windows protected your PC": click **More info > Run anyway**.

Rebuild the installer (needs Inno Setup 6: `winget install JRSoftware.InnoSetup`); bump the version in `src\ProductivityStopwatch.csproj` and `installer\ProductivityStopwatch.iss` first:
```powershell
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1
```

## Rebuild after changing code
```powershell
dotnet publish src -c Release -o app
```
