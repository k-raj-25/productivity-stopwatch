using System.Windows;

namespace ProductivityStopwatch;

public partial class App : Application
{
    /// <summary>Set by a second launch of the app (see Program): show the main window.</summary>
    public EventWaitHandle? ShowRequest { get; init; }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var settings = AppSettings.Load();
        Themes.Apply(settings.Theme);
        var main = new MainWindow(settings);
        MainWindow = main;
        main.Show();
        // Windows sign-out / shutdown: save the running session before we're killed.
        SessionEnding += (_, _) => main.SaveBeforeExit();
        // An unexpected error: save the running session before the app closes.
        DispatcherUnhandledException += (_, _) => main.SaveBeforeExit();
        if (ShowRequest is { } wake)
            new Thread(() =>
            {
                while (wake.WaitOne())
                    try { Dispatcher.Invoke(main.BringToFront); } catch { return; }
            }) { IsBackground = true }.Start();
        Updater.StartInBackground();
    }
}
