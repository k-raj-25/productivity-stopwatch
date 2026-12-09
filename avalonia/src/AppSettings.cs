using System.Text.Json;

namespace ProductivityStopwatch;

/// <summary>
/// Same file format as the WPF version. Positions are stored in device-independent units
/// (pixels / display scale), so a shared settings.json means the same thing to both apps.
/// </summary>
public sealed class AppSettings
{
    public string Theme { get; set; } = Themes.Default;
    public string? TaskTitle { get; set; }
    /// <summary>Task titles the user saved, shown in the title dropdown and managed in Settings.</summary>
    public List<string> SavedTitles { get; set; } = new();
    /// <summary>Sessions a timer run can be tagged with (Study, Work, ...). Filled with the defaults on first run.</summary>
    public List<SessionType>? SessionTypes { get; set; }
    /// <summary>Session id picked on the Timer tab; null = untagged.</summary>
    public string? CurrentSession { get; set; }
    /// <summary>Saved title -> session id, so picking a saved title also picks its session.</summary>
    public Dictionary<string, string> TitleSessions { get; set; } = new();
    public bool AchievementPopups { get; set; } = true;
    public bool PopupsInBackground { get; set; } = true;
    public bool AchievementNudge { get; set; } = true;
    public double? CardLeft { get; set; }
    public double? CardTop { get; set; }
    public double? MainLeft { get; set; }
    public double? MainTop { get; set; }
    /// <summary>Mac only: when the "new version available" message was last shown (UTC).</summary>
    public DateTime? LastUpdatePrompt { get; set; }

    private static string FilePath => Path.Combine(Paths.DataDir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return Normalize(JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings());
        }
        catch { /* corrupt or unreadable settings: fall back to defaults */ }
        return Normalize(new AppSettings());
    }

    private static AppSettings Normalize(AppSettings s)
    {
        s.SavedTitles ??= new();
        s.TitleSessions ??= new();
        if (s.SessionTypes is null || s.SessionTypes.Count == 0) s.SessionTypes = SessionCatalog.Defaults();
        SessionCatalog.All = s.SessionTypes;
        if (SessionCatalog.Find(s.CurrentSession) is null) s.CurrentSession = null;
        return s;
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
}
