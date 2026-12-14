using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace ProductivityStopwatch;

/// <summary>
/// The stopwatch dial on the Timer tab: 60 ticks round the edge light up with the minutes of the
/// current hour, and the ring sweeps once a minute with the seconds.
/// </summary>
public sealed class TimerDial : Canvas
{
    private const double S = 250, StrokeW = 10;
    private const double R = (S - StrokeW) / 2 - 16;   // ring radius, inside the ticks
    private readonly Line[] _ticks = new Line[60];
    private readonly Path _arc = new()
    {
        StrokeThickness = StrokeW,
        StrokeStartLineCap = PenLineCap.Round,
        StrokeEndLineCap = PenLineCap.Round,
    };
    private int _litMinutes = -1;
    private double _lastFraction = -1;

    public TimerDial()
    {
        Width = S;
        Height = S;
        for (int i = 0; i < 60; i++)
        {
            double a = i / 60.0 * Math.PI * 2 - Math.PI / 2;
            double r1 = S / 2 - 3, r2 = S / 2 - (i % 5 == 0 ? 11 : 8);
            var line = new Line
            {
                X1 = S / 2 + r1 * Math.Cos(a),
                Y1 = S / 2 + r1 * Math.Sin(a),
                X2 = S / 2 + r2 * Math.Cos(a),
                Y2 = S / 2 + r2 * Math.Sin(a),
                StrokeThickness = i % 5 == 0 ? 2 : 1.2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
            };
            line.SetResourceReference(Shape.StrokeProperty, "LineBrush");
            _ticks[i] = line;
            Children.Add(line);
        }
        var track = new Ellipse { Width = 2 * R, Height = 2 * R, StrokeThickness = StrokeW };
        track.SetResourceReference(Shape.StrokeProperty, "WellBrush");
        SetLeft(track, S / 2 - R);
        SetTop(track, S / 2 - R);
        Children.Add(track);
        _arc.SetResourceReference(Shape.StrokeProperty, "AccentBrush");
        Children.Add(_arc);
    }

    /// <summary>Moves the ring and ticks to the elapsed time.</summary>
    public void Show(TimeSpan t)
    {
        double fraction = t.TotalSeconds % 60 / 60;
        if (Math.Abs(fraction - _lastFraction) > 0.0005)
        {
            _lastFraction = fraction;
            _arc.Data = ArcGeometry(fraction);
        }
        int minutes = (int)t.TotalMinutes % 60;
        if (minutes != _litMinutes)
        {
            _litMinutes = minutes;
            for (int i = 0; i < 60; i++)
                _ticks[i].SetResourceReference(Shape.StrokeProperty, i < minutes ? "AccentBrush" : "LineBrush");
        }
    }

    private static Geometry? ArcGeometry(double fraction)
    {
        if (fraction <= 0.001) return null;
        if (fraction >= 0.999) return new EllipseGeometry(new Point(S / 2, S / 2), R, R);
        double a = fraction * Math.PI * 2 - Math.PI / 2;
        var start = new Point(S / 2, S / 2 - R);
        var end = new Point(S / 2 + R * Math.Cos(a), S / 2 + R * Math.Sin(a));
        var g = new StreamGeometry();
        using (var c = g.Open())
        {
            c.BeginFigure(start, false, false);
            c.ArcTo(end, new Size(R, R), 0, fraction > 0.5, SweepDirection.Clockwise, true, false);
        }
        g.Freeze();
        return g;
    }
}

/// <summary>The "This week" bar chart on the Timer tab: one bar per day, today in the accent colour.</summary>
public static class WeekChart
{
    public static FrameworkElement Build(History history, double height = 110)
    {
        var today = DateTime.Today;
        var days = Enumerable.Range(0, 7).Select(i => today.AddDays(i - 6)).ToArray();
        var totals = days.Select(d => history.Sessions.Where(s => s.Start.Date == d).Sum(s => s.Seconds)).ToArray();
        double max = Math.Max(totals.Max(), 3600);

        var grid = new Grid { Height = height };
        for (int i = 0; i < 7; i++)
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int i = 0; i < 7; i++)
        {
            bool isToday = i == 6;
            var bar = new Border
            {
                Width = 22,
                CornerRadius = new CornerRadius(6),
                VerticalAlignment = VerticalAlignment.Bottom,
                Height = Math.Max(4, totals[i] / max * (height - 22)),
                ToolTip = $"{(isToday ? "Today" : days[i].ToString("dddd"))}: {AchievementText.Hours(totals[i])}",
            };
            bar.SetResourceReference(Border.BackgroundProperty, isToday ? "AccentBrush" : "LineBrush");
            var label = AchievementUi.Text(isToday ? "Today" : ShortDay(days[i]), 11, isToday ? "TextBrush" : "SubTextBrush", bold: true);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.Margin = new Thickness(0, 6, 0, 0);
            var col = new DockPanel { HorizontalAlignment = HorizontalAlignment.Center };
            DockPanel.SetDock(label, Dock.Bottom);
            col.Children.Add(label);
            col.Children.Add(bar);
            Grid.SetColumn(col, i);
            grid.Children.Add(col);
        }
        return grid;
    }

    /// <summary>"Mo", "Tu"... Some languages (Japanese, Korean) have one-letter day names, so never cut past the end.</summary>
    public static string ShortDay(DateTime d)
    {
        var name = d.ToString("ddd");
        return name.Length > 2 ? name[..2] : name;
    }

    /// <summary>"8 h 20 m this week" for the chart's heading.</summary>
    public static string WeekTotal(History history)
    {
        var from = DateTime.Today.AddDays(-6);
        return AchievementText.Hours(history.Sessions.Where(s => s.Start.Date >= from).Sum(s => s.Seconds));
    }
}
