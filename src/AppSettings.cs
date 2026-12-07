using System.IO;
using System.Text.Json;
using System.Windows;

namespace ProductivityStopwatch;

public sealed class AppSettings
{
    public string Theme { get; set; } = "Paper";
    public string? TaskTitle { get; set; }
    /// <summary>Task titles the user saved, shown in the title dropdown and managed in Settings.</summary>
    public List<string> SavedTitles { get; set; } = new();
    public double? CardLeft { get; set; }
    public double? CardTop { get; set; }
    public double? MainLeft { get; set; }
    public double? MainTop { get; set; }

    private static string FilePath => Path.Combine(Paths.DataDir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch { /* corrupt or unreadable settings: fall back to defaults */ }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* never crash the timer over a settings write */ }
    }

    /// <summary>True when a window of this size at (left, top) would be mostly visible on the current desktop.</summary>
    public static bool IsOnScreen(double left, double top, double width, double height)
    {
        double vl = SystemParameters.VirtualScreenLeft, vt = SystemParameters.VirtualScreenTop;
        double vr = vl + SystemParameters.VirtualScreenWidth, vb = vt + SystemParameters.VirtualScreenHeight;
        return left >= vl - width / 2 && top >= vt && left + width / 2 <= vr && top + height / 2 <= vb;
    }
}
