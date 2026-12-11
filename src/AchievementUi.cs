using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace ProductivityStopwatch;

/// <summary>Builds the achievement visuals (badges, progress bars, the unlock card) in code.</summary>
public static class AchievementUi
{
    /// <summary>A Stopwatch medal badge, <paramref name="size"/> device-independent pixels square.</summary>
    public static FrameworkElement Badge(string glyph, string color, int tier, bool locked, double size)
    {
        var fill = Themes.Brush(locked ? SessionCatalog.LockedColor : color);
        var canvas = new Canvas { Width = 256, Height = 256 };
        foreach (var layer in BadgeArt.Layers(glyph, tier, locked))
            canvas.Children.Add(new Path { Data = Geometry.Parse(layer), Fill = fill });
        return new Viewbox { Width = size, Height = size, Child = canvas, Stretch = Stretch.Uniform };
    }

    public static FrameworkElement Badge(string key, int tier, double size) =>
        Badge(AchievementText.Glyph(key), AchievementText.Color(key), Math.Max(tier, 1), tier <= 0, size);

    /// <summary>A thin rounded progress bar in the given colour on the theme's line colour.</summary>
    public static FrameworkElement Bar(double fraction, string color, double height = 5)
    {
        fraction = Math.Clamp(fraction, 0, 1);
        var grid = new Grid { Height = height };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(fraction, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - fraction, GridUnitType.Star) });
        var track = new Border { CornerRadius = new CornerRadius(height / 2) };
        track.SetResourceReference(Border.BackgroundProperty, "LineBrush");
        Grid.SetColumnSpan(track, 2);
        grid.Children.Add(track);
        if (fraction > 0)
            grid.Children.Add(new Border { CornerRadius = new CornerRadius(height / 2), Background = Themes.Brush(color) });
        return grid;
    }

    public static TextBlock Text(string text, double size, string brushKey, bool bold = false, bool wrap = false)
    {
        var t = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            TextTrimming = wrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
        };
        t.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        return t;
    }

    /// <summary>A small coloured chip with a dot and the session's name.</summary>
    public static FrameworkElement Chip(SessionType? s)
    {
        var color = s?.Color ?? SessionCatalog.LockedColor;
        var dot = new Ellipse { Width = 7, Height = 7, Fill = Themes.Brush(color), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) };
        var label = new TextBlock { Text = s?.Name ?? "Session", FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        if (s is null) label.SetResourceReference(TextBlock.ForegroundProperty, "SubTextBrush");
        else label.Foreground = Themes.Brush(color);
        var bg = Themes.Brush(color).Color;
        return new Border
        {
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(7, 2, 9, 2),
            Background = new SolidColorBrush(Color.FromArgb(s is null ? (byte)0 : (byte)0x24, bg.R, bg.G, bg.B)),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Children = { dot, label } },
        };
    }

    /// <summary>
    /// The unlock card used both as the in-window toast and as the popup under the mini card:
    /// badge, "Achievement unlocked · Regular", "10 hours of Study", and progress to the next tier.
    /// </summary>
    public static Border UnlockCard(Unlock u, Progress p, Action onClose, Action onOpen, double width)
    {
        var color = AchievementText.Color(u.Key);
        var close = new Button
        {
            Content = "", // Cancel (x)
            Style = (Style)Application.Current.FindResource("IconButton"),
            Width = 24,
            Height = 24,
            FontSize = 9,
            VerticalAlignment = VerticalAlignment.Top,
            ToolTip = "Dismiss",
        };
        close.SetResourceReference(Control.ForegroundProperty, "SubTextBrush");
        close.Click += (_, e) => { e.Handled = true; onClose(); };
        DockPanel.SetDock(close, Dock.Right);

        var label = new TextBlock { Text = AchievementText.Label(u), FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = Themes.Brush(color), TextWrapping = TextWrapping.Wrap };
        var title = Text(AchievementText.Title(u), 15, "TextBrush", bold: true);
        title.Margin = new Thickness(0, 2, 0, 0);
        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { label, title } };

        var badge = Badge(AchievementText.Glyph(u.Key), color, u.Tier, false, 52);
        badge.Margin = new Thickness(0, 0, 12, 0);
        DockPanel.SetDock(badge, Dock.Left);
        var top = new DockPanel();
        top.Children.Add(close);
        top.Children.Add(badge);
        top.Children.Add(words);

        var body = new StackPanel { Children = { top } };
        if (p.NextHours is double next)
        {
            var nextLine = new DockPanel { Margin = new Thickness(0, 10, 0, 5) };
            var count = Text($"{Tiers.Hours(u.IsOverall)[u.Tier - 1]:0} / {next:0} h", 11, "SubTextBrush");
            DockPanel.SetDock(count, Dock.Right);
            nextLine.Children.Add(count);
            nextLine.Children.Add(Text($"Next: {next:0} h, {p.NextName}", 11, "SubTextBrush"));
            body.Children.Add(nextLine);
            body.Children.Add(Bar(Tiers.Hours(u.IsOverall)[u.Tier - 1] / next, color));
        }
        else
        {
            var done = Text("Top tier reached. Every hour from here adds to your total.", 11.5, "SubTextBrush", wrap: true);
            done.Margin = new Thickness(0, 9, 0, 0);
            body.Children.Add(done);
        }

        var card = new Border
        {
            Width = width,
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(14, 12, 10, 13),
            BorderThickness = new Thickness(1),
            Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Opacity = 0.35, Color = Colors.Black },
            Cursor = Cursors.Hand,
            ToolTip = "Open Achievements",
            Child = body,
        };
        card.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
        card.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        card.MouseLeftButtonUp += (_, _) => onOpen();
        return card;
    }

    /// <summary>An on/off switch in the theme's accent colour, for the Settings tab.</summary>
    public static FrameworkElement Toggle(string label, bool value, Action<bool> changed)
    {
        var knob = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = Brushes.White, Margin = new Thickness(3, 0, 3, 0) };
        var track = new Border { Width = 34, Height = 20, CornerRadius = new CornerRadius(10), Child = knob, Margin = new Thickness(10, 0, 0, 0) };
        void Paint(bool on)
        {
            knob.HorizontalAlignment = on ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            track.SetResourceReference(Border.BackgroundProperty, on ? "AccentBrush" : "LineBrush");
        }
        Paint(value);
        DockPanel.SetDock(track, Dock.Right);
        var text = Text(label, 13.5, "TextBrush", wrap: true);
        text.VerticalAlignment = VerticalAlignment.Center;
        var row = new DockPanel { Margin = new Thickness(2, 6, 2, 6), Background = Brushes.Transparent, Cursor = Cursors.Hand };
        row.Children.Add(track);
        row.Children.Add(text);
        row.MouseLeftButtonUp += (_, _) => { value = !value; Paint(value); changed(value); };
        return row;
    }
}
