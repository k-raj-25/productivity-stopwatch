using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;

namespace ProductivityStopwatch;

public sealed record Theme(string Name, string Bg, string Surface, string Text, string SubText,
                           string Accent, string OnAccent, string Line, string Stop)
{
    public bool IsDark
    {
        get
        {
            var c = Color.Parse(Bg);
            return 0.299 * c.R + 0.587 * c.G + 0.114 * c.B < 128;
        }
    }
}

public static class Themes
{
    public static readonly IReadOnlyList<Theme> All = new[]
    {
        new Theme("Midnight", "#14161C", "#1E2129", "#EDEFF3", "#8A90A0", "#5B8CFF", "#FFFFFF", "#2C303B", "#FF6B6B"),
        new Theme("Daylight", "#F5F5F2", "#FFFFFF", "#1C1D21", "#6B6E76", "#1F6FEB", "#FFFFFF", "#E2E2DD", "#D93A3F"),
        new Theme("Forest",   "#12201A", "#1A2C24", "#E6F0EA", "#8FA89B", "#4CAF7A", "#0D1A14", "#2A453B", "#F08A7E"),
        new Theme("Sunset",   "#2A1A1F", "#3A242B", "#FCEDE6", "#C29A94", "#FF8A5B", "#2A1A1F", "#4D3038", "#FF6B81"),
        new Theme("Ocean",    "#0E1E2B", "#15293A", "#E3F1FA", "#86A6BC", "#38BDF8", "#0E1E2B", "#21405A", "#FF7A85"),
        new Theme("Paper",    "#F3EDE2", "#FBF7F0", "#2B2620", "#857A6C", "#B5562E", "#FFFFFF", "#E3D9C9", "#C0392B"),
    };

    /// <summary>Used on first run, or when settings.json names an unknown theme.</summary>
    public const string Default = "Paper";

    public static Theme Current { get; private set; } = Find(Default);

    public static Theme Find(string? name) =>
        All.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase))
        ?? All.First(t => t.Name == Default);

    /// <summary>Swaps the brush resources every window uses via DynamicResource, and the light/dark
    /// variant (which also gives Windows and macOS a matching title bar, menus and scrollbars).</summary>
    public static void Apply(string? name)
    {
        var t = Find(name);
        Current = t;
        var app = Application.Current!;
        var r = app.Resources;
        r["BgBrush"] = Brush(t.Bg);
        r["SurfaceBrush"] = Brush(t.Surface);
        r["TextBrush"] = Brush(t.Text);
        r["SubTextBrush"] = Brush(t.SubText);
        r["AccentBrush"] = Brush(t.Accent);
        r["OnAccentBrush"] = Brush(t.OnAccent);
        r["LineBrush"] = Brush(t.Line);
        r["StopBrush"] = Brush(t.Stop);
        // Softer tints for wells (input fields, chart backgrounds) and selected chips.
        r["WellBrush"] = Brush(Tint(t.Text, 0x0F));
        r["AccentSoftBrush"] = Brush(Tint(t.Accent, 0x26));
        app.RequestedThemeVariant = t.IsDark ? ThemeVariant.Dark : ThemeVariant.Light;
    }

    /// <summary>"#RRGGBB" with the given alpha, as "#AARRGGBB".</summary>
    public static string Tint(string hex, int alpha) => $"#{alpha:X2}{hex.TrimStart('#')}";

    public static IBrush Brush(string hex) => new SolidColorBrush(Color.Parse(hex)).ToImmutable();

    /// <summary>Code-behind equivalent of {DynamicResource key}: follows theme changes.</summary>
    public static void SetRes(this Control c, AvaloniaProperty p, string key) =>
        c.Bind(p, new DynamicResourceExtension(key));
}
