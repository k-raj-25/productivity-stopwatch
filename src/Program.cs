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

        // One copy at a time: two copies would each save their own list and overwrite each other's sessions.
        // A second launch just brings the running copy to the front.
        using var single = new Mutex(true, @"Local\ProductivityStopwatch", out bool first);
        using var showRequest = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\ProductivityStopwatch.Show");
        if (!first)
        {
            showRequest.Set();
            return;
        }

        var app = new App { ShowRequest = showRequest };
        app.InitializeComponent();
        app.Run();
        GC.KeepAlive(single);
    }
}
