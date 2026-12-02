using System.Windows;

namespace ProductivityStopwatch;

public partial class App : Application
{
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
        Updater.StartInBackground();
    }
}
