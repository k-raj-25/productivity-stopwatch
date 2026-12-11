using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;

namespace ProductivityStopwatch;

/// <summary>The History tab of the main window.</summary>
public partial class HistoryView : UserControl
{
    private History _history = new();
    private Func<string, string, Task<bool>> _confirm = (_, _) => Task.FromResult(false);

    public HistoryView()
    {
        InitializeComponent();
        ClearBtn.Click += async (_, _) =>
        {
            if (await _confirm("Delete all saved sessions? This can't be undone.", "Delete all"))
                _history.Clear();
        };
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

        foreach (var day in all.OrderByDescending(s => s.Start).GroupBy(s => s.Start.Date))
        {
            var header = new DockPanel { Margin = new Thickness(2, 12, 2, 6) };
            var total = Text(History.FormatDuration(Sum(day)), 12, "SubTextBrush");
            DockPanel.SetDock(total, Dock.Right);
            header.Children.Add(total);
            header.Children.Add(Text(DayLabel(day.Key), 12, "SubTextBrush", bold: true));
            ListPanel.Children.Add(header);

            foreach (var s in day) ListPanel.Children.Add(Row(s));
        }
    }

    private Control Row(SessionRecord s)
    {
        var del = new Button
        {
            Classes = { "icon" },
            Margin = new Thickness(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Content = new Avalonia.Controls.Shapes.Path
            {
                Classes = { "outline" },
                Width = 9,
                Height = 9,
                Data = Geometry.Parse("M0,0 L8,8 M8,0 L0,8"),
            },
        };
        ToolTip.SetTip(del, "Delete this session");
        Avalonia.Automation.AutomationProperties.SetName(del, "Delete this session");
        del.SetRes(ForegroundProperty, "SubTextBrush");
        del.Click += (_, _) => _history.Remove(s);
        DockPanel.SetDock(del, Dock.Right);

        var dur = Text(History.FormatDuration(s.Duration), 15, "TextBrush", bold: true);
        dur.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(dur, Dock.Right);

        var left = new StackPanel();
        var title = Text(s.Task ?? "Untitled session", 14, s.Task is null ? "SubTextBrush" : "TextBrush");
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        left.Children.Add(title);
        var when = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        when.Children.Add(Text($"{s.Start:t} – {s.End:t}", 12, "SubTextBrush"));
        if (SessionCatalog.Find(s.SessionType) is { } st) when.Children.Add(AchievementUi.Chip(st));
        left.Children.Add(when);

        var dock = new DockPanel();
        dock.Children.Add(del);
        dock.Children.Add(dur);
        dock.Children.Add(left);

        var card = new Border
        {
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14, 10, 8, 10),
            Margin = new Thickness(0, 0, 0, 6),
            Child = dock,
        };
        card.SetRes(Border.BackgroundProperty, "SurfaceBrush");
        return card;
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
            FontWeight = bold ? FontWeight.SemiBold : FontWeight.Normal,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
        };
        t.SetRes(TextBlock.ForegroundProperty, brushKey);
        return t;
    }
}
