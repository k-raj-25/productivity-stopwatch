using System.Runtime.InteropServices;
using Avalonia.Controls;

namespace ProductivityStopwatch;

/// <summary>
/// The small bits of native window behaviour Avalonia doesn't expose directly:
/// Windows - keep the mini card out of Alt+Tab and re-take the top-most slot.
/// macOS   - make the card a floating panel that shows on every Space and over full-screen apps,
///           and hide the Dock icon while only the card is showing (macOS only lets an "accessory"
///           app put windows over another app's full-screen Space).
/// </summary>
public static class PlatformWindowing
{
    public static void PrepareMiniCard(Window w)
    {
        if (OperatingSystem.IsWindows()) Win.MakeToolWindow(Hwnd(w));
    }

    /// <summary>Called right after the card is shown, and every couple of seconds while it's visible.</summary>
    public static void KeepMiniCardOnTop(Window w)
    {
        try
        {
            if (OperatingSystem.IsWindows()) Win.ReassertTopmost(Hwnd(w));
            else if (OperatingSystem.IsMacOS()) Mac.MakeFloatingPanel(Mac.NSWindowOf(w));
        }
        catch { /* cosmetic: never crash the timer over window chrome */ }
    }

    /// <summary>macOS: true while the main window is hidden and only the floating card shows.</summary>
    public static void SetCardOnlyMode(bool cardOnly)
    {
        if (!OperatingSystem.IsMacOS()) return;
        try { Mac.SetAccessory(cardOnly); } catch { }
    }

    private static IntPtr Hwnd(Window w) => w.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero;

    private static class Win
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private static readonly IntPtr HWND_TOPMOST = new(-1);
        private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_NOACTIVATE = 0x0010;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr value);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        public static void MakeToolWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            var style = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64() | WS_EX_TOOLWINDOW;
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(style));
        }

        public static void ReassertTopmost(IntPtr hwnd)
        {
            if (hwnd != IntPtr.Zero)
                SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }
    }

    private static class Mac
    {
        private const string ObjC = "/usr/lib/libobjc.A.dylib";

        [DllImport(ObjC)] private static extern IntPtr objc_getClass(string name);
        [DllImport(ObjC)] private static extern IntPtr sel_registerName(string name);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern IntPtr Send(IntPtr obj, IntPtr sel);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void SendLong(IntPtr obj, IntPtr sel, long v);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void SendULong(IntPtr obj, IntPtr sel, ulong v);
        [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void SendBool(IntPtr obj, IntPtr sel, [MarshalAs(UnmanagedType.I1)] bool v);

        // NSWindowCollectionBehavior
        private const ulong CanJoinAllSpaces = 1 << 0, Stationary = 1 << 4, IgnoresCycle = 1 << 6, FullScreenAuxiliary = 1 << 8;
        private const long NSStatusWindowLevel = 25; // above normal and floating windows, incl. full-screen apps

        private static IntPtr NSApp => Send(objc_getClass("NSApplication"), sel_registerName("sharedApplication"));

        public static IntPtr NSWindowOf(Window w)
        {
            var h = w.TryGetPlatformHandle();
            if (h is null || h.Handle == IntPtr.Zero) return IntPtr.Zero;
            // Avalonia hands out either the NSWindow itself or its content NSView.
            return h.HandleDescriptor == "NSWindow" ? h.Handle : Send(h.Handle, sel_registerName("window"));
        }

        public static void MakeFloatingPanel(IntPtr nsWindow)
        {
            if (nsWindow == IntPtr.Zero) return;
            SendULong(nsWindow, sel_registerName("setCollectionBehavior:"),
                      CanJoinAllSpaces | Stationary | IgnoresCycle | FullScreenAuxiliary);
            SendLong(nsWindow, sel_registerName("setLevel:"), NSStatusWindowLevel);
            SendBool(nsWindow, sel_registerName("setHidesOnDeactivate:"), false);
        }

        public static void SetAccessory(bool accessory)
        {
            // NSApplicationActivationPolicyRegular = 0 (Dock icon + menu bar), Accessory = 1 (neither)
            SendLong(NSApp, sel_registerName("setActivationPolicy:"), accessory ? 1 : 0);
            if (!accessory) SendBool(NSApp, sel_registerName("activateIgnoringOtherApps:"), true);
        }
    }
}
