using Avalonia;

namespace ProductivityStopwatch;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // One copy at a time: two copies would each save their own list and overwrite each other's sessions.
        using var single = new Mutex(true, @"Local\ProductivityStopwatch", out bool first);
        if (!first) return;
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        GC.KeepAlive(single);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
}
