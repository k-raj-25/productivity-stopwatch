using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace ProductivityStopwatch;

/// <summary>The History tab of the main window.</summary>
public partial class HistoryView : UserControl
{
    private History _history = new();
    private const int RecentDays = 30;
    private bool _showAll;
    private Func<string, string, Task<bool>> _confirm = (_, _) => Task.FromResult(false);

    public HistoryView()
    {
        InitializeComponent();
    }

    /// <param name="confirm">Asks a yes/no question inside the main window (message, yes-button text).</param>
    public void Init(History history, Func<string, string, Task<bool>> confirm)
    {
        _history = history;
        _confirm = confirm;
        _history.Changed += Render;
        Render();
    }

    private void Render()
    {
        var all = _history.Sessions;
        var today = DateTime.Today;
        TodayTotal.Text = History.FormatDuration(Sum(all.Where(s => s.Start.Date == today)));
        WeekTotal.Text = History.FormatDuration(Sum(all.Where(s => s.Start.Date > today.AddDays(-7))));
        SessionCount.Text = all.Count.ToString(CultureInfo.CurrentCulture);
        ClearBtn.IsEnabled = all.Count > 0;

        ListPanel.Children.Clear();
        if (all.Count == 0)
        {
            ListPanel.Children.Add(Text("No sessions yet. Stop or reset the stopwatch and the session will be saved here.",
                                        13, "SubTextBrush", wrap: true));
            return;
        }

        // Drawing every row ever saved gets slow after months of use: show recent days, the rest on request.
        var from = _showAll ? DateTime.MinValue : today.AddDays(-RecentDays);
        var older = all.Count(s => s.Start.Date < from);
        foreach (var day in all.Where(s => s.Start.Date >= from).OrderByDescending(s => s.Start).GroupBy(s => s.Start.Date))
        {
            var header = new DockPanel { Margin = new Thickness(2, 12, 2, 6) };
            var total = Text(History.FormatDuration(Sum(day)), 12, "SubTextBrush");
            DockPanel.SetDock(total, Dock.Right);
            header.Children.Add(total);
            header.Children.Add(Text(DayLabel(day.Key), 12, "SubTextBrush", bold: true));
            ListPanel.Children.Add(header);

            // One card per day, rows divided by hairlines (list style from 21st/shadcn).
            var rows = new StackPanel();
            foreach (var s in day)
            {
                if (rows.Children.Count > 0)
                {
                    var rule = new Border { Height = 1, Margin = new Thickness(64, 0, 0, 0) };
                    rule.SetResourceReference(Border.BackgroundProperty, "LineBrush");
                    rows.Children.Add(rule);
                }
                rows.Children.Add(Row(s));
            }
            var group = new Border
            {
                Style = (Style)FindResource("Card"),
                CornerRadius = new CornerRadius(16),
                Margin = new Thickness(0, 0, 0, 4),
                Child = rows,
            };
            ListPanel.Children.Add(group);
        }
        if (older > 0)
        {
            var text = $"Show {older} older {(older == 1 ? "session" : "sessions")}";
            var more = new Button { Content = text, Style = (Style)FindResource("PillButton"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 4) };
            more.Click += (_, _) => { _showAll = true; Render(); };
            ListPanel.Children.Add(more);
        }
    }

    private UIElement Row(SessionRecord s)
    {
        var del = new Button
        {
            Content = "", // Cancel (x)
            Style = (Style)FindResource("IconButton"),
            ToolTip = "Delete this session",
            Margin = new Thickness(6, 0, 0, 0),
            FontSize = 10,
        };
        System.Windows.Automation.AutomationProperties.SetName(del, "Delete this session"); // screen readers
        del.SetResourceReference(ForegroundProperty, "SubTextBrush");
        del.Click += async (_, _) =>
        {
            if (await _confirm($"Delete this {History.FormatDuration(s.Duration)} session? This can't be undone.", "Delete"))
                _history.Remove(s);
        };
        DockPanel.SetDock(del, Dock.Right);

        var dur = Text(History.FormatDuration(s.Duration), 15, "TextBrush", bold: true);
        dur.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(dur, Dock.Right);

        var left = new StackPanel();
        var title = Text(s.Task ?? "Untitled session", 14, s.Task is null ? "SubTextBrush" : "TextBrush");
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        left.Children.Add(title);
        var when = new StackPanel { Orientation = Orientation.Horizontal };
        var times = Text($"{s.Start:t} – {s.End:t}", 12, "SubTextBrush");
        times.VerticalAlignment = VerticalAlignment.Center;
        when.Children.Add(times);
        if (SessionCatalog.Find(s.SessionType) is { } st)
        {
            var chip = AchievementUi.Chip(st);
            chip.Margin = new Thickness(8, 0, 0, 0);
            when.Children.Add(chip);
        }
        left.Children.Add(when);

        // Leading tile: the session's badge, or a plain clock for untagged runs.
        var st2 = SessionCatalog.Find(s.SessionType);
        var tile = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new CornerRadius(10),
            Margin = new Thickness(0, 0, 14, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (st2 is null)
        {
            var clock = new System.Windows.Shapes.Path
            {
                Width = 16, Height = 16, Stretch = Stretch.Uniform, StrokeThickness = 1.5,
                Data = Geometry.Parse("M2,9.5 A6,6 0 1 1 14,9.5 A6,6 0 1 1 2,9.5 M8,9.5 L8,6.5 M6,1 L10,1"),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            clock.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "SubTextBrush");
            tile.Child = clock;
            tile.SetResourceReference(Border.BackgroundProperty, "WellBrush");
        }
        else
        {
            var badge = AchievementUi.Badge(st2.Glyph, st2.Color, 1, false, 24);
            badge.HorizontalAlignment = HorizontalAlignment.Center;
            badge.VerticalAlignment = VerticalAlignment.Center;
            tile.Child = badge;
            tile.Background = Themes.Brush(Themes.Tint(st2.Color, 0x1F));
        }
        DockPanel.SetDock(tile, Dock.Left);

        var dock = new DockPanel { Margin = new Thickness(14, 11, 8, 11) };
        dock.Children.Add(tile);
        dock.Children.Add(del);
        dock.Children.Add(dur);
        dock.Children.Add(left);
        return dock;
    }

    private async void OnClear(object sender, RoutedEventArgs e)
    {
        if (await _confirm("Delete all saved sessions? This can't be undone.", "Delete all"))
            _history.Clear();
    }

    private static TimeSpan Sum(IEnumerable<SessionRecord> s) => TimeSpan.FromSeconds(s.Sum(x => x.Seconds));

    private static string DayLabel(DateTime d) =>
        d == DateTime.Today ? "Today"
        : d == DateTime.Today.AddDays(-1) ? "Yesterday"
        : d.ToString("ddd, d MMM yyyy", CultureInfo.CurrentCulture);

    private static TextBlock Text(string text, double size, string brushKey, bool bold = false, bool wrap = false)
    {
        var t = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
        };
        t.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        return t;
    }
}
