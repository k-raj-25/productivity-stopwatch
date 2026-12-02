using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace ProductivityStopwatch;

/// <summary>A small themed Yes/No dialog (Avalonia has no built-in MessageBox).</summary>
public static class ConfirmDialog
{
    public static Task<bool> Ask(Window owner, string title, string message, string yesText, string noText = "Cancel", bool yesIsDestructive = true)
    {
        var dlg = new Window
        {
            Title = title,
            Width = 360,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            ShowInTaskbar = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        dlg.SetRes(Window.BackgroundProperty, "BgBrush");
        dlg.SetRes(Window.FontFamilyProperty, "UiFont");

        var text = new TextBlock { Text = message, FontSize = 14, TextWrapping = TextWrapping.Wrap };
        text.SetRes(TextBlock.ForegroundProperty, "TextBrush");

        var no = new Button { Content = noText, Classes = { "pill" }, Height = 34, Margin = new Thickness(0, 0, 8, 0) };
        var yes = new Button { Content = yesText, Classes = { "pill", yesIsDestructive ? "stop" : "accent" }, Height = 34 };
        no.Click += (_, _) => dlg.Close(false);
        yes.Click += (_, _) => dlg.Close(true);

        dlg.Content = new StackPanel
        {
            Margin = new Thickness(22, 20),
            Spacing = 18,
            Children =
            {
                text,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Children = { no, yes },
                },
            },
        };
        return dlg.ShowDialog<bool>(owner);
    }
}
