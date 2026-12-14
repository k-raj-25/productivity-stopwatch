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
    private TaskCompletionSource<bool>? _ask;
    private DateTime _titlePopupClosedAt;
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
        HistoryPage.Init(_history, AskInline);
        InitAchievements();
        AskYes.Click += (_, _) => FinishAsk(true);
        AskNo.Click += (_, _) => FinishAsk(false);
        TaskBox.Text = settings.TaskTitle ?? "";
        RefreshSavedTitles();
        ShowTab(TimerTab);

        _engine.StateChanged += RefreshState;
        _engine.SessionEnded += (start, duration) => _history.Add(_settings.TaskTitle, _settings.CurrentSession, start, duration);
        _tick = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
        _tick.Tick += (_, _) => RefreshTime();
        _tick.Start();

        SourceInitialized += (_, _) => Themes.ApplyTitleBar(this);
        StateChanged += OnWindowStateChanged;
        // Switching to another app: show the floating card. Coming back: hide it.
        // The short delay lets focus settle, so the card doesn't flash while focus moves around.
        _focusCheck = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(150) };
        _focusCheck.Tick += (_, _) => OnFocusSettled();
        Activated += (_, _) => OnAppWindowActivated();
        Deactivated += (_, _) => { _focusCheck.Stop(); _focusCheck.Start(); };
        Closing += (_, _) => { _closing = true; _focusCheck.Stop(); SaveBeforeExit(); };
        Closed += (_, _) => { _settings.Save(); _card.Close(); _achCard.Close(); };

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
        UpdateSaveTitleButton();
    }

    private void OnTaskKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down)
        {
            OpenTitlePopup();
            e.Handled = true;
        }
        else if (e.Key is Key.Enter or Key.Escape)
        {
            Keyboard.ClearFocus();
            FocusManager.SetFocusedElement(this, this);
            _settings.Save();
            e.Handled = true;
        }
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && TitlePopup.IsOpen) { TitlePopup.IsOpen = false; e.Handled = true; return; }
        if (e.Key == Key.Escape && SessionPopup.IsOpen) { SessionPopup.IsOpen = false; e.Handled = true; return; }
        if (Keyboard.FocusedElement is TextBox) return; // let the user type freely in text fields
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
        Dial.Show(t);
        _card.UpdateTime(t);
        if (HeaderTimer.Visibility == Visibility.Visible) HeaderTime.Text = StopwatchEngine.FormatMain(t);
        AchievementTick();
    }

    /// <summary>The running time in the header, shown while you're on another tab.</summary>
    private void RefreshHeaderTimer()
    {
        var s = _engine.State;
        bool show = TimerView.Visibility != Visibility.Visible && s is StopwatchState.Running or StopwatchState.Paused;
        HeaderTimer.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        HeaderDot.SetResourceReference(Shape.FillProperty, s == StopwatchState.Running ? "AccentBrush" : "SubTextBrush");
        HeaderTime.Text = StopwatchEngine.FormatMain(_engine.Elapsed);
    }

    private void OnHeaderTimer(object sender, RoutedEventArgs e) => ShowTab(TimerTab);

    private void RefreshState()
    {
        var s = _engine.State;
        StartText.Text = s == StopwatchState.Paused ? "Resume" : s == StopwatchState.Stopped ? "New" : "Start";
        StartBtn.Visibility = s != StopwatchState.Running ? Visibility.Visible : Visibility.Collapsed;
        PauseBtn.Visibility = s == StopwatchState.Running ? Visibility.Visible : Visibility.Collapsed;
        StartBtn.IsEnabled = s != StopwatchState.Running;
        PauseBtn.IsEnabled = s == StopwatchState.Running;
        StopBtn.IsEnabled = s is StopwatchState.Running or StopwatchState.Paused;
        ResetBtn.IsEnabled = s != StopwatchState.Ready;

        StatusText.Text = s switch
        {
            StopwatchState.Running => "RUNNING",
            StopwatchState.Paused => "PAUSED",
            StopwatchState.Stopped => "FINAL TIME",
            _ => "READY",
        };
        StatusDot.SetResourceReference(Shape.FillProperty, s switch
        {
            StopwatchState.Running => "AccentBrush",
            StopwatchState.Stopped => "StopBrush",
            _ => "SubTextBrush",
        });
        RefreshHeaderTimer();
        RefreshTime();
        _card.UpdateState(s);
    }

    // ---------- Tabs ----------
    private void OnTab(object sender, RoutedEventArgs e) => ShowTab((Button)sender);

    private void ShowTab(Button tab)
    {
        TitlePopup.IsOpen = false;
        SessionPopup.IsOpen = false;
        if (_ask != null) FinishAsk(false);   // a question belongs to the tab it was asked on
        TimerView.Visibility = tab == TimerTab ? Visibility.Visible : Visibility.Collapsed;
        HistoryPage.Visibility = tab == HistoryTab ? Visibility.Visible : Visibility.Collapsed;
        AchievementsView.Visibility = tab == AchievementsTab ? Visibility.Visible : Visibility.Collapsed;
        SettingsView.Visibility = tab == SettingsTab ? Visibility.Visible : Visibility.Collapsed;
        if (tab == AchievementsTab) RenderAchievements();
        // The header styles show the selected tab (underline / highlighted icon) from its Tag.
        foreach (var b in new[] { TimerTab, HistoryTab, AchievementsTab, SettingsTab })
            b.Tag = b == tab ? "selected" : null;
        RefreshHeaderTimer();
        // Take focus out of any text box so Space / S / R work on the new tab.
        Keyboard.ClearFocus();
        FocusManager.SetFocusedElement(this, this);
    }

    // ---------- In-window yes/no question (no pop-up dialogs) ----------
    private Task<bool> AskInline(string message, string yesText)
    {
        _ask?.TrySetResult(false);
        _ask = new TaskCompletionSource<bool>();
        AskText.Text = message;
        AskYes.Content = yesText;
        AskNo.Content = "Cancel";
        AskBar.Visibility = Visibility.Visible;
        return _ask.Task;
    }

    private void FinishAsk(bool yes)
    {
        AskBar.Visibility = Visibility.Collapsed;
        var ask = _ask;
        _ask = null;
        ask?.TrySetResult(yes);
    }

    // ---------- Saved titles ----------
    private void OnSaveTitle(object sender, RoutedEventArgs e)
    {
        AddSavedTitle(TaskBox.Text);
    }

    private void OnTitleDrop(object sender, RoutedEventArgs e)
    {
        // StaysOpen=False closes the popup on this same click; don't reopen it straight away.
        if (TitlePopup.IsOpen || (DateTime.UtcNow - _titlePopupClosedAt).TotalMilliseconds < 250)
        {
            TitlePopup.IsOpen = false;
            return;
        }
        OpenTitlePopup();
    }

    private void OnTitlePopupClosed(object? sender, EventArgs e) => _titlePopupClosedAt = DateTime.UtcNow;

    private void OpenTitlePopup()
    {
        TitleList.Children.Clear();
        if (_settings.SavedTitles.Count == 0)
        {
            var empty = new TextBlock
            {
                Text = "No saved titles yet. Type one and press Save, or add them in Settings.",
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(10, 8, 10, 8),
            };
            empty.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
            TitleList.Children.Add(empty);
        }
        foreach (var title in _settings.SavedTitles)
        {
            var row = new Button
            {
                Content = new TextBlock { Text = title, TextTrimming = TextTrimming.CharacterEllipsis },
                Style = (Style)FindResource("ListRowButton"),
            };
            row.Click += (_, _) => PickTitle(title);
            TitleList.Children.Add(row);
        }
        TitlePopup.IsOpen = true;
    }

    private void PickTitle(string title)
    {
        TitlePopup.IsOpen = false;
        TaskBox.Text = title;
        _settings.TaskTitle = title;   // set directly: the TextChanged handler may run after Save below
        if (_settings.TitleSessions.TryGetValue(title, out var session) && SessionCatalog.Find(session) is not null)
            SetSession(session);
        Keyboard.ClearFocus();
        FocusManager.SetFocusedElement(this, this);
        _settings.Save();
    }

    private void AddSavedTitle(string? text)
    {
        var title = (text ?? "").Trim();
        if (title.Length == 0) return;
        if (!_settings.SavedTitles.Any(t => string.Equals(t, title, StringComparison.CurrentCultureIgnoreCase)))
        {
            _settings.SavedTitles.Add(title);
            if (_settings.CurrentSession is { } session) _settings.TitleSessions[title] = session;
            _settings.Save();
        }
        RefreshSavedTitles();
    }

    private void RemoveSavedTitle(string title)
    {
        _settings.SavedTitles.Remove(title);
        _settings.TitleSessions.Remove(title);
        _settings.Save();
        RefreshSavedTitles();
    }

    private bool IsSaved(string? title) =>
        !string.IsNullOrWhiteSpace(title) &&
        _settings.SavedTitles.Any(t => string.Equals(t, title.Trim(), StringComparison.CurrentCultureIgnoreCase));

    private void UpdateSaveTitleButton()
    {
        var text = TaskBox.Text.Trim();
        SaveTitleBtn.Visibility = text.Length > 0 && !IsSaved(text) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnNewTitleChanged(object sender, TextChangedEventArgs e)
    {
        NewTitlePlaceholder.Visibility = NewTitleBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        AddTitleBtn.IsEnabled = NewTitleBox.Text.Trim().Length > 0;
    }

    private void OnNewTitleKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { OnAddTitle(sender, e); e.Handled = true; }
        else if (e.Key == Key.Escape)
        {
            Keyboard.ClearFocus();
            FocusManager.SetFocusedElement(this, this);
            e.Handled = true;
        }
    }

    private void OnAddTitle(object sender, RoutedEventArgs e)
    {
        AddSavedTitle(NewTitleBox.Text);
        NewTitleBox.Text = "";
        NewTitleBox.Focus();
    }

    /// <summary>Redraws the list on the Settings tab and the Save button on the Timer tab.</summary>
    private void RefreshSavedTitles()
    {
        SavedTitlesPanel.Children.Clear();
        if (_settings.SavedTitles.Count == 0)
        {
            var empty = new TextBlock { Text = "No saved titles yet.", FontSize = 13, Margin = new Thickness(14, 10, 14, 10) };
            empty.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
            SavedTitlesPanel.Children.Add(empty);
        }
        foreach (var title in _settings.SavedTitles)
        {
            var del = new Button
            {
                Content = "\uE711", // Cancel (x)
                Style = (Style)FindResource("IconButton"),
                ToolTip = "Remove this saved title",
                FontSize = 10,
            };
            System.Windows.Automation.AutomationProperties.SetName(del, "Remove this saved title");
            del.SetResourceReference(ForegroundProperty, "SubTextBrush");
            del.Click += (_, _) => RemoveSavedTitle(title);
            DockPanel.SetDock(del, Dock.Right);

            var text = new TextBlock { Text = title, FontSize = 14, VerticalAlignment = VerticalAlignment.Center,
                                       TextTrimming = TextTrimming.CharacterEllipsis };
            text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

            var dock = new DockPanel();
            dock.Children.Add(del);
            dock.Children.Add(text);
            var row = new Border
            {
                Padding = new Thickness(14, 7, 7, 7),
                // Rows share one bordered list; a hairline divides each from the one above.
                BorderThickness = new Thickness(0, SavedTitlesPanel.Children.Count == 0 ? 0 : 1, 0, 0),
                Child = dock,
            };
            row.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
            SavedTitlesPanel.Children.Add(row);
        }
        UpdateSaveTitleButton();
    }

    // ---------- Themes (Settings tab) ----------
    private void BuildSwatches()
    {
        SwatchPanel.Children.Clear();
        var current = Themes.Find(_settings.Theme).Name;
        foreach (var theme in Themes.All)
        {
            bool selected = theme.Name == current;
            var dot = new Border
            {
                Width = 22,
                Height = 22,
                CornerRadius = new CornerRadius(11),
                Margin = new Thickness(0, 0, 10, 0),
                Background = new LinearGradientBrush(
                    ((SolidColorBrush)Themes.Brush(theme.Bg)).Color,
                    ((SolidColorBrush)Themes.Brush(theme.Accent)).Color, 45),
            };
            dot.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
            dot.BorderThickness = new Thickness(1);
            var name = new TextBlock { Text = theme.Name, FontSize = 13, VerticalAlignment = VerticalAlignment.Center,
                                       FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal };
            name.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");

            var tile = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 6, 6),
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(selected ? 2 : 1),
                Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { dot, name } },
            };
            tile.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
            tile.SetResourceReference(Border.BorderBrushProperty, selected ? "AccentBrush" : "LineBrush");
            tile.MouseLeftButtonUp += (_, _) => SelectTheme(theme.Name);
            SwatchPanel.Children.Add(tile);
        }
        ThemeName.Text = current;
    }

    private void SelectTheme(string name)
    {
        _settings.Theme = name;
        Themes.Apply(name);
        BuildSwatches();
        Themes.ApplyTitleBar(this);
        _settings.Save();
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
        if (ForegroundIsOurs()) return;   // still in our own window (e.g. the saved-titles list)
        _card.ShowCard();   // the card is ShowActivated=False, so the other app keeps focus
    }

    private bool ForegroundIsOurs()
    {
        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        GetWindowThreadProcessId(fg, out uint pid);
        return pid == (uint)Environment.ProcessId && fg != new WindowInteropHelper(_card).Handle && fg != _achCard.Handle;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    /// <summary>Someone opened the app again while it was already running.</summary>
    public void BringToFront() => RestoreFromCard();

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
