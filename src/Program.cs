using Velopack;

namespace ProductivityStopwatch;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        // Must run first: Velopack uses it to handle install, update and uninstall hooks,
        // and exits straight away when the app was started only for one of those.
        VelopackApp.Build().Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
