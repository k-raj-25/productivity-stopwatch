using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace ProductivityStopwatch;

/// <summary>
/// The achievement popup that slides out under the floating mini card while the app is minimized or
/// in the background. Never takes focus; closes on its own after a few seconds (paused while hovered).
/// </summary>
public sealed class AchievementCard : Window
{
    private const double CardWidth = 320;
    private const double Shadow = 12;   // transparent margin around the card, room for the shadow
    private readonly DispatcherTimer _autoClose;
    private Action? _closed;

    public AchievementCard()
    {
        SystemDecorations = SystemDecorations.None;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        CanResize = false;
        SizeToContent = SizeToContent.WidthAndHeight;
        this.SetRes(FontFamilyProperty, "UiFont");
        Title = "Achievement";

        _autoClose = new DispatcherTimer(TimeSpan.FromSeconds(8), DispatcherPriority.Background, (_, _) => Dismiss());
        _autoClose.Stop();
        PointerEntered += (_, _) => _autoClose.Stop();
        PointerExited += (_, _) => { _autoClose.Stop(); _autoClose.Start(); };
        Opened += (_, _) => PlatformWindowing.PrepareMiniCard(this);
    }

    /// <summary>Shows one unlock under (or above, near the bottom of the screen) the mini card.</summary>
    public void ShowUnder(Window anchor, Unlock u, Progress p, Action onOpen, Action closed)
    {
        _closed = closed;
        var card = AchievementUi.UnlockCard(u, p, Dismiss, () => { Dismiss(); onOpen(); }, CardWidth);
        card.Margin = new Thickness(Shadow);
        Content = card;
        Opacity = 0;
        Show();
        Place(anchor);
        PlatformWindowing.KeepMiniCardOnTop(this);
        // Short fade so it doesn't just blink into place.
        var step = 0;
        DispatcherTimer.Run(() => { Opacity = Math.Min(1, ++step / 8.0); return step < 8; }, TimeSpan.FromMilliseconds(20));
        _autoClose.Stop();
        _autoClose.Start();
    }

    private void Place(Window anchor)
    {
        var s = anchor.DesktopScaling;
        var size = DesiredSize.Width > 0 ? DesiredSize : new Size(CardWidth + 2 * Shadow, 120);
        // The mini card window also has a 12 px transparent margin; line the two cards' right edges up
        // and leave an 8 px gap between them.
        var anchorW = anchor.Bounds.Width;
        var anchorH = anchor.Bounds.Height;
        int x = anchor.Position.X + (int)((anchorW - size.Width) * s);
        int below = anchor.Position.Y + (int)((anchorH - 2 * Shadow + 8) * s);
        int above = anchor.Position.Y - (int)((size.Height - 2 * Shadow + 8) * s);

        var screen = anchor.Screens.ScreenFromWindow(anchor) ?? anchor.Screens.Primary;
        int y = below;
        if (screen is not null)
        {
            var wa = screen.WorkingArea;
            if (below + (int)(size.Height * s) > wa.Bottom) y = above;
            x = Math.Clamp(x, wa.X, Math.Max(wa.X, wa.Right - (int)(size.Width * s)));
        }
        Position = new PixelPoint(x, y);
    }

    public void Dismiss()
    {
        _autoClose.Stop();
        if (!IsVisible) return;
        Hide();
        var done = _closed;
        _closed = null;
        done?.Invoke();
    }
}
