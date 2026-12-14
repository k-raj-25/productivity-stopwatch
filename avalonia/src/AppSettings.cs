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

    /// <summary>settings.json exists but couldn't be read: don't overwrite it with defaults this launch.</summary>
    private bool _readFailed;

    public static AppSettings Load()
    {
        var s = JsonStore.Load<AppSettings>(FilePath, out var failed) ?? new AppSettings();
        s._readFailed = failed;
        return Normalize(s);
    }

    private static AppSettings Normalize(AppSettings s)
    {
        s.SavedTitles ??= new();
        s.TitleSessions ??= new();
        s.SessionTypes ??= SessionCatalog.Defaults(); // null only on first run; an empty list means the user removed them all
        SessionCatalog.All = s.SessionTypes;
        if (SessionCatalog.Find(s.CurrentSession) is null) s.CurrentSession = null;
        return s;
    }

    public void Save()
    {
        if (!_readFailed) JsonStore.Save(FilePath, this);
    }
}
