# Productivity Stopwatch

A small Windows stopwatch (C# / WPF on .NET 8).

**Website and downloads:** https://idyllic-cannoli-3deff1.netlify.app/

## Open it
- Double-click **Productivity Stopwatch** on the Desktop or in the Start menu, or
- run `app\ProductivityStopwatch.exe`.

## Use it
- **Start / Pause / Stop / Reset.** Pause keeps the time so Start resumes it. Stop ends the session and keeps the final time on screen; the next Start (shown as "New") begins from zero. Reset clears to zero at any time.
- Keys: `Space` start/pause, `S` stop, `R` reset.
- **One window, three tabs:** **Timer**, **History** and **Settings**. Nothing opens in a separate window (apart from the floating card below).
- **Task title (optional):** type what you're working on in the box above the timer, or pick a saved title from its dropdown (the arrow, or the `Down` key). Click **Save** in the box to keep a new title for next time. It shows at the top of the floating card and is saved with the session.
- **History tab:** every session is saved when you press Stop, Reset a running/paused timer, or close the app (sessions under 1 second are ignored). It shows today's and the last 7 days' totals and sessions grouped by day; delete single entries, or clear all (you confirm in a bar at the top of the window).
- **Settings tab:** pick a theme (Midnight, Daylight, Forest, Sunset, Ocean, Paper), and add or remove saved titles.
- **Floating card:** minimize the window, or click into another app, and a small always-on-top card appears (it hides again when you come back to the full window). Drag it anywhere; it stays there over other apps. Its buttons pause/resume and reopen the full window. Double-click it to reopen too, or right-click for Stop, Reset and Exit.

The theme, task title, saved titles and card position are saved in `%APPDATA%\ProductivityStopwatch\settings.json`; the history is in `history.json` in the same folder. Set `PRODUCTIVITY_STOPWATCH_DATA` to another folder to keep test data separate.

## Code layout
- `src/`: the Windows app (WPF), which the Windows installer ships.
- `avalonia/`: the same app in Avalonia, which ships on Mac.
- `shared/`: the stopwatch, history and achievements logic, compiled into both apps. Change it once here.
- `tests/`: tests for `shared/`. Run `dotnet test tests`; the release workflow runs them before every build.

## Release a new version
Releases are built and published by GitHub Actions (`.github/workflows/release.yml`).

1. Merge your changes into `main`.
2. Tag the version and push the tag:
   ```powershell
   git checkout main; git pull
   git tag v1.1.0
   git push origin v1.1.0
   ```
3. Wait about 10 minutes, then check the **Actions** tab. When the "Release" run is green, the new version is on the **Releases** page.

That release has `ProductivityStopwatch-Setup.exe` (Windows), `ProductivityStopwatch.dmg` (Apple Silicon Macs) and `ProductivityStopwatch-Intel.dmg` (Intel Macs). The website's download buttons always point at the newest release, so nothing on the site needs changing.

**Windows updates itself.** Each time the app opens it checks the newest GitHub release, downloads it in the background, and installs it quietly after the app is closed. The next launch is the new version. On Mac, the app shows "Update available" with a button to the download page (at most once every 3 days); Mac users drag the new version into Applications.

Use a higher version number each time (`v1.1.0`, `v1.1.1`, `v1.2.0` ...). The tag sets the version, so there's no version number to edit in the code.

**Moving from v1.0.2 and earlier:** those were installed with the old Inno Setup installer, which can't update itself. People on those versions download the new installer from the website once. When the new version first starts, it removes the old copy (history and settings in `%APPDATA%\ProductivityStopwatch` are kept).

The installer isn't code-signed, so Windows SmartScreen may show "Windows protected your PC": click **More info > Run anyway**. Updates after that don't show this.

To build the installer on your own PC instead (needs the .NET 8 SDK):
```powershell
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1 -Version 1.1.0
```

## Rebuild after changing code
```powershell
dotnet publish src -c Release -o app
```
