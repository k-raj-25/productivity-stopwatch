using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace ProductivityStopwatch;

/// <summary>Small, draggable, always-on-top card shown while the main window is minimized.</summary>
public partial class MiniCard : Window
{
    private readonly StopwatchEngine _engine = null!;
    private readonly AppSettings _settings = null!;
    private readonly Action _restore = null!;
    private readonly DispatcherTimer _keepOnTop;
    private readonly DispatcherTimer _savePosition;
    private bool _placed;

    // Parameterless constructor for the XAML previewer only.
    public MiniCard()
    {
        InitializeComponent();
        _keepOnTop = new DispatcherTimer();
        _savePosition = new DispatcherTimer();
    }

    public MiniCard(StopwatchEngine engine, AppSettings settings, Action restore, Action exit)
    {
        _engine = engine;
        _settings = settings;
        _restore = restore;
        InitializeComponent();

        var tnum = new FontFeatureCollection { FontFeature.Parse("tnum") };
        TimeText.FontFeatures = tnum;
        SetTaskTitle(settings.TaskTitle);

        ToggleBtn.Click += (_, _) => _engine.Toggle();
        OpenBtn.Click += (_, _) => _restore();
        MenuOpen.Click += (_, _) => _restore();
        MenuStop.Click += (_, _) => _engine.Stop();
        MenuReset.Click += (_, _) => _engine.Reset();
        MenuExit.Click += (_, _) => exit();
        Card.PointerPressed += OnCardPointerPressed;

        Opened += (_, _) => PlatformWindowing.PrepareMiniCard(this);

        // Other apps can grab the top-most slot (e.g. another always-on-top window); quietly take it back.
        _keepOnTop = new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background,
                                         (_, _) => PlatformWindowing.KeepMiniCardOnTop(this));
        _keepOnTop.Stop();

        // Save the card position shortly after a drag ends, not on every pixel of movement.
        _savePosition = new DispatcherTimer(TimeSpan.FromMilliseconds(600), DispatcherPriority.Background, (_, _) =>
        {
            _savePosition!.Stop();
            SavePosition();
            _settings.Save();
        });
        _savePosition.Stop();
        PositionChanged += (_, _) =>
        {
            if (!_placed || !IsVisible) return;
            _savePosition.Stop();
            _savePosition.Start();
        };
    }

    public void ShowCard()
    {
        if (IsVisible) return;
        _placed = false;
        TimeText.Text = StopwatchEngine.FormatMain(_engine.Elapsed);
        Show();
        PlaceCard();
        _placed = true;
        PlatformWindowing.KeepMiniCardOnTop(this);
        _keepOnTop.Start();
    }

    public void HideCard()
    {
        if (!IsVisible) return;
        _keepOnTop.Stop();
        SavePosition();
        _settings.Save();
        Hide();
    }

    /// <summary>Copies the card position into the settings (the caller saves the file).</summary>
    public void SavePosition()
    {
        if (!IsVisible || !_placed) return;
        (_settings.CardLeft, _settings.CardTop) = Placement.Get(this);
    }

    private void PlaceCard()
    {
        var size = ClientSize.Width > 0 ? ClientSize : DesiredSize;
        if (!Placement.TryRestore(this, _settings.CardLeft, _settings.CardTop, size))
            Placement.TopRight(this, size);
    }

    public void SetTaskTitle(string? title)
    {
        TaskText.Text = title ?? "";
        ToolTip.SetTip(TaskText, string.IsNullOrEmpty(title) ? null : title);
        TaskText.IsVisible = !string.IsNullOrEmpty(title);
    }

    public void SetSession(SessionType? session)
    {
        SessionChip.Children.Clear();
        if (session is not null) SessionChip.Children.Add(AchievementUi.Chip(session));
    }

    public void UpdateTime(TimeSpan t)
    {
        if (IsVisible) TimeText.Text = StopwatchEngine.FormatMain(t);
    }

    public void UpdateState(StopwatchState s)
    {
        bool running = s == StopwatchState.Running;
        PlayIcon.IsVisible = !running;
        PauseIcon.IsVisible = running;
        StatusDot.SetRes(Shape.FillProperty, MainWindow.StatusBrushKey(s));
    }

    /// <summary>Shows "8 min to Work 25 h" with the badge and a bar, or hides the row (next = null).</summary>
    public void SetNudge(Unlock? next, double fraction, string text)
    {
        if (next is null)
        {
            NudgeRow.IsVisible = false;
            _nudgeKey = null;
            return;
        }
        var key = $"{next.Key}/{next.Tier}";
        if (key != _nudgeKey)
        {
            NudgeBadge.Children.Clear();
            NudgeBadge.Children.Add(AchievementUi.Badge(next.Key, next.Tier, 20));
            _nudgeKey = key;
        }
        NudgeBar.Children.Clear();
        NudgeBar.Children.Add(AchievementUi.Bar(fraction, AchievementText.Color(next.Key), 4));
        NudgeText.Text = text;
        NudgeRow.IsVisible = true;
    }
    private string? _nudgeKey;

    private void OnCardPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return; // right-click opens the menu
        if (e.ClickCount == 2)
        {
            _restore();
            e.Handled = true;
            return;
        }
        BeginMoveDrag(e);
    }
}
