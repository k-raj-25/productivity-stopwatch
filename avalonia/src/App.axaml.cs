using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;

namespace ProductivityStopwatch;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        // Segoe UI on Windows; the system font (San Francisco) everywhere else.
        Resources["UiFont"] = OperatingSystem.IsWindows() ? new FontFamily("Segoe UI Variable Text, Segoe UI") : FontFamily.Default;
        Resources["DisplayFont"] = OperatingSystem.IsWindows() ? new FontFamily("Segoe UI Variable Display, Segoe UI") : FontFamily.Default;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var settings = AppSettings.Load();
            Themes.Apply(settings.Theme);
            var main = new MainWindow(settings);
            desktop.MainWindow = main;
            desktop.ShutdownMode = Avalonia.Controls.ShutdownMode.OnMainWindowClose;
            // macOS Cmd+Q / Quit menu and Windows sign-out: save the running session first.
            desktop.ShutdownRequested += (_, _) => main.SaveBeforeExit();
            // An unexpected error: save the running session before the app closes.
            Avalonia.Threading.Dispatcher.UIThread.UnhandledException += (_, _) => main.SaveBeforeExit();
            main.Opened += (_, _) => UpdateNotice.CheckLater(main, settings);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
