namespace ProductivityStopwatch;

public static class Paths
{
    /// <summary>
    /// Where settings.json and history.json live, or PRODUCTIVITY_STOPWATCH_DATA if set (handy for testing).
    /// Windows: %APPDATA%\ProductivityStopwatch (the same folder the WPF version used, so history carries over).
    /// macOS:   ~/Library/Application Support/ProductivityStopwatch
    /// </summary>
    public static string DataDir
    {
        get
        {
            if (Environment.GetEnvironmentVariable("PRODUCTIVITY_STOPWATCH_DATA") is { Length: > 0 } d) return d;
            if (OperatingSystem.IsMacOS())
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                                    "Library", "Application Support", "ProductivityStopwatch");
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ProductivityStopwatch");
        }
    }
}
