using System.IO;
using System.Text.Json;

namespace ProductivityStopwatch;

// Shared by the WPF app (src/) and the Avalonia app (avalonia/src/): both compile this one file.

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

/// <summary>Finished sessions, stored as history.json in <see cref="Paths.DataDir"/>.</summary>
public sealed class History
{
    private static string FilePath => Path.Combine(Paths.DataDir, "history.json");
    /// <summary>The run in progress, written every few seconds so a crash or power cut doesn't lose it.</summary>
    private static string LivePath => Path.Combine(Paths.DataDir, "live.json");

    public List<SessionRecord> Sessions { get; private set; } = new();
    public event Action? Changed;

    /// <summary>
    /// True when history.json exists but couldn't be read (locked by another program, no permission...).
    /// Saving would then replace the real history with a nearly empty list, so nothing is written this launch.
    /// </summary>
    public bool ReadFailed { get; private set; }

    public static History Load()
    {
        var h = new History();
        h.Sessions = JsonStore.Load<List<SessionRecord>>(FilePath, out var failed) ?? new();
        h.ReadFailed = failed;
        h.RecoverLive();
        return h;
    }

    public void Add(string? task, string? sessionType, DateTime start, TimeSpan duration, DateTime? end = null)
    {
        if (duration >= TimeSpan.FromSeconds(1)) // ignore accidental taps
        {
            Sessions.Add(new SessionRecord
            {
                Task = string.IsNullOrWhiteSpace(task) ? null : task.Trim(),
                SessionType = string.IsNullOrEmpty(sessionType) ? null : sessionType,
                Start = start,
                End = end ?? DateTime.Now,
                Seconds = Math.Round(duration.TotalSeconds, 2),
            });
            Save();
        }
        ClearLive();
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
        if (!ReadFailed) JsonStore.Save(FilePath, Sessions);
        Changed?.Invoke();
    }

    // ---------- The run in progress ----------
    private sealed class LiveRun
    {
        public string? Task { get; set; }
        public string? SessionType { get; set; }
        public DateTime Start { get; set; }
        public double Seconds { get; set; }
        public DateTime Saved { get; set; }
    }

    /// <summary>Notes the run in progress. Called every few seconds while the stopwatch is running or paused.</summary>
    public void SaveLive(string? task, string? sessionType, DateTime start, TimeSpan elapsed)
    {
        if (ReadFailed) return;
        JsonStore.Save(LivePath, new LiveRun
        {
            Task = task, SessionType = sessionType, Start = start,
            Seconds = elapsed.TotalSeconds, Saved = DateTime.Now,
        });
    }

    public void ClearLive()
    {
        try { File.Delete(LivePath); } catch { }
    }

    /// <summary>A live.json left behind means the app didn't close normally: keep that run.</summary>
    private void RecoverLive()
    {
        if (ReadFailed || !File.Exists(LivePath)) return;
        var live = JsonStore.Load<LiveRun>(LivePath, out _);
        if (live is not null)
            Add(live.Task, live.SessionType, live.Start, TimeSpan.FromSeconds(live.Seconds), live.Saved);
        ClearLive();
    }

    public static string FormatDuration(TimeSpan t) =>
        t.TotalHours >= 1 ? $"{(int)t.TotalHours}h {t.Minutes:00}m"
        : t.TotalMinutes >= 1 ? $"{t.Minutes}m {t.Seconds:00}s"
        : $"{t.Seconds}s";
}

/// <summary>Reads and writes the app's small JSON files safely.</summary>
public static class JsonStore
{
    /// <summary>
    /// Reads a JSON file. A file that isn't valid JSON is copied aside as name.bad-yyyyMMdd-HHmmss and
    /// treated as missing. Any other error (locked, no permission) sets <paramref name="readFailed"/>,
    /// so the caller can avoid overwriting a good file it simply couldn't read.
    /// </summary>
    public static T? Load<T>(string path, out bool readFailed) where T : class
    {
        readFailed = false;
        if (!File.Exists(path)) return null;
        string text;
        try { text = File.ReadAllText(path); }
        catch { readFailed = true; return null; }
        try { return JsonSerializer.Deserialize<T>(text); }
        catch (JsonException)
        {
            try { File.Copy(path, $"{path}.bad-{DateTime.Now:yyyyMMdd-HHmmss}", overwrite: true); } catch { }
            return null;
        }
    }

    /// <summary>Writes to a temp file first, then swaps it in, so a crash mid-write never leaves half a file.</summary>
    public static void Save<T>(string path, T value)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true }));
            File.Move(tmp, path, overwrite: true);
        }
        catch { /* never crash the timer over a file write */ }
    }
}
