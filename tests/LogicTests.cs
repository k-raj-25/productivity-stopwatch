using System.Text.Json;
using Xunit;

namespace ProductivityStopwatch.Tests;

// Each test uses its own data folder; xUnit runs tests in one class one after another.
public sealed class LogicTests : IDisposable
{
    public LogicTests()
    {
        Paths.DataDir = Path.Combine(Path.GetTempPath(), "ps-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Paths.DataDir);
        SessionCatalog.All = SessionCatalog.Defaults();
    }

    public void Dispose() => Directory.Delete(Paths.DataDir, recursive: true);

    private static string File(string name) => Path.Combine(Paths.DataDir, name);

    [Theory]
    [InlineData(3599, 0)]
    [InlineData(3600, 1)]   // exactly on the boundary counts
    [InlineData(36000, 2)]
    [InlineData(360000, 5)]
    [InlineData(9999999, 5)]
    public void Session_tiers_start_at_their_exact_hour(double seconds, int tier) =>
        Assert.Equal(tier, Tiers.Reached(seconds, overall: false));

    [Fact]
    public void A_badge_unlocks_once_and_is_kept()
    {
        var h = History.Load();
        var ach = new AchievementTracker(h);
        var first = ach.Check("work", TimeSpan.FromHours(1));
        Assert.Equal(new[] { new Unlock("work", 1) }, first);
        Assert.Empty(ach.Check("work", TimeSpan.FromHours(1)));

        // Kept after a restart, even with no history behind it.
        Assert.Equal(1, new AchievementTracker(History.Load()).EarnedTier("work"));
    }

    [Fact]
    public void A_session_named_Overall_gets_its_own_id() =>
        Assert.NotEqual(AchievementTracker.OverallKey, SessionCatalog.NewId("Overall"));

    [Fact]
    public void A_corrupt_history_is_kept_aside_and_replaced()
    {
        System.IO.File.WriteAllText(File("history.json"), "{ not json");
        var h = History.Load();
        Assert.Empty(h.Sessions);
        Assert.False(h.ReadFailed);
        Assert.Single(Directory.GetFiles(Paths.DataDir, "history.json.bad-*"));
    }

    [Fact]
    public void An_unreadable_history_is_never_overwritten()
    {
        var path = File("history.json");
        System.IO.File.WriteAllText(path, "[]");
        History h;
        using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) // locked, like antivirus or sync
            h = History.Load();
        Assert.True(h.ReadFailed);
        h.Add("x", null, DateTime.Now, TimeSpan.FromMinutes(5));
        Assert.Equal("[]", System.IO.File.ReadAllText(path));
    }

    [Fact]
    public void A_run_left_by_a_crash_is_added_on_next_launch()
    {
        var start = DateTime.Now.AddHours(-2);
        History.Load().SaveLive("Essay", "study", start, TimeSpan.FromMinutes(90));

        var h = History.Load(); // "next launch"
        var r = Assert.Single(h.Sessions);
        Assert.Equal(("Essay", "study", 5400.0), (r.Task, r.SessionType, r.Seconds));
        Assert.False(System.IO.File.Exists(File("live.json")));
        Assert.Single(History.Load().Sessions); // not added twice
    }

    [Fact]
    public void Finishing_a_run_clears_the_crash_note()
    {
        var h = History.Load();
        h.SaveLive(null, null, DateTime.Now, TimeSpan.FromMinutes(3));
        h.Add(null, null, DateTime.Now, TimeSpan.FromMinutes(3));
        Assert.False(System.IO.File.Exists(File("live.json")));
        Assert.Single(JsonSerializer.Deserialize<List<SessionRecord>>(System.IO.File.ReadAllText(File("history.json")))!);
    }
}
