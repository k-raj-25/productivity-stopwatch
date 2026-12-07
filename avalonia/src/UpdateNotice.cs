using System.Net.Http;
using System.Reflection;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Threading;

namespace ProductivityStopwatch;

/// <summary>
/// Mac has no automatic updates (that needs Apple signing). Instead, on launch the app looks at the
/// newest GitHub release and, if it's newer than this copy, offers to open the download page.
/// It asks at most once every 3 days so it doesn't nag. Any network problem is ignored silently.
/// Windows users get real auto-updates from the WPF app (src/Updater.cs), so this only runs on Mac.
/// </summary>
public static class UpdateNotice
{
    private const string LatestReleaseApi = "https://api.github.com/repos/k-raj-25/productivity-stopwatch/releases/latest";
    private const string DownloadPage = "https://idyllic-cannoli-3deff1.netlify.app/#download";
    private static readonly TimeSpan AskEvery = TimeSpan.FromDays(3);

    public static void CheckLater(MainWindow owner, AppSettings settings)
    {
        if (!OperatingSystem.IsMacOS()) return;
        if (settings.LastUpdatePrompt is DateTime last && DateTime.UtcNow - last < AskEvery) return;
        _ = CheckAsync(owner, settings);
    }

    private static async Task CheckAsync(MainWindow owner, AppSettings settings)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(3)); // let the window settle first
            var current = Assembly.GetEntryAssembly()?.GetName().Version;
            var latest = await FetchLatestVersionAsync();
            if (current is null || latest is null || latest <= Normalize(current)) return;

            await Dispatcher.UIThread.InvokeAsync(async () =>
            {
                settings.LastUpdatePrompt = DateTime.UtcNow;
                settings.Save();
                // Shown as a bar inside the main window, not a separate dialog.
                var go = await owner.AskInline(
                    $"Version {latest.ToString(3)} is available (you have {Normalize(current).ToString(3)}). Download it and drag it into Applications to replace this one. Your history is kept.",
                    "Download", noText: "Later", destructive: false);
                if (go) await owner.Launcher.LaunchUriAsync(new Uri(DownloadPage));
            });
        }
        catch
        {
            // Offline, GitHub rate limit, etc. Try again next launch.
        }
    }

    private static async Task<Version?> FetchLatestVersionAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("ProductivityStopwatch");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        using var doc = JsonDocument.Parse(await http.GetStringAsync(LatestReleaseApi));
        var tag = doc.RootElement.GetProperty("tag_name").GetString() ?? "";
        return Version.TryParse(tag.TrimStart('v', 'V').Split('-', '+')[0], out var v) ? Normalize(v) : null;
    }

    /// <summary>Treat 1.1 and 1.1.0 (and 1.1.0.0) as the same version.</summary>
    private static Version Normalize(Version v) => new(v.Major, v.Minor, Math.Max(v.Build, 0));
}
