using System.Diagnostics;

namespace ProductivityStopwatch;

// Shared by the WPF app (src/) and the Avalonia app (avalonia/src/).

public enum StopwatchState { Ready, Running, Paused, Stopped }

public sealed class StopwatchEngine
{
    private readonly Stopwatch _sw = new();

    public StopwatchState State { get; private set; } = StopwatchState.Ready;
    public TimeSpan Elapsed => _sw.Elapsed;
    public event Action? StateChanged;

    /// <summary>Raised once per finished session (Stop, Reset of a live session, or app exit): start time, duration.</summary>
    public event Action<DateTime, TimeSpan>? SessionEnded;

    private DateTime _sessionStart;

    /// <summary>When the session in progress began.</summary>
    public DateTime SessionStart => _sessionStart;

    /// <summary>Start from zero, resume after a pause, or begin a fresh session after Stop.</summary>
    public void Start()
    {
        if (State == StopwatchState.Running) return;
        if (State == StopwatchState.Stopped) _sw.Reset();
        if (State is StopwatchState.Ready or StopwatchState.Stopped) _sessionStart = DateTime.Now;
        _sw.Start();
        Set(StopwatchState.Running);
    }

    /// <summary>Records the current session if one is in progress (used on Reset and on exit).</summary>
    public void EndLiveSession()
    {
        if (State is StopwatchState.Running or StopwatchState.Paused)
        {
            _sw.Stop();
            SessionEnded?.Invoke(_sessionStart, _sw.Elapsed);
            Set(StopwatchState.Stopped); // so the same session is never recorded twice
        }
    }

    public void Pause()
    {
        if (State != StopwatchState.Running) return;
        _sw.Stop();
        Set(StopwatchState.Paused);
    }

    /// <summary>Ends the session but keeps the final time on screen.</summary>
    public void Stop()
    {
        if (State is not (StopwatchState.Running or StopwatchState.Paused)) return;
        _sw.Stop();
        SessionEnded?.Invoke(_sessionStart, _sw.Elapsed);
        Set(StopwatchState.Stopped);
    }

    public void Reset()
    {
        EndLiveSession();
        _sw.Reset();
        Set(StopwatchState.Ready);
    }

    public void Toggle()
    {
        if (State == StopwatchState.Running) Pause(); else Start();
    }

    private void Set(StopwatchState s)
    {
        State = s;
        StateChanged?.Invoke();
    }

    public static string FormatMain(TimeSpan t) => $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}";
    public static string FormatFraction(TimeSpan t) => $".{t.Milliseconds / 10:00}";
}
