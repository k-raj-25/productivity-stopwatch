using System.Diagnostics;
using System.IO;
using Microsoft.Win32;
using Velopack;
using Velopack.Sources;

namespace ProductivityStopwatch;

/// <summary>
/// Keeps the app up to date from GitHub Releases. On launch it checks for a newer version,
/// downloads it in the background, and has it installed silently once the app is closed,
/// so the next launch is the new version. Nothing happens when the app isn't installed
/// through the Velopack installer (for example when run from Visual Studio).
/// </summary>
public static class Updater
{
    private const string RepoUrl = "https://github.com/k-raj-25/productivity-stopwatch";

    // AppId of the old Inno Setup installer (installer/ProductivityStopwatch.iss, up to v1.0.2).
    private const string OldUninstallKey =
        @"Software\Microsoft\Windows\CurrentVersion\Uninstall\{7C2E4A61-5B1F-4C3E-9A8D-2F6B1E0D4C71}_is1";

    public static void StartInBackground() => _ = Task.Run(RunAsync);

    private static async Task RunAsync()
    {
        try
        {
            var mgr = new UpdateManager(new GithubSource(RepoUrl, null, false));
            if (!mgr.IsInstalled) return;

            RemoveOldInnoInstall();

            var update = await mgr.CheckForUpdatesAsync().ConfigureAwait(false);
            if (update is null) return;

            await mgr.DownloadUpdatesAsync(update).ConfigureAwait(false);
            // Waits for this app to exit, then installs the update silently without relaunching.
            mgr.WaitExitThenApplyUpdates(update.TargetFullRelease, silent: true, restart: false);
        }
        catch (Exception ex)
        {
            // No network, GitHub down, etc. Try again on the next launch.
            Debug.WriteLine($"Update check failed: {ex}");
        }
    }

    /// <summary>
    /// People who installed v1.0.2 or earlier have a copy from the old Inno Setup installer.
    /// Once the new version is installed, remove that copy quietly so there is only one
    /// Productivity Stopwatch in the Start menu and in Settings > Apps.
    /// Only per-user installs are removed; an all-users install would need admin rights.
    /// The saved history and settings in %APPDATA% are not touched by either installer.
    /// </summary>
    private static void RemoveOldInnoInstall()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(OldUninstallKey);
            if (key?.GetValue("UninstallString") is not string cmd || cmd.Length == 0) return;
            var exe = cmd.Trim().Trim('"');
            if (!File.Exists(exe)) return;
            Process.Start(new ProcessStartInfo(exe, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            });
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Removing the old install failed: {ex}");
        }
    }
}
