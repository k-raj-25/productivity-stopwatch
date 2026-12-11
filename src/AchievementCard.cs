using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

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
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        SetResourceReference(FontFamilyProperty, "UiFont");
        Title = "Achievement";

        _autoClose = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        _autoClose.Tick += (_, _) => Dismiss();
        MouseEnter += (_, _) => _autoClose.Stop();
        MouseLeave += (_, _) => { _autoClose.Stop(); _autoClose.Start(); };
        SourceInitialized += (_, _) => MakeToolWindow();
    }

    public IntPtr Handle => new WindowInteropHelper(this).Handle;

    /// <summary>Shows one unlock under (or above, near the bottom of the screen) the mini card.</summary>
    public void ShowUnder(Window anchor, Unlock u, Progress p, Action onOpen, Action closed)
    {
        _closed = closed;
        var card = AchievementUi.UnlockCard(u, p, Dismiss, () => { Dismiss(); onOpen(); }, CardWidth);
        card.Margin = new Thickness(Shadow);
        Content = card;
        Opacity = 0;
        Show();
        UpdateLayout();
        Place(anchor);
        ReassertTopmost();
        // Short fade so it doesn't just blink into place.
        BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
        _autoClose.Stop();
        _autoClose.Start();
    }

    private void Place(Window anchor)
    {
        double w = ActualWidth > 0 ? ActualWidth : CardWidth + 2 * Shadow;
        double h = ActualHeight > 0 ? ActualHeight : 120;
        // The mini card window also has a 12 px transparent margin; line the two cards' right edges up
        // and leave an 8 px gap between them.
        double x = anchor.Left + anchor.ActualWidth - w;
        double below = anchor.Top + anchor.ActualHeight - 2 * Shadow + 8;
        double above = anchor.Top - (h - 2 * Shadow + 8);

        var wa = SystemParameters.WorkArea;
        double y = below + h > wa.Bottom ? above : below;
        x = Math.Clamp(x, wa.Left, Math.Max(wa.Left, wa.Right - w));
        Left = x;
        Top = y;
    }

    public void Dismiss()
    {
        _autoClose.Stop();
        if (!IsVisible) return;
        BeginAnimation(OpacityProperty, null);
        Hide();
        var done = _closed;
        _closed = null;
        done?.Invoke();
    }

    // ---------- Win32 helpers ----------
    private const int GWL_EXSTYLE = -20;
    private const int WS_EX_TOOLWINDOW = 0x00000080, WS_EX_NOACTIVATE = 0x08000000;
    private static readonly IntPtr HWND_TOPMOST = new(-1);
    private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOACTIVATE = 0x0010;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr value);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    /// <summary>Keeps the popup out of Alt+Tab, and clicking it doesn't take focus from the app in front.</summary>
    private void MakeToolWindow()
    {
        var style = GetWindowLongPtr(Handle, GWL_EXSTYLE).ToInt64() | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
        SetWindowLongPtr(Handle, GWL_EXSTYLE, new IntPtr(style));
    }

    private void ReassertTopmost()
    {
        if (Handle != IntPtr.Zero)
            SetWindowPos(Handle, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }
}
