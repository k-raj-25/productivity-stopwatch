using Avalonia;
using Avalonia.Controls;

namespace ProductivityStopwatch;

/// <summary>Saves and restores window positions in device-independent units, and keeps them on a visible screen.</summary>
public static class Placement
{
    private static double Scale(Window w) => w.Screens.Primary?.Scaling ?? w.DesktopScaling;

    public static (double Left, double Top) Get(Window w)
    {
        var s = Scale(w);
        return (w.Position.X / s, w.Position.Y / s);
    }

    /// <summary>Moves the window to the saved spot if the centre of the window would land on a connected screen.</summary>
    public static bool TryRestore(Window w, double? left, double? top, Size size)
    {
        if (left is not double l || top is not double t) return false;
        var s = Scale(w);
        var pos = new PixelPoint((int)Math.Round(l * s), (int)Math.Round(t * s));
        var centre = new PixelPoint(pos.X + (int)(size.Width * s / 2), pos.Y + (int)(size.Height * s / 2));
        if (!w.Screens.All.Any(sc => sc.WorkingArea.Contains(centre))) return false;
        w.Position = pos;
        return true;
    }

    /// <summary>Top-right corner of the primary screen's working area (below the macOS menu bar / above the taskbar).</summary>
    public static void TopRight(Window w, Size size, double margin = 8)
    {
        var screen = w.Screens.Primary ?? w.Screens.All.FirstOrDefault();
        if (screen is null) return;
        var wa = screen.WorkingArea;
        var s = screen.Scaling;
        w.Position = new PixelPoint(wa.Right - (int)((size.Width + margin) * s), wa.Y + (int)(margin * s));
    }
}
