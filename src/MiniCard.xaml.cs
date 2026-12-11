using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ProductivityStopwatch;

/// <summary>Small, draggable, always-on-top card shown while the main window is minimized.</summary>
public partial class MiniCard : Window
{
    private readonly StopwatchEngine _engine;
    private readonly AppSettings _settings;
    private readonly Action _restore;
    private readonly DispatcherTimer _keepOnTop;

    public MiniCard(StopwatchEngine engine, AppSettings settings, Action restore)
    {
        _engine = engine;
        _settings = settings;
        _restore = restore;
        InitializeComponent();

        SourceInitialized += (_, _) => MakeToolWindow();
        // Other apps can grab the top-most slot (e.g. another always-on-top window); quietly take it back.
        _keepOnTop = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        _keepOnTop.Tick += (_, _) => ReassertTopmost();
    }

    public void ShowCard()
    {
        if (IsVisible) return;
        Show();               // first Show measures SizeToContent so ActualWidth is known
        PlaceCard();
        ReassertTopmost();
        _keepOnTop.Start();
    }

    public new void Hide()
    {
        _keepOnTop.Stop();
        base.Hide();
    }

    private void PlaceCard()
    {
        double w = ActualWidth, h = ActualHeight;
        if (_settings.CardLeft is double l && _settings.CardTop is double t && AppSettings.IsOnScreen(l, t, w, h))
        {
            Left = l;
            Top = t;
        }
        else
        {
            var wa = SystemParameters.WorkArea;   // default: top-right of the primary screen
            Left = wa.Right - w - 8;
            Top = wa.Top + 8;
        }
    }

    public void SetTaskTitle(string? title)
    {
        TaskText.Text = title ?? "";
        TaskText.ToolTip = string.IsNullOrEmpty(title) ? null : title;
        TaskText.Visibility = string.IsNullOrEmpty(title) ? Visibility.Collapsed : Visibility.Visible;
    }

    public void SetSession(SessionType? session) =>
        SessionChip.Content = session is null ? null : AchievementUi.Chip(session);

    /// <summary>Shows "8 min to Work 25 h" with the badge and a bar, or hides the row (next = null).</summary>
    public void SetNudge(Unlock? next, double fraction, string text)
    {
        if (next is null)
        {
            NudgeRow.Visibility = Visibility.Collapsed;
            _nudgeKey = null;
            return;
        }
        var key = $"{next.Key}/{next.Tier}";
        if (key != _nudgeKey)
        {
            NudgeBadge.Content = AchievementUi.Badge(next.Key, next.Tier, 20);
            _nudgeKey = key;
        }
        NudgeBar.Content = AchievementUi.Bar(fraction, AchievementText.Color(next.Key), 4);
        NudgeText.Text = text;
        NudgeRow.Visibility = Visibility.Visible;
    }
    private string? _nudgeKey;

    public void UpdateTime(TimeSpan t)
    {
        if (IsVisible) TimeText.Text = StopwatchEngine.FormatMain(t);
    }

    public void UpdateState(StopwatchState s)
    {
        ToggleBtn.Content = s == StopwatchState.Running ? "" : ""; // pause : play
        StatusDot.SetResourceReference(Shape.FillProperty, s switch
        {
            StopwatchState.Running => "AccentBrush",
            StopwatchState.Stopped => "StopBrush",
            _ => "SubTextBrush",
        });
    }

    private void OnCardMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            _restore();
            return;
        }
        try { DragMove(); } catch (InvalidOperationException) { return; }
        _settings.CardLeft = Left;
        _settings.CardTop = Top;
        _settings.Save();
    }

    private void OnToggle(object sender, RoutedEventArgs e) => _engine.Toggle();
    private void OnRestore(object sender, RoutedEventArgs e) => _restore();
    private void OnStop(object sender, RoutedEventArgs e) => _engine.Stop();
    private void OnReset(object sender, RoutedEventArgs e) => _engine.Reset();
    private void OnExit(object sender, RoutedEventArgs e) => Application.Current.MainWindow?.Close();

    // ---------- Win32 helpers ----------
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080;
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr value);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    /// <summary>Keeps the card out of Alt+Tab.</summary>
    private void MakeToolWindow()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var style = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64() | WS_EX_TOOLWINDOW;
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(style));
    }

    private void ReassertTopmost()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd != IntPtr.Zero)
            SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }
}
