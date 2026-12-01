using System.IO;

namespace ProductivityStopwatch;

public static class Paths
{
    /// <summary>%APPDATA%\ProductivityStopwatch, or PRODUCTIVITY_STOPWATCH_DATA if set (handy for testing).</summary>
    public static string DataDir =>
        Environment.GetEnvironmentVariable("PRODUCTIVITY_STOPWATCH_DATA") is { Length: > 0 } d ? d
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ProductivityStopwatch");
}
