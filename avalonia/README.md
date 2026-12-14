# Productivity Stopwatch (Windows + macOS)

The same stopwatch as the WPF app in the parent folder, rebuilt with [Avalonia](https://avaloniaui.net/) so one C# / .NET 8 codebase runs on Windows and macOS. The WPF app and its Windows installer are untouched.

Features: Start / Pause / Stop / Reset, `Space` / `S` / `R` shortcuts, six themes (Midnight, Daylight, Forest, Sunset, Ocean, Paper), optional task title with saved titles to pick from, Timer / History / Settings tabs in one window, remembered theme / task / window and card positions, and the always-on-top floating mini card when you minimize or switch to another app.

## Folder layout
| Path | What |
|---|---|
| `src/` | The app (Avalonia 11.3, .NET 8). `PlatformWindowing.cs` holds the small Windows / macOS native bits for the floating card. |
| `../shared/` | Logic used by both apps (stopwatch, history, achievements); compiled in from there. |
| `mac/build-mac.sh` | Mac build: `.app` bundles plus `dist/ProductivityStopwatch-<version>-mac-arm64.dmg` and `-mac-x64.dmg`. |
| `mac/Info.plist`, `mac/AppIcon-1024.png` | Mac bundle metadata and the Mini Timer icon (made into `AppIcon.icns` during the build). |

## Data
- Windows: `%APPDATA%\ProductivityStopwatch\` (the same folder as the WPF app, so your history carries over).
- macOS: `~/Library/Application Support/ProductivityStopwatch/`
- Set `PRODUCTIVITY_STOPWATCH_DATA` to another folder to keep test data separate.

## Run while developing
`dotnet run --project src` (Windows users get the WPF app from the parent folder; this one ships on Mac).

## Build on the Mac
1. Install the **.NET 8 SDK** for macOS (Apple Silicon installer: https://dotnet.microsoft.com/download/dotnet/8.0) and the command line tools: `xcode-select --install`.
2. In Terminal, from this folder:
   ```bash
   chmod +x mac/build-mac.sh
   ./mac/build-mac.sh            # both arm64 and x64; or ./mac/build-mac.sh arm64
   ```
3. The disk images land in `dist/`. Use the **arm64** one on Apple Silicon (M1 and later, including the MacBook Air), **x64** on Intel Macs.

## Opening on a Mac (unsigned app)
The app is not signed with an Apple Developer ID, so macOS treats it as from an "unidentified developer".
- **Built on the same Mac:** it opens normally; macOS only checks apps that were downloaded or copied in.
- **Copied from somewhere else** (download, AirDrop, email): open the `.dmg`, drag the app to Applications, then double-click it. macOS says it can't be opened. Go to **System Settings → Privacy & Security**, scroll down to the message about "Productivity Stopwatch", click **Open Anyway**, and confirm. You only do this once. (On macOS 14 and earlier, right-click the app → **Open** → **Open** also works.)
- Terminal alternative: `xattr -dr com.apple.quarantine "/Applications/Productivity Stopwatch.app"`

To remove the warning for everyone, the app needs a Developer ID signature and Apple notarization, which requires the Apple Developer Program ($99 / year).

## How the floating card behaves on each OS
- **Windows:** minimizing the window shows the card. It stays on top, isn't in Alt+Tab or the taskbar, and quietly re-takes the top spot if another always-on-top app grabs it.
- **macOS:** minimizing hides the window and shows the card as a floating panel that appears on every Space and over full-screen apps. While only the card is showing, the Dock icon is hidden (macOS only lets "accessory" apps float over another app's full-screen Space). The card's open button, a double-click, or right-click → Open full window brings the window and the Dock icon back.
