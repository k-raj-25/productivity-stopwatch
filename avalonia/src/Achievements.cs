using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;

namespace ProductivityStopwatch;

// Session achievements: shared, UI-free logic. This file is identical in src/ (WPF) and avalonia/src/;
// change both copies together.

/// <summary>A kind of work a timer run is tagged with (Study, Work, ...). Stored in settings.json.</summary>
public sealed class SessionType
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Color { get; set; } = SessionCatalog.OverallColor;
    /// <summary>Badge symbol: study, work, project, reading, exercise, creative, or dot (custom sessions).</summary>
    public string Glyph { get; set; } = "dot";
}

public static class SessionCatalog
{
    public const string OverallColor = "#1A8FE0";
    public const string LockedColor = "#A3A9B4";

    /// <summary>Colours a user can pick for a session they add.</summary>
    public static readonly string[] Palette = { "#2CA9BC", "#E8892B", "#E2543E", "#17A673", "#E84A8A", "#9A5BE8" };

    public static List<SessionType> Defaults() => new()
    {
        new() { Id = "study",    Name = "Study",    Color = "#2CA9BC", Glyph = "study" },
        new() { Id = "work",     Name = "Work",     Color = "#E8892B", Glyph = "work" },
        new() { Id = "project",  Name = "Project",  Color = "#E2543E", Glyph = "project" },
        new() { Id = "reading",  Name = "Reading",  Color = "#17A673", Glyph = "reading" },
        new() { Id = "exercise", Name = "Exercise", Color = "#E84A8A", Glyph = "exercise" },
        new() { Id = "creative", Name = "Creative", Color = "#9A5BE8", Glyph = "creative" },
    };

    /// <summary>The live list (the same object as AppSettings.SessionTypes once the app has started).</summary>
    public static List<SessionType> All { get; set; } = Defaults();

    public static SessionType? Find(string? id) =>
        string.IsNullOrEmpty(id) ? null : All.FirstOrDefault(s => s.Id == id);

    public static string NewId(string name)
    {
        var sb = new StringBuilder();
        foreach (var c in name.ToLowerInvariant())
            if (char.IsLetterOrDigit(c)) sb.Append(c);
        var stem = sb.Length > 0 ? sb.ToString() : "session";
        var id = stem;
        for (int n = 2; All.Any(s => s.Id == id); n++) id = stem + n;
        return id;
    }
}

public static class Tiers
{
    public const int Count = 5;
    public static readonly double[] SessionHours = { 1, 10, 25, 50, 100 };
    public static readonly string[] SessionNames = { "Warm-up", "Regular", "Committed", "Dedicated", "Master" };
    public static readonly double[] OverallHours = { 10, 50, 100, 250, 500 };
    public static readonly string[] OverallNames = { "Getting going", "In the zone", "Centurion", "Marathoner", "Timekeeper" };

    public static double[] Hours(bool overall) => overall ? OverallHours : SessionHours;
    public static string[] Names(bool overall) => overall ? OverallNames : SessionNames;

    /// <summary>Highest tier reached at this many seconds (0 = none yet).</summary>
    public static int Reached(double seconds, bool overall)
    {
        var h = Hours(overall);
        int t = 0;
        while (t < h.Length && seconds >= h[t] * 3600) t++;
        return t;
    }
}

public sealed class EarnedBadge
{
    public string Key { get; set; } = "";
    public int Tier { get; set; }
    public DateTime Earned { get; set; }
}

/// <summary>A badge that was just earned. Key is a session id, or "overall".</summary>
public sealed record Unlock(string Key, int Tier)
{
    public bool IsOverall => Key == AchievementTracker.OverallKey;
}

/// <summary>Where one session (or the overall total) stands.</summary>
public sealed record Progress(string Key, double Seconds, int Tier, int EarnedTier)
{
    public bool IsOverall => Key == AchievementTracker.OverallKey;
    /// <summary>Badge to show: the higher of what the time reaches now and what was earned before.</summary>
    public int ShownTier => Math.Max(Tier, EarnedTier);
    public double? NextHours => ShownTier < Tiers.Count ? Tiers.Hours(IsOverall)[ShownTier] : null;
    public string? NextName => ShownTier < Tiers.Count ? Tiers.Names(IsOverall)[ShownTier] : null;
    public double Fraction => NextHours is double n ? Math.Clamp(Seconds / (n * 3600), 0, 1) : 1;
}

/// <summary>Counts time per session from History and records earned badges in achievements.json.</summary>
public sealed class AchievementTracker
{
    public const string OverallKey = "overall";
    private static string FilePath => Path.Combine(Paths.DataDir, "achievements.json");

    private readonly History _history;
    private readonly Dictionary<string, double> _saved = new();
    private double _savedTotal;

    public List<EarnedBadge> Earned { get; private set; } = new();

    /// <summary>Raised after badges are recorded (by a live check or after a history change).</summary>
    public event Action? Changed;

    public AchievementTracker(History history)
    {
        _history = history;
        Load();
        Recount();
        _history.Changed += () => { Recount(); Changed?.Invoke(); };
    }

    private void Recount()
    {
        _saved.Clear();
        _savedTotal = 0;
        foreach (var s in _history.Sessions)
        {
            _savedTotal += s.Seconds;
            if (string.IsNullOrEmpty(s.SessionType)) continue;
            _saved[s.SessionType] = _saved.GetValueOrDefault(s.SessionType) + s.Seconds;
        }
    }

    public double SecondsFor(string key, string? liveSession, TimeSpan live)
    {
        if (key == OverallKey) return _savedTotal + live.TotalSeconds;
        var s = _saved.GetValueOrDefault(key);
        return key == liveSession ? s + live.TotalSeconds : s;
    }

    public int EarnedTier(string key) => Earned.Where(e => e.Key == key).Select(e => e.Tier).DefaultIfEmpty(0).Max();

    public Progress ProgressFor(string key, string? liveSession, TimeSpan live)
    {
        var sec = SecondsFor(key, liveSession, live);
        return new Progress(key, sec, Tiers.Reached(sec, key == OverallKey), EarnedTier(key));
    }

    /// <summary>
    /// Records every tier newly crossed by the saved time plus the live run, and returns them
    /// (lowest first). Pass silent=true at start-up so old history doesn't flood the screen.
    /// </summary>
    public IReadOnlyList<Unlock> Check(string? liveSession, TimeSpan live, bool allSessions = false)
    {
        var keys = new List<string> { OverallKey };
        if (allSessions) keys.AddRange(_saved.Keys);
        else if (!string.IsNullOrEmpty(liveSession)) keys.Add(liveSession);

        var found = new List<Unlock>();
        foreach (var key in keys.Distinct())
        {
            var reached = Tiers.Reached(SecondsFor(key, liveSession, live), key == OverallKey);
            for (int t = EarnedTier(key) + 1; t <= reached; t++)
            {
                Earned.Add(new EarnedBadge { Key = key, Tier = t, Earned = DateTime.Now });
                found.Add(new Unlock(key, t));
            }
        }
        if (found.Count > 0)
        {
            Save();
            Changed?.Invoke();
        }
        // Session badges before the overall one, lower tiers first.
        return found.OrderBy(u => u.IsOverall).ThenBy(u => u.Tier).ToList();
    }

    /// <summary>The closest badge within <paramref name="window"/> of the live run, if any.</summary>
    public (Unlock Next, TimeSpan Remaining)? Nudge(string? liveSession, TimeSpan live, TimeSpan window)
    {
        (Unlock, TimeSpan)? best = null;
        foreach (var key in string.IsNullOrEmpty(liveSession) ? new[] { OverallKey } : new[] { liveSession, OverallKey })
        {
            var p = ProgressFor(key, liveSession, live);
            if (p.NextHours is not double next) continue;
            var left = TimeSpan.FromSeconds(next * 3600 - p.Seconds);
            if (left <= TimeSpan.Zero || left > window) continue;
            if (best is null || left < best.Value.Item2) best = (new Unlock(key, p.ShownTier + 1), left);
        }
        return best;
    }

    public int TotalEarned => Earned.Count;

    private void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                Earned = JsonSerializer.Deserialize<List<EarnedBadge>>(File.ReadAllText(FilePath)) ?? new();
        }
        catch
        {
            try { File.Copy(FilePath, FilePath + ".bad", overwrite: true); } catch { }
        }
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Earned, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch { /* never crash the timer over an achievements write */ }
    }
}

/// <summary>Words for badges, shared by the toast, the background popup and the Achievements tab.</summary>
public static class AchievementText
{
    public static string Name(string key) =>
        key == AchievementTracker.OverallKey ? "All sessions" : SessionCatalog.Find(key)?.Name ?? "Removed session";

    public static string Color(string key) =>
        key == AchievementTracker.OverallKey ? SessionCatalog.OverallColor : SessionCatalog.Find(key)?.Color ?? SessionCatalog.LockedColor;

    public static string Glyph(string key) =>
        key == AchievementTracker.OverallKey ? "overall" : SessionCatalog.Find(key)?.Glyph ?? "dot";

    public static string TierName(Unlock u) => Tiers.Names(u.IsOverall)[u.Tier - 1];

    public static string Title(Unlock u)
    {
        var h = Tiers.Hours(u.IsOverall)[u.Tier - 1];
        var hours = h == 1 ? "1 hour" : $"{h:0} hours";
        return u.IsOverall ? $"{hours} focused" : $"{hours} of {Name(u.Key)}";
    }

    public static string Label(Unlock u) =>
        (u.Tier == Tiers.Count ? "Top tier unlocked · " : "Achievement unlocked · ") + TierName(u);

    /// <summary>"14 h 20 m", "25 m".</summary>
    public static string Hours(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours} h {t.Minutes:00} m" : $"{t.Minutes} m";
    }

    /// <summary>"8 min to Work 25 h".</summary>
    public static string Nudge(Unlock next, TimeSpan left)
    {
        var mins = Math.Max(1, (int)Math.Ceiling(left.TotalMinutes));
        var h = Tiers.Hours(next.IsOverall)[next.Tier - 1];
        return next.IsOverall ? $"{mins} min to {h:0} h total" : $"{mins} min to {Name(next.Key)} {h:0} h";
    }
}

/// <summary>
/// The Stopwatch medal badge as path data on a 256x256 canvas, one string per layer, all filled in
/// one colour. Each string starts with F0 (even-odd, for cut-outs) or F1, which both WPF and
/// Avalonia path markup understand. Same geometry as achievements/badges/*.svg.
/// </summary>
public static class BadgeArt
{
    private const double Cx = 128, Cy = 140;

    private static readonly Dictionary<string, string> Glyphs = new()
    {
        ["study"] = "M 128.0,100.85 L 178.75,124.05 L 158.45,133.47 V 155.95 Q 128.0,171.9 97.55,155.95 V 133.47 L 77.25,124.05 Z M 168.6,132.75 H 174.4 V 157.4 Q 174.4,160.3 171.5,160.3 Q 168.6,160.3 168.6,157.4 Z",
        ["work"] = "M 107.7,118.25 V 106.65 Q 107.7,99.4 114.95,99.4 H 141.05 Q 148.3,99.4 148.3,106.65 V 118.25 H 139.6 V 108.1 H 116.4 V 118.25 Z M 91.75,118.25 H 164.25 A 10.15,10.15 0 0 1 174.4,128.4 V 164.65 A 10.15,10.15 0 0 1 164.25,174.8 H 91.75 A 10.15,10.15 0 0 1 81.6,164.65 V 128.4 A 10.15,10.15 0 0 1 91.75,118.25 Z",
        ["project"] = "M 88.85,103.75 Q 88.85,99.4 93.2,99.4 H 168.6 L 152.65,122.6 L 168.6,145.8 H 100.45 V 176.25 Q 100.45,180.6 94.65,180.6 Q 88.85,180.6 88.85,176.25 Z",
        ["reading"] = "M 123.65,112.45 C 110.6,102.3 94.65,100.85 78.7,103.75 V 169.0 C 94.65,166.1 110.6,167.55 123.65,176.25 Z M 132.35,112.45 C 145.4,102.3 161.35,100.85 177.3,103.75 V 169.0 C 161.35,166.1 145.4,167.55 132.35,176.25 Z",
        ["exercise"] = "M 80.15,118.25 Q 80.15,111.0 87.4,111.0 H 91.75 Q 99.0,111.0 99.0,118.25 V 134.2 H 157.0 V 118.25 Q 157.0,111.0 164.25,111.0 H 168.6 Q 175.85,111.0 175.85,118.25 V 161.75 Q 175.85,169.0 168.6,169.0 H 164.25 Q 157.0,169.0 157.0,161.75 V 145.8 H 99.0 V 161.75 Q 99.0,169.0 91.75,169.0 H 87.4 Q 80.15,169.0 80.15,161.75 Z",
        ["creative"] = "M 128.0,95.05 C 132.35,125.5 141.05,135.65 172.95,140.0 C 141.05,144.35 132.35,154.5 128.0,184.95 C 123.65,154.5 114.95,144.35 83.05,140.0 C 114.95,135.65 123.65,125.5 128.0,95.05 Z",
        ["dot"] = "M 97.55,140.0 A 30.45,30.45 0 1 1 158.45,140.0 A 30.45,30.45 0 1 1 97.55,140.0 Z",
        // Overall: the Mini Timer logo pill cut out of the face, with its dot and pause bars filled back in.
        ["overall"] = "M 107.12,108.68 H 148.88 A 31.32,31.32 0 0 1 180.2,140.0 V 140.0 A 31.32,31.32 0 0 1 148.88,171.32 H 107.12 A 31.32,31.32 0 0 1 75.8,140.0 V 140.0 A 31.32,31.32 0 0 1 107.12,108.68 Z",
    };

    private const string OverallBack = "M 94.94,140.0 A 12.18,12.18 0 1 1 119.3,140.0 A 12.18,12.18 0 1 1 94.94,140.0 Z M 138.88,126.08 H 142.35 A 3.04,3.04 0 0 1 145.4,129.12 V 150.88 A 3.04,3.04 0 0 1 142.35,153.92 H 138.88 A 3.04,3.04 0 0 1 135.83,150.88 V 129.12 A 3.04,3.04 0 0 1 138.88,126.08 Z M 155.41,126.08 H 158.88 A 3.04,3.04 0 0 1 161.93,129.12 V 150.88 A 3.04,3.04 0 0 1 158.88,153.92 H 155.41 A 3.04,3.04 0 0 1 152.36,150.88 V 129.12 A 3.04,3.04 0 0 1 155.41,126.08 Z";

    // The stopwatch crown: stem + cap, sitting in the gap at the top of the bezel.
    private const string Crown = "M 123,18 H 133 A 3,3 0 0 1 136,21 V 37 A 3,3 0 0 1 133,40 H 123 A 3,3 0 0 1 120,37 V 21 A 3,3 0 0 1 123,18 Z M 111,8 H 145 A 7,7 0 0 1 152,15 V 15 A 7,7 0 0 1 145,22 H 111 A 7,7 0 0 1 104,15 V 15 A 7,7 0 0 1 111,8 Z";

    /// <param name="glyph">A session's Glyph, or "overall".</param>
    /// <param name="tier">1-5 when earned; ignored when locked.</param>
    public static IReadOnlyList<string> Layers(string glyph, int tier, bool locked)
    {
        var layers = new List<string>();
        var cut = glyph == "overall" && locked ? Glyphs["dot"] : Glyphs.GetValueOrDefault(glyph) ?? Glyphs["dot"];
        bool full = !locked && tier >= Tiers.Count;

        if (locked)
        {
            layers.Add("F0 " + Circle(70) + " " + Circle(62));
            layers.Add("F1 " + cut);
        }
        else
        {
            layers.Add("F0 " + Circle(70) + " " + cut);
            if (glyph == "overall") layers.Add("F1 " + OverallBack);
        }

        if (full)
        {
            layers.Add("F0 " + Circle(104) + " " + Circle(82));
        }
        else
        {
            const double gap = 9;
            var earned = new StringBuilder();
            var track = new StringBuilder();
            for (int i = 0; i < Tiers.Count; i++)
            {
                double a0 = -90 + i * 72 + gap / 2, a1 = -90 + (i + 1) * 72 - gap / 2;
                if (!locked && i < tier) earned.Append(Band(82, 104, a0, a1)).Append(' ');
                else track.Append(Band(89, 97, a0, a1)).Append(' ');
            }
            if (earned.Length > 0) layers.Add("F1 " + earned.ToString().Trim());
            if (track.Length > 0) layers.Add("F1 " + track.ToString().Trim());
        }
        layers.Add("F1 " + Crown);
        return layers;
    }

    private static string N(double v) => Math.Round(v, 2).ToString(CultureInfo.InvariantCulture);

    private static string Circle(double r) =>
        $"M {N(Cx - r)},{N(Cy)} A {N(r)},{N(r)} 0 1 1 {N(Cx + r)},{N(Cy)} A {N(r)},{N(r)} 0 1 1 {N(Cx - r)},{N(Cy)} Z";

    private static string Band(double r0, double r1, double a0, double a1)
    {
        (double x, double y) P(double r, double a) =>
            (Cx + r * Math.Cos(a * Math.PI / 180), Cy + r * Math.Sin(a * Math.PI / 180));
        var (x0, y0) = P(r1, a0); var (x1, y1) = P(r1, a1);
        var (x2, y2) = P(r0, a1); var (x3, y3) = P(r0, a0);
        return $"M {N(x0)},{N(y0)} A {N(r1)},{N(r1)} 0 0 1 {N(x1)},{N(y1)} L {N(x2)},{N(y2)} A {N(r0)},{N(r0)} 0 0 0 {N(x3)},{N(y3)} Z";
    }
}
