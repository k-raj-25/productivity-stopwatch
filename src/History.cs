using System.IO;
using System.Text.Json;

namespace ProductivityStopwatch;

public sealed class SessionRecord
{
    public string? Task { get; set; }
    /// <summary>Session id (study, work, ... or a custom one); null for untagged runs.</summary>
    public string? SessionType { get; set; }
    public DateTime Start { get; set; }
    public DateTime End { get; set; }
    public double Seconds { get; set; }

    [System.Text.Json.Serialization.JsonIgnore]
    public TimeSpan Duration => TimeSpan.FromSeconds(Seconds);
}

/// <summary>Finished sessions, stored in %APPDATA%\ProductivityStopwatch\history.json.</summary>
public sealed class History
{
    private static string FilePath => Path.Combine(Paths.DataDir, "history.json");

    public List<SessionRecord> Sessions { get; private set; } = new();
    public event Action? Changed;

    public static History Load()
    {
        var h = new History();
        try
        {
            if (File.Exists(FilePath))
                h.Sessions = JsonSerializer.Deserialize<List<SessionRecord>>(File.ReadAllText(FilePath)) ?? new();
        }
        catch
        {
            // Keep an unreadable file aside rather than overwriting it.
            try { File.Copy(FilePath, FilePath + ".bad", overwrite: true); } catch { }
        }
        return h;
    }

    public void Add(string? task, string? sessionType, DateTime start, TimeSpan duration)
    {
        if (duration < TimeSpan.FromSeconds(1)) return; // ignore accidental taps
        Sessions.Add(new SessionRecord
        {
            Task = string.IsNullOrWhiteSpace(task) ? null : task.Trim(),
            SessionType = string.IsNullOrEmpty(sessionType) ? null : sessionType,
            Start = start,
            End = DateTime.Now,
            Seconds = Math.Round(duration.TotalSeconds, 2),
        });
        Save();
    }

    public void Remove(SessionRecord r)
    {
        if (Sessions.Remove(r)) Save();
    }

    public void Clear()
    {
        Sessions.Clear();
        Save();
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(Sessions, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch { /* never crash the timer over a history write */ }
        Changed?.Invoke();
    }

    public static string FormatDuration(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes:00}m"
        : t.TotalMinutes >= 1 ? $"{t.Minutes}m {t.Seconds:00}s"
        : $"{t.Seconds}s";
}
