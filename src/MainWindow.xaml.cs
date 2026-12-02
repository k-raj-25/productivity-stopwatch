using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace ProductivityStopwatch;

public partial class MainWindow : Window
{
    private readonly AppSettings _settings;
    private readonly StopwatchEngine _engine = new();
    private readonly DispatcherTimer _tick;
    private readonly MiniCard _card;
    private readonly History _history = History.Load();
    private HistoryWindow? _historyWindow;
    private readonly DispatcherTimer _focusCheck;
    private bool _closing;

    public MainWindow(AppSettings settings)
    {
        _settings = settings;
        InitializeComponent();

        if (settings.MainLeft is double l && settings.MainTop is double t && AppSettings.IsOnScreen(l, t, Width, Height))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = l;
            Top = t;
        }

        _card = new MiniCard(_engine, settings, RestoreFromCard);
        BuildSwatches();
        TaskBox.Text = settings.TaskTitle ?? "";

        _engine.StateChanged += RefreshState;
        _engine.SessionEnded += (start, duration) => _history.Add(_settings.TaskTitle, start, duration);
        _tick = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        _tick.Tick += (_, _) => RefreshTime();
        _tick.Start();

        SourceInitialized += (_, _) => Themes.ApplyTitleBar(this);
        StateChanged += OnWindowStateChanged;
        // Switching to another app: show the floating card. Coming back: hide it.
        // The short delay lets focus settle, so moving to the History window doesn't flash the card.
        _focusCheck = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(150) };
        _focusCheck.Tick += (_, _) => OnFocusSettled();
        Activated += (_, _) => OnAppWindowActivated();
        Deactivated += (_, _) => { _focusCheck.Stop(); _focusCheck.Start(); };
        Closing += (_, _) => { _closing = true; _focusCheck.Stop(); SaveBeforeExit(); };
        Closed += (_, _) => { _settings.Save(); _card.Close(); };

        RefreshState();
    }

    // ---------- Stopwatch buttons ----------
    private void OnStart(object sender, RoutedEventArgs e) => _engine.Start();
    private void OnPause(object sender, RoutedEventArgs e) => _engine.Pause();
    private void OnStop(object sender, RoutedEventArgs e) => _engine.Stop();
    private void OnReset(object sender, RoutedEventArgs e) => _engine.Reset();

    private void OnTaskChanged(object sender, TextChangedEventArgs e)
    {
        _settings.TaskTitle = TaskBox.Text.Trim();
        TaskPlaceholder.Visibility = TaskBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        _card.SetTaskTitle(_settings.TaskTitle);
    }

    private void OnTaskKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Escape)
        {
            Keyboard.ClearFocus();
            FocusManager.SetFocusedElement(this, this);
            _settings.Save();
            e.Handled = true;
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (TaskBox.IsKeyboardFocusWithin) return; // let the user type freely in the task title
        switch (e.Key)
        {
            case Key.Space: _engine.Toggle(); e.Handled = true; break;
            case Key.S: _engine.Stop(); e.Handled = true; break;
            case Key.R: _engine.Reset(); e.Handled = true; break;
        }
    }

    private void RefreshTime()
    {
        var t = _engine.Elapsed;
        TimeMain.Text = StopwatchEngine.FormatMain(t);
        TimeFraction.Text = StopwatchEngine.FormatFraction(t);
        _card.UpdateTime(t);
    }

    private void RefreshState()
    {
        var s = _engine.State;
        StartBtn.Content = s == StopwatchState.Paused ? "Resume" : s == StopwatchState.Stopped ? "New" : "Start";
        StartBtn.IsEnabled = s != StopwatchState.Running;
        PauseBtn.IsEnabled = s == StopwatchState.Running;
        StopBtn.IsEnabled = s is StopwatchState.Running or StopwatchState.Paused;
        ResetBtn.IsEnabled = s != StopwatchState.Ready;

        StatusText.Text = s switch
        {
            StopwatchState.Running => "Running",
            StopwatchState.Paused => "Paused",
            StopwatchState.Stopped => "Stopped · final time",
            _ => "Ready",
        };
        StatusDot.SetResourceReference(Shape.FillProperty, s switch
        {
            StopwatchState.Running => "AccentBrush",
            StopwatchState.Stopped => "StopBrush",
            _ => "SubTextBrush",
        });
        RefreshTime();
        _card.UpdateState(s);
    }

    // ---------- Themes ----------
    private void BuildSwatches()
    {
        SwatchPanel.Children.Clear();
        foreach (var theme in Themes.All)
        {
            bool selected = theme.Name == Themes.Find(_settings.Theme).Name;
            var swatch = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Margin = new Thickness(4, 0, 0, 0),
                Cursor = Cursors.Hand,
                ToolTip = theme.Name,
                BorderThickness = new Thickness(selected ? 2 : 1),
                Padding = new Thickness(selected ? 2 : 0),
                Child = new Border
                {
                    CornerRadius = new CornerRadius(11),
                    Background = new LinearGradientBrush(
                        ((SolidColorBrush)Themes.Brush(theme.Bg)).Color,
                        ((SolidColorBrush)Themes.Brush(theme.Accent)).Color, 45),
                },
            };
            swatch.SetResourceReference(Border.BorderBrushProperty, selected ? "TextBrush" : "LineBrush");
            swatch.MouseLeftButtonUp += (_, _) => SelectTheme(theme.Name);
            SwatchPanel.Children.Add(swatch);
        }
        ThemeName.Text = Themes.Find(_settings.Theme).Name;
    }

    private void SelectTheme(string name)
    {
        _settings.Theme = name;
        Themes.Apply(name);
        BuildSwatches();
        Themes.ApplyTitleBar(this);
        if (_historyWindow != null) Themes.ApplyTitleBar(_historyWindow);
        _settings.Save();
    }

    private void OnHistory(object sender, RoutedEventArgs e)
    {
        if (_historyWindow == null)
        {
            _historyWindow = new HistoryWindow(_history) { Owner = this };
            _historyWindow.SourceInitialized += (_, _) => Themes.ApplyTitleBar(_historyWindow);
            _historyWindow.Closed += (_, _) => _historyWindow = null;
            _historyWindow.Activated += (_, _) => OnAppWindowActivated();
            _historyWindow.Deactivated += (_, _) => { _focusCheck.Stop(); _focusCheck.Start(); };
            _historyWindow.Show();
        }
        else _historyWindow.Activate();
    }

    // ---------- Minimize <-> floating card ----------
    private void OnWindowStateChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Minimized) _card.ShowCard();
        else _card.Hide();
    }

    // ---------- Another app in front <-> floating card ----------
    private void OnAppWindowActivated()
    {
        _focusCheck.Stop();
        if (WindowState != WindowState.Minimized) _card.Hide();
    }

    private void OnFocusSettled()
    {
        _focusCheck.Stop();
        if (_closing || !IsVisible || WindowState == WindowState.Minimized) return;
        if (ForegroundIsOurs()) return;   // still in one of our own windows (History, a message box)
        _card.ShowCard();   // the card is ShowActivated=False, so the other app keeps focus
    }

    private bool ForegroundIsOurs()
    {
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        GetWindowThreadProcessId(fg, out uint pid);
        return pid == (uint)Environment.ProcessId && fg != new WindowInteropHelper(_card).Handle;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    private void RestoreFromCard()
    {
        _card.Hide();
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    public void SaveBeforeExit()
    {
        _engine.EndLiveSession();
        SaveWindowPosition();
        _settings.Save();
    }

    private void SaveWindowPosition()
    {
        var r = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
        if (!r.IsEmpty)
        {
            _settings.MainLeft = r.Left;
            _settings.MainTop = r.Top;
        }
    }
}
