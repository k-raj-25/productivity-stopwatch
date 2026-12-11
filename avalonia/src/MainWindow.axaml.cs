using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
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
    private TaskCompletionSource<bool>? _ask;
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
        HistoryPage.Init(_history, (msg, yes) => AskInline(msg, yes));
        InitAchievements();
        AskYes.Click += (_, _) => FinishAsk(true);
        AskNo.Click += (_, _) => FinishAsk(false);
        TaskBox.Text = settings.TaskTitle ?? "";
        UpdateTaskPlaceholder();
        RefreshSavedTitles();
        ShowTab(TimerTab);

        StartBtn.Click += (_, _) => _engine.Start();
        PauseBtn.Click += (_, _) => _engine.Pause();
        StopBtn.Click += (_, _) => _engine.Stop();
        ResetBtn.Click += (_, _) => _engine.Reset();
        TimerTab.Click += (_, _) => ShowTab(TimerTab);
        HistoryTab.Click += (_, _) => ShowTab(HistoryTab);
        AchievementsTab.Click += (_, _) => ShowTab(AchievementsTab);
        SettingsTab.Click += (_, _) => ShowTab(SettingsTab);
        HeaderTimer.Click += (_, _) => ShowTab(TimerTab);
        TaskBox.TextChanged += (_, _) => OnTaskChanged();
        TaskBox.KeyDown += OnTaskKeyDown;
        SaveTitleBtn.Click += (_, _) => AddSavedTitle(TaskBox.Text);
        TitleDropBtn.Click += (_, _) => ToggleTitlePopup();
        NewTitleBox.TextChanged += (_, _) => OnNewTitleChanged();
        NewTitleBox.KeyDown += OnNewTitleKeyDown;
        AddTitleBtn.Click += (_, _) => AddNewTitle();
        OnNewTitleChanged();
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
        // Clicking empty space takes focus out of the task box so the shortcuts work again.
        Root.PointerPressed += (_, _) => Root.Focus();

        _engine.StateChanged += RefreshState;
        _engine.SessionEnded += (start, duration) => _history.Add(_settings.TaskTitle, _settings.CurrentSession, start, duration);
        _tick = new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Render, (_, _) => RefreshTime());
        _tick.Start();

        Opened += (_, _) => Root.Focus();
        // Switching to another app: show the floating card. Coming back: hide it.
        // The short delay lets focus settle, so the card doesn't flash while focus moves around.
        _focusCheck = new DispatcherTimer(TimeSpan.FromMilliseconds(150), DispatcherPriority.Background, (_, _) => OnFocusSettled());
        Activated += (_, _) => OnAppWindowActivated();
        Deactivated += (_, _) => { _focusCheck.Stop(); _focusCheck.Start(); };
        PositionChanged += (_, _) => RememberPosition();
        Closing += (_, _) => { _focusCheck.Stop(); SaveBeforeExit(); };
        Closed += (_, _) => { _settings.Save(); _card.Close(); _achCard.Close(); };

        RefreshState();
    }

    // ---------- Task title & keyboard ----------
    private void OnTaskChanged()
    {
        _settings.TaskTitle = (TaskBox.Text ?? "").Trim();
        UpdateTaskPlaceholder();
        _card.SetTaskTitle(_settings.TaskTitle);
        UpdateSaveTitleButton();
    }

    private void UpdateTaskPlaceholder() =>
        TaskPlaceholder.IsVisible = string.IsNullOrEmpty(TaskBox.Text);

    private void OnTaskKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Down)
        {
            OpenTitlePopup();
            e.Handled = true;
        }
        else if (e.Key is Key.Enter or Key.Escape)
        {
            Root.Focus();
            _settings.Save();
            e.Handled = true;
        }
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && TitlePopup.IsOpen) { TitlePopup.IsOpen = false; e.Handled = true; return; }
        if (e.Key == Key.Escape && SessionPopup.IsOpen) { SessionPopup.IsOpen = false; e.Handled = true; return; }
        if (TaskBox.IsKeyboardFocusWithin || NewTitleBox.IsKeyboardFocusWithin || NewSessionBox.IsKeyboardFocusWithin) return; // let the user type freely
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
        Dial.Show(t);
        _card.UpdateTime(t);
        if (HeaderTimer.IsVisible) HeaderTime.Text = StopwatchEngine.FormatMain(t);
        AchievementTick();
    }

    /// <summary>The running time in the header, shown while you're on another tab.</summary>
    private void RefreshHeaderTimer()
    {
        var s = _engine.State;
        HeaderTimer.IsVisible = !TimerView.IsVisible && s is StopwatchState.Running or StopwatchState.Paused;
        HeaderDot.SetRes(Shape.FillProperty, StatusBrushKey(s));
        HeaderTime.Text = StopwatchEngine.FormatMain(_engine.Elapsed);
    }

    private void RefreshState()
    {
        var s = _engine.State;
        StartText.Text = s == StopwatchState.Paused ? "Resume" : s == StopwatchState.Stopped ? "New" : "Start";
        StartBtn.IsVisible = s != StopwatchState.Running;
        PauseBtn.IsVisible = s == StopwatchState.Running;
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
        StatusDot.SetRes(Shape.FillProperty, StatusBrushKey(s));
        RefreshHeaderTimer();
        RefreshTime();
        _card.UpdateState(s);
    }

    public static string StatusBrushKey(StopwatchState s) => s switch
    {
        StopwatchState.Running => "AccentBrush",
        StopwatchState.Stopped => "StopBrush",
        _ => "SubTextBrush",
    };

    // ---------- Tabs ----------
    private void ShowTab(Button tab)
    {
        TitlePopup.IsOpen = false;
        SessionPopup.IsOpen = false;
        if (_ask != null) FinishAsk(false);   // a question belongs to the tab it was asked on
        TimerView.IsVisible = tab == TimerTab;
        HistoryPage.IsVisible = tab == HistoryTab;
        AchievementsView.IsVisible = tab == AchievementsTab;
        SettingsView.IsVisible = tab == SettingsTab;
        if (tab == AchievementsTab) RenderAchievements();
        foreach (var b in new[] { TimerTab, HistoryTab, AchievementsTab, SettingsTab })
            b.Classes.Set("selected", b == tab);
        RefreshHeaderTimer();
        Root.Focus();   // so Space / S / R work on the new tab
    }

    // ---------- In-window question bar (no pop-up dialogs) ----------
    public Task<bool> AskInline(string message, string yesText, string noText = "Cancel", bool destructive = true)
    {
        _ask?.TrySetResult(false);
        _ask = new TaskCompletionSource<bool>();
        AskText.Text = message;
        AskYes.Content = yesText;
        AskNo.Content = noText;
        AskYes.Classes.Set("stop", destructive);
        AskYes.Classes.Set("accent", !destructive);
        AskBar.IsVisible = true;
        return _ask.Task;
    }

    private void FinishAsk(bool yes)
    {
        AskBar.IsVisible = false;
        var ask = _ask;
        _ask = null;
        ask?.TrySetResult(yes);
    }

    // ---------- Saved titles ----------
    private void ToggleTitlePopup()
    {
        if (TitlePopup.IsOpen) TitlePopup.IsOpen = false;
        else OpenTitlePopup();
    }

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
                Margin = new Thickness(10, 8),
            };
            empty.SetRes(TextBlock.ForegroundProperty, "SubTextBrush");
            TitleList.Children.Add(empty);
        }
        foreach (var title in _settings.SavedTitles)
        {
            var row = new Button
            {
                Classes = { "row" },
                Content = new TextBlock { Text = title, TextTrimming = TextTrimming.CharacterEllipsis },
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
        Root.Focus();
        _settings.Save();
    }

    private void AddSavedTitle(string? text)
    {
        var title = (text ?? "").Trim();
        if (title.Length == 0) return;
        if (!IsSaved(title))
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
        var text = (TaskBox.Text ?? "").Trim();
        SaveTitleBtn.IsVisible = text.Length > 0 && !IsSaved(text);
    }

    private void OnNewTitleChanged()
    {
        NewTitlePlaceholder.IsVisible = string.IsNullOrEmpty(NewTitleBox.Text);
        AddTitleBtn.IsEnabled = (NewTitleBox.Text ?? "").Trim().Length > 0;
    }

    private void OnNewTitleKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { AddNewTitle(); e.Handled = true; }
        else if (e.Key == Key.Escape) { Root.Focus(); e.Handled = true; }
    }

    private void AddNewTitle()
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
            empty.SetRes(TextBlock.ForegroundProperty, "SubTextBrush");
            SavedTitlesPanel.Children.Add(empty);
        }
        foreach (var title in _settings.SavedTitles)
        {
            var del = new Button
            {
                Classes = { "icon" },
                VerticalAlignment = VerticalAlignment.Center,
                Content = new Avalonia.Controls.Shapes.Path { Classes = { "outline" }, Width = 9, Height = 9, Data = Geometry.Parse("M0,0 L8,8 M8,0 L0,8") },
            };
            ToolTip.SetTip(del, "Remove this saved title");
            Avalonia.Automation.AutomationProperties.SetName(del, "Remove this saved title");
            del.SetRes(ForegroundProperty, "SubTextBrush");
            del.Click += (_, _) => RemoveSavedTitle(title);
            DockPanel.SetDock(del, Dock.Right);

            var text = new TextBlock { Text = title, FontSize = 14, VerticalAlignment = VerticalAlignment.Center,
                                       TextTrimming = TextTrimming.CharacterEllipsis };
            text.SetRes(TextBlock.ForegroundProperty, "TextBrush");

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
            row.SetRes(Border.BorderBrushProperty, "LineBrush");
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
                BorderThickness = new Thickness(1),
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
            };
            dot.SetRes(Border.BorderBrushProperty, "LineBrush");
            var name = new TextBlock { Text = theme.Name, FontSize = 13, VerticalAlignment = VerticalAlignment.Center,
                                       FontWeight = selected ? FontWeight.SemiBold : FontWeight.Normal };
            name.SetRes(TextBlock.ForegroundProperty, "TextBrush");

            var tile = new Border
            {
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(10, 8),
                Margin = new Thickness(0, 0, 6, 6),
                Cursor = new Cursor(StandardCursorType.Hand),
                BorderThickness = new Thickness(selected ? 2 : 1),
                Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { dot, name } },
            };
            tile.SetRes(Border.BackgroundProperty, "SurfaceBrush");
            tile.SetRes(Border.BorderBrushProperty, selected ? "AccentBrush" : "LineBrush");
            ToolTip.SetTip(tile, theme.Name);
            tile.PointerReleased += (_, _) => SelectTheme(theme.Name);
            SwatchPanel.Children.Add(tile);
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
        return IsActive;
    }

    private void ShowCardOnly()
    {
        if (OperatingSystem.IsMacOS())
        {
            // macOS: take the window (and the Dock icon) out of the way so the card can float over
            // full-screen apps; the card's buttons bring everything back.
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
