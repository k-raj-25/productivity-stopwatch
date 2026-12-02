using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;

namespace ProductivityStopwatch;

public partial class MainWindow : Window
{
    private readonly AppSettings _settings;
    private readonly StopwatchEngine _engine = new();
    private readonly DispatcherTimer _tick;
    private readonly MiniCard _card;
    private readonly History _history = History.Load();
    private HistoryWindow? _historyWindow;
    private bool _savedBeforeExit;
    private readonly DispatcherTimer _focusCheck;

    // Parameterless constructor for the XAML previewer only.
    public MainWindow() : this(new AppSettings()) { }

    public MainWindow(AppSettings settings)
    {
        _settings = settings;
        InitializeComponent();

        if (Placement.TryRestore(this, settings.MainLeft, settings.MainTop, new Size(Width, Height)))
            WindowStartupLocation = WindowStartupLocation.Manual;

        var tnum = new FontFeatureCollection { FontFeature.Parse("tnum") };
        TimeMain.FontFeatures = tnum;
        TimeFraction.FontFeatures = tnum;

        _card = new MiniCard(_engine, settings, RestoreFromCard, () => Close());
        BuildSwatches();
        TaskBox.Text = settings.TaskTitle ?? "";
        UpdateTaskPlaceholder();

        StartBtn.Click += (_, _) => _engine.Start();
        PauseBtn.Click += (_, _) => _engine.Pause();
        StopBtn.Click += (_, _) => _engine.Stop();
        ResetBtn.Click += (_, _) => _engine.Reset();
        HistoryBtn.Click += (_, _) => OpenHistory();
        TaskBox.TextChanged += (_, _) => OnTaskChanged();
        TaskBox.KeyDown += OnTaskKeyDown;
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
        // Clicking empty space takes focus out of the task box so the shortcuts work again.
        Root.PointerPressed += (_, _) => Root.Focus();

        _engine.StateChanged += RefreshState;
        _engine.SessionEnded += (start, duration) => _history.Add(_settings.TaskTitle, start, duration);
        _tick = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Render, (_, _) => RefreshTime());
        _tick.Start();

        Opened += (_, _) => Root.Focus();
        // Switching to another app: show the floating card. Coming back: hide it.
        // The short delay lets focus settle, so moving between our own windows
        // (History, a confirm dialog) doesn't flash the card.
        _focusCheck = new DispatcherTimer(TimeSpan.FromMilliseconds(150), DispatcherPriority.Background, (_, _) => OnFocusSettled());
        Activated += (_, _) => OnAppWindowActivated();
        Deactivated += (_, _) => { _focusCheck.Stop(); _focusCheck.Start(); };
        PositionChanged += (_, _) => RememberPosition();
        Closing += (_, _) => { _focusCheck.Stop(); SaveBeforeExit(); };
        Closed += (_, _) => { _settings.Save(); _card.Close(); _historyWindow?.Close(); };

        RefreshState();
    }

    // ---------- Task title & keyboard ----------
    private void OnTaskChanged()
    {
        _settings.TaskTitle = (TaskBox.Text ?? "").Trim();
        UpdateTaskPlaceholder();
        _card.SetTaskTitle(_settings.TaskTitle);
    }

    private void UpdateTaskPlaceholder() =>
        TaskPlaceholder.IsVisible = string.IsNullOrEmpty(TaskBox.Text);

    private void OnTaskKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is Key.Enter or Key.Escape)
        {
            Root.Focus();
            _settings.Save();
            e.Handled = true;
        }
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (TaskBox.IsKeyboardFocusWithin) return;      // let the user type freely in the task title
        if (e.KeyModifiers != KeyModifiers.None) return; // leave Cmd/Ctrl/Alt shortcuts to the system
        switch (e.Key)
        {
            case Key.Space: _engine.Toggle(); e.Handled = true; break;
            case Key.S: _engine.Stop(); e.Handled = true; break;
            case Key.R: _engine.Reset(); e.Handled = true; break;
        }
    }

    // ---------- Display ----------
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
        StatusDot.SetRes(Shape.FillProperty, StatusBrushKey(s));
        RefreshTime();
        _card.UpdateState(s);
    }

    public static string StatusBrushKey(StopwatchState s) => s switch
    {
        StopwatchState.Running => "AccentBrush",
        StopwatchState.Stopped => "StopBrush",
        _ => "SubTextBrush",
    };

    // ---------- Themes ----------
    private void BuildSwatches()
    {
        SwatchPanel.Children.Clear();
        var current = Themes.Find(_settings.Theme).Name;
        foreach (var theme in Themes.All)
        {
            bool selected = theme.Name == current;
            var swatch = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Margin = new Thickness(4, 0, 0, 0),
                Cursor = new Cursor(StandardCursorType.Hand),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(selected ? 2 : 1),
                Padding = new Thickness(selected ? 2 : 0),
                Child = new Border
                {
                    CornerRadius = new CornerRadius(11),
                    Background = new LinearGradientBrush
                    {
                        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                        EndPoint = new RelativePoint(1, 1, RelativeUnit.Relative),
                        GradientStops =
                        {
                            new GradientStop(Color.Parse(theme.Bg), 0),
                            new GradientStop(Color.Parse(theme.Accent), 1),
                        },
                    },
                },
            };
            ToolTip.SetTip(swatch, theme.Name);
            swatch.SetRes(Border.BorderBrushProperty, selected ? "TextBrush" : "LineBrush");
            swatch.PointerReleased += (_, _) => SelectTheme(theme.Name);
            SwatchPanel.Children.Add(swatch);
        }
        ThemeName.Text = current;
    }

    private void SelectTheme(string name)
    {
        _settings.Theme = name;
        Themes.Apply(name);
        BuildSwatches();
        _settings.Save();
    }

    private void OpenHistory()
    {
        if (_historyWindow == null)
        {
            _historyWindow = new HistoryWindow(_history);
            _historyWindow.Closed += (_, _) => _historyWindow = null;
            _historyWindow.Activated += (_, _) => OnAppWindowActivated();
            _historyWindow.Deactivated += (_, _) => { _focusCheck.Stop(); _focusCheck.Start(); };
            _historyWindow.Show(this);
        }
        else _historyWindow.Activate();
    }

    // ---------- Minimize <-> floating card ----------
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WindowStateProperty && _card != null)
        {
            if (WindowState == WindowState.Minimized) ShowCardOnly();
            else _card.HideCard();
        }
    }

    // ---------- Another app in front <-> floating card ----------
    private void OnAppWindowActivated()
    {
        _focusCheck.Stop();
        if (WindowState != WindowState.Minimized) _card.HideCard();
    }

    private void OnFocusSettled()
    {
        _focusCheck.Stop();
        if (_savedBeforeExit || !IsVisible || WindowState == WindowState.Minimized) return;
        if (AnyOwnWindowActive()) return;
        _card.ShowCard();   // the card is ShowActivated=False, so the other app keeps focus
    }

    private bool AnyOwnWindowActive()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            return desktop.Windows.Any(w => w != _card && w.IsActive);
        return IsActive || _historyWindow?.IsActive == true;
    }

    private void ShowCardOnly()
    {
        if (OperatingSystem.IsMacOS())
        {
            // macOS: take the window (and the Dock icon) out of the way so the card can float over
            // full-screen apps; the card's buttons bring everything back.
            _historyWindow?.Hide();
            Hide();
            PlatformWindowing.SetCardOnlyMode(true);
        }
        _card.ShowCard();
    }

    private void RestoreFromCard()
    {
        _card.HideCard();
        PlatformWindowing.SetCardOnlyMode(false);
        WindowState = WindowState.Normal;
        Show();
        if (_historyWindow is { IsVisible: false }) _historyWindow.Show(this);
        Activate();
    }

    private void RememberPosition()
    {
        if (WindowState != WindowState.Normal || !IsVisible) return;
        (_settings.MainLeft, _settings.MainTop) = Placement.Get(this);
    }

    public void SaveBeforeExit()
    {
        if (_savedBeforeExit) return;
        _savedBeforeExit = true;
        _engine.EndLiveSession();
        _card.SavePosition();
        _settings.Save();
    }
}
