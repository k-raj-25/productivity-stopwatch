using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace ProductivityStopwatch;

// Sessions and achievements: the session picker, live badge checks, the toast / background popup,
// the nudge on the mini card, the Achievements tab and the Sessions part of Settings.
public partial class MainWindow
{
    private static readonly TimeSpan NudgeWindow = TimeSpan.FromMinutes(15);

    private AchievementTracker _ach = null!;
    private readonly AchievementCard _achCard = new();
    private readonly Queue<Unlock> _pendingUnlocks = new();
    private bool _showingUnlock;
    private DispatcherTimer? _toastTimer;
    private DateTime _sessionPopupClosedAt;
    private DateTime _lastAchievementCheck;
    private DateTime _lastLiveSave;
    private DateTime _renderedDay;
    private string? _stripKey;
    private string _newSessionColor = SessionCatalog.Palette[0];

    private void InitAchievements()
    {
        if (_settings.SessionTypes is { Count: > 0 } list) SessionCatalog.All = list;
        _ach = new AchievementTracker(_history);
        // Badges already earned by old history are recorded quietly, without a popup each.
        _ach.Check(null, TimeSpan.Zero, allSessions: true);
        _ach.Changed += () => { if (AchievementsView.Visibility == Visibility.Visible) RenderAchievements(); };

        NewSessionBox.TextChanged += (_, _) => OnNewSessionChanged();
        NewSessionBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter) { AddSession(); e.Handled = true; }
            else if (e.Key == Key.Escape) { DropFocus(); e.Handled = true; }
        };
        AddSessionBtn.Click += (_, _) => AddSession();

        RefreshSessionChip();
        RenderToday();
        _history.Changed += RenderToday;
        RenderSessionsSettings();
        RenderNewSessionSwatches();
        RenderAchievementToggles();
        OnNewSessionChanged();
        RefreshProgressStrip();
    }

    /// <summary>Takes focus out of any text box so Space / S / R work again.</summary>
    private void DropFocus()
    {
        Keyboard.ClearFocus();
        FocusManager.SetFocusedElement(this, this);
    }

    /// <summary>Runs <paramref name="action"/> once after <paramref name="delay"/>.</summary>
    private static DispatcherTimer After(TimeSpan delay, Action action)
    {
        var t = new DispatcherTimer { Interval = delay };
        t.Tick += (_, _) => { t.Stop(); action(); };
        t.Start();
        return t;
    }

    // ---------- Picking a session ----------
    private void OnSessionBtn(object sender, RoutedEventArgs e) => ToggleSessionPopup();

    private void OnSessionPopupClosed(object? sender, EventArgs e) => _sessionPopupClosedAt = DateTime.UtcNow;

    private void ToggleSessionPopup()
    {
        // StaysOpen=False closes the popup on this same click; don't reopen it straight away.
        if (SessionPopup.IsOpen || (DateTime.UtcNow - _sessionPopupClosedAt).TotalMilliseconds < 250)
        {
            SessionPopup.IsOpen = false;
            return;
        }
        SessionList.Children.Clear();
        foreach (var s in SessionCatalog.All)
        {
            var p = _ach.ProgressFor(s.Id, LiveSession, LiveElapsed);
            SessionList.Children.Add(SessionRow(AchievementUi.Badge(s.Id, p.ShownTier, 22), s.Name,
                                                AchievementText.Hours(p.Seconds), s.Id == _settings.CurrentSession,
                                                () => SetSession(s.Id)));
        }
        SessionList.Children.Add(SessionRow(null, "No session", "", _settings.CurrentSession is null, () => SetSession(null)));
        var hint = AchievementUi.Text("Untagged time still counts toward overall badges.", 11.5, "SubTextBrush", wrap: true);
        hint.Margin = new Thickness(10, 2, 10, 6);
        SessionList.Children.Add(hint);
        SessionPopup.IsOpen = true;
    }

    private UIElement SessionRow(FrameworkElement? badge, string name, string hours, bool selected, Action pick)
    {
        var dock = new DockPanel();
        var h = AchievementUi.Text(hours, 12, "SubTextBrush");
        h.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(h, Dock.Right);
        dock.Children.Add(h);
        if (badge is not null)
        {
            badge.Margin = new Thickness(0, 0, 10, 0);
            DockPanel.SetDock(badge, Dock.Left);
            dock.Children.Add(badge);
        }
        var n = AchievementUi.Text(name, 14, badge is null ? "SubTextBrush" : "TextBrush", bold: selected);
        n.VerticalAlignment = VerticalAlignment.Center;
        dock.Children.Add(n);
        var row = new Button
        {
            Style = (Style)FindResource("ListRowButton"),
            Height = 36,
            Content = dock,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        if (selected) row.SetResourceReference(BackgroundProperty, "BgBrush");
        row.Click += (_, _) => pick();
        return row;
    }

    private async void SetSession(string? id)
    {
        SessionPopup.IsOpen = false;
        var newId = SessionCatalog.Find(id)?.Id;
        // A run is saved under the session picked when it ends, so switching mid-run moves all of it: ask first.
        if (newId != _settings.CurrentSession && LiveElapsed >= TimeSpan.FromMinutes(1))
        {
            var msg = $"Count this run's {AchievementText.Hours(LiveElapsed.TotalSeconds)} as {SessionCatalog.Find(newId)?.Name ?? "no session"}? The whole run moves there.";
            if (!await AskInline(msg, "Move run")) return;
        }
        _settings.CurrentSession = newId;
        // Remember the session for a saved title, so picking the title picks it again.
        var title = _settings.TaskTitle;
        if (!string.IsNullOrEmpty(title) && IsSaved(title))
        {
            var key = _settings.SavedTitles.First(t => string.Equals(t, title, StringComparison.CurrentCultureIgnoreCase));
            if (_settings.CurrentSession is { } s) _settings.TitleSessions[key] = s;
            else _settings.TitleSessions.Remove(key);
        }
        _settings.Save();
        RefreshSessionChip();
        RefreshProgressStrip();
        DropFocus();
    }

    private void RefreshSessionChip()
    {
        var s = SessionCatalog.Find(_settings.CurrentSession);
        SessionChipHost.Content = AchievementUi.Chip(s);
        _card.SetSession(s);
        DialSession.Text = s?.Name ?? "No session";
    }

    /// <summary>"Today" heading and the week chart on the Timer tab.</summary>
    private void RenderToday()
    {
        _renderedDay = DateTime.Today;
        var today = _history.Sessions.Where(r => r.Start.Date == DateTime.Today).ToList();
        TodaySummary.Text = today.Count == 0
            ? "Nothing tracked yet today."
            : $"{today.Count} {(today.Count == 1 ? "run" : "runs")} · {AchievementText.Hours(today.Sum(r => r.Seconds))}";
        WeekTotalText.Text = WeekChart.WeekTotal(_history);
        WeekChartHost.Content = WeekChart.Build(_history);
    }

    private string? LiveSession => _settings.CurrentSession;

    /// <summary>Time of the run in progress that isn't in History yet (zero once it's stopped and saved).</summary>
    private TimeSpan LiveElapsed =>
        _engine.State is StopwatchState.Running or StopwatchState.Paused ? _engine.Elapsed : TimeSpan.Zero;

    // ---------- Live checks (once a second, from the display tick) ----------
    private void AchievementTick()
    {
        if (_ach is null) return;
        var now = DateTime.UtcNow;
        if (now - _lastAchievementCheck < TimeSpan.FromSeconds(1)) return;
        _lastAchievementCheck = now;

        foreach (var u in _ach.Check(LiveSession, LiveElapsed)) QueueUnlock(u);
        RefreshProgressStrip();
        RefreshNudge();

        // Note the run in progress every 10 s, so a crash or power cut loses at most that much.
        if (LiveElapsed > TimeSpan.Zero && now - _lastLiveSave >= TimeSpan.FromSeconds(10))
        {
            _lastLiveSave = now;
            _history.SaveLive(_settings.TaskTitle, _settings.CurrentSession, _engine.SessionStart, LiveElapsed);
        }
        // Left open past midnight: move "Today" and the week chart on to the new day.
        if (DateTime.Today != _renderedDay) RenderToday();
    }

    private void RefreshNudge()
    {
        if (!_settings.AchievementNudge || _engine.State != StopwatchState.Running ||
            _ach.Nudge(LiveSession, LiveElapsed, NudgeWindow) is not { } n)
        {
            _card.SetNudge(null, 0, "");
            return;
        }
        var p = _ach.ProgressFor(n.Next.Key, LiveSession, LiveElapsed);
        _card.SetNudge(n.Next, p.Fraction, AchievementText.Nudge(n.Next, n.Remaining));
    }

    private void RefreshProgressStrip()
    {
        var key = LiveSession ?? AchievementTracker.OverallKey;
        var p = _ach.ProgressFor(key, LiveSession, LiveElapsed);
        var color = AchievementText.Color(key);
        var text = p.NextHours is double next
            ? $"{AchievementText.Name(key)} {AchievementText.Hours(p.Seconds)} of {next:0} h"
            : $"{AchievementText.Name(key)} {AchievementText.Hours(p.Seconds)} · top tier";
        // Called every second: only rebuild when something visible changed.
        var stripKey = $"{key}|{text}|{p.ShownTier}|{p.Fraction:0.000}";
        if (stripKey == _stripKey) return;
        _stripKey = stripKey;
        var label = AchievementUi.Text(text, 12, "SubTextBrush");
        label.VerticalAlignment = VerticalAlignment.Center;
        label.Margin = new Thickness(10, 0, 0, 0);
        DockPanel.SetDock(label, Dock.Right);
        var badge = AchievementUi.Badge(key, p.ShownTier, 20);
        badge.Margin = new Thickness(0, 0, 10, 0);
        DockPanel.SetDock(badge, Dock.Left);
        var bar = AchievementUi.Bar(p.Fraction, color, 4);
        bar.VerticalAlignment = VerticalAlignment.Center;
        var dock = new DockPanel { Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = "Open Achievements" };
        dock.MouseLeftButtonUp += (_, _) => ShowTab(AchievementsTab);
        dock.Children.Add(badge);
        dock.Children.Add(label);
        dock.Children.Add(bar);
        ProgressStrip.Content = dock;
    }

    // ---------- Showing unlocks ----------
    private void QueueUnlock(Unlock u)
    {
        if (!_settings.AchievementPopups) return;
        _pendingUnlocks.Enqueue(u);
        if (!_showingUnlock) ShowNextUnlock();
    }

    private void ShowNextUnlock()
    {
        if (_pendingUnlocks.Count == 0) { _showingUnlock = false; return; }
        _showingUnlock = true;
        var u = _pendingUnlocks.Dequeue();
        var p = _ach.ProgressFor(u.Key, LiveSession, LiveElapsed);

        // In the background the mini card is on screen: the popup goes under it.
        if (_card.IsVisible && _settings.PopupsInBackground)
            _achCard.ShowUnder(_card, u, p, OpenAchievementsFromPopup, AfterUnlockClosed);
        else
            ShowToast(u, p);
    }

    private void AfterUnlockClosed() => After(TimeSpan.FromSeconds(1), ShowNextUnlock);

    private void ShowToast(Unlock u, Progress p)
    {
        ToastHost.Content = AchievementUi.UnlockCard(u, p, CloseToast, () => { CloseToast(); ShowTab(AchievementsTab); }, 330);
        ToastHost.Visibility = Visibility.Visible;
        _toastTimer?.Stop();
        _toastTimer = After(TimeSpan.FromSeconds(6), CloseToast);
    }

    private void CloseToast()
    {
        _toastTimer?.Stop();
        if (ToastHost.Visibility != Visibility.Visible) return;
        ToastHost.Visibility = Visibility.Collapsed;
        ToastHost.Content = null;
        AfterUnlockClosed();
    }

    private void OpenAchievementsFromPopup()
    {
        RestoreFromCard();
        ShowTab(AchievementsTab);
    }

    // ---------- Achievements tab ----------
    private void RenderAchievements()
    {
        AchievementsPanel.Children.Clear();
        var live = LiveElapsed;

        // Overall card
        var o = _ach.ProgressFor(AchievementTracker.OverallKey, LiveSession, live);
        var total = AchievementUi.Text(AchievementText.Hours(o.Seconds), 22, "TextBrush", bold: true);
        var sub = o.NextHours is double on
            ? $"{AchievementText.Hours(on * 3600 - o.Seconds)} to {o.NextName} ({on:0} h) · {_ach.TotalEarned} badges earned"
            : $"Every overall badge earned · {_ach.TotalEarned} badges earned";
        var words = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                AchievementUi.Text("All sessions", 12, "SubTextBrush"),
                total,
                WithMargin(AchievementUi.Bar(o.Fraction, SessionCatalog.OverallColor), new Thickness(0, 6, 0, 5)),
                AchievementUi.Text(sub, 12, "SubTextBrush"),
            },
        };
        var ob = AchievementUi.Badge(AchievementTracker.OverallKey, o.ShownTier, 56);
        ob.Margin = new Thickness(0, 0, 16, 0);
        DockPanel.SetDock(ob, Dock.Left);
        var overall = new Border
        {
            CornerRadius = new CornerRadius(20),
            Padding = new Thickness(20, 18, 20, 18),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(0, 0, 0, 20),
            Child = new DockPanel { Children = { ob, words } },
        };
        overall.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
        overall.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        AchievementsPanel.Children.Add(overall);

        var head = AchievementUi.Text("Sessions", 13, "TextBrush", bold: true);
        head.Margin = new Thickness(2, 0, 2, 8);
        AchievementsPanel.Children.Add(head);

        // Most time first, so the sessions you use most sit at the top.
        var rows = SessionCatalog.All
            .Select(s => (s, p: _ach.ProgressFor(s.Id, LiveSession, live)))
            .OrderByDescending(x => x.p.Seconds);
        // All sessions in one card, divided by hairlines.
        var list = new StackPanel();
        foreach (var (s, p) in rows)
        {
            if (list.Children.Count > 0)
            {
                var rule = new Border { Height = 1, Margin = new Thickness(70, 0, 0, 0) };
                rule.SetResourceReference(Border.BackgroundProperty, "LineBrush");
                list.Children.Add(rule);
            }
            list.Children.Add(AchievementRow(s, p));
        }
        var listCard = new Border { CornerRadius = new CornerRadius(20), BorderThickness = new Thickness(1), Child = list };
        listCard.SetResourceReference(Border.BackgroundProperty, "SurfaceBrush");
        listCard.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
        AchievementsPanel.Children.Add(listCard);

        var note = AchievementUi.Text(
            "Badges are kept once earned, even if you delete sessions from History. Time from before sessions existed counts toward overall badges.",
            11.5, "SubTextBrush", wrap: true);
        note.Margin = new Thickness(2, 8, 2, 4);
        AchievementsPanel.Children.Add(note);
    }

    private static FrameworkElement WithMargin(FrameworkElement c, Thickness m) { c.Margin = m; return c; }

    private static FrameworkElement AchievementRow(SessionType s, Progress p)
    {
        var badge = AchievementUi.Badge(s.Id, p.ShownTier, 40);
        badge.Margin = new Thickness(0, 0, 14, 0);
        DockPanel.SetDock(badge, Dock.Left);

        var name = AchievementUi.Text(s.Name, 14, "TextBrush", bold: true);
        var hours = AchievementUi.Text(AchievementText.Hours(p.Seconds), 12, "SubTextBrush");
        DockPanel.SetDock(hours, Dock.Right);
        var top = new DockPanel { Children = { hours, name } };

        var strip = new StackPanel { Orientation = Orientation.Horizontal };
        for (int t = 1; t <= Tiers.Count; t++)
        {
            var b = AchievementUi.Badge(s.Id, t <= p.ShownTier ? t : 0, 18);
            b.Margin = new Thickness(t == 1 ? 0 : 3, 0, 0, 0);
            b.ToolTip = $"{Tiers.SessionNames[t - 1]} · {Tiers.SessionHours[t - 1]:0} h";
            strip.Children.Add(b);
        }
        DockPanel.SetDock(strip, Dock.Right);
        var next = AchievementUi.Text(p.NextHours is double n ? $"Next: {n:0} h, {p.NextName}" : "Top tier reached", 12, "SubTextBrush");
        next.VerticalAlignment = VerticalAlignment.Center;
        var bottom = new DockPanel { Children = { strip, next } };

        var col = new StackPanel
        {
            Children =
            {
                top,
                WithMargin(AchievementUi.Bar(p.Fraction, s.Color), new Thickness(0, 7, 0, 6)),
                bottom,
            },
        };
        var row = new Border
        {
            Padding = new Thickness(18, 14, 18, 14),
            Child = new DockPanel { Children = { badge, col } },
        };
        return row;
    }

    // ---------- Settings: sessions and toggles ----------
    private void RenderSessionsSettings()
    {
        SessionsPanel.Children.Clear();
        foreach (var s in SessionCatalog.All)
        {
            var del = new Button
            {
                Content = "\uE711", // Cancel (x)
                Style = (Style)FindResource("IconButton"),
                ToolTip = "Remove this session",
                FontSize = 10,
                VerticalAlignment = VerticalAlignment.Center,
            };
            System.Windows.Automation.AutomationProperties.SetName(del, "Remove this session");
            del.SetResourceReference(ForegroundProperty, "SubTextBrush");
            del.Click += async (_, _) => await RemoveSession(s);
            DockPanel.SetDock(del, Dock.Right);

            var badge = AchievementUi.Badge(s.Glyph, s.Color, 1, false, 22);
            badge.Margin = new Thickness(0, 0, 12, 0);
            badge.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(badge, Dock.Left);
            var text = AchievementUi.Text(s.Name, 14, "TextBrush");
            text.VerticalAlignment = VerticalAlignment.Center;

            var row = new Border
            {
                Padding = new Thickness(12, 7, 7, 7),
                // Rows share one bordered list; a hairline divides each from the one above.
                BorderThickness = new Thickness(0, SessionsPanel.Children.Count == 0 ? 0 : 1, 0, 0),
                Child = new DockPanel { Children = { del, badge, text } },
            };
            row.SetResourceReference(Border.BorderBrushProperty, "LineBrush");
            SessionsPanel.Children.Add(row);
        }
    }

    private void RenderNewSessionSwatches()
    {
        NewSessionSwatches.Children.Clear();
        foreach (var c in SessionCatalog.Palette)
        {
            bool selected = c == _newSessionColor;
            var dot = new Border
            {
                Width = 16,
                Height = 16,
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(2, 0, 2, 0),
                Background = Themes.Brush(c),
                BorderThickness = new Thickness(selected ? 2 : 0),
                Cursor = Cursors.Hand,
                ToolTip = "Colour for the new session",
            };
            dot.SetResourceReference(Border.BorderBrushProperty, "TextBrush");
            var colour = c;
            dot.MouseLeftButtonUp += (_, _) => { _newSessionColor = colour; RenderNewSessionSwatches(); };
            NewSessionSwatches.Children.Add(dot);
        }
    }

    private void OnNewSessionChanged()
    {
        NewSessionPlaceholder.Visibility = string.IsNullOrEmpty(NewSessionBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        var name = (NewSessionBox.Text ?? "").Trim();
        AddSessionBtn.IsEnabled = name.Length > 0 &&
            !SessionCatalog.All.Any(s => string.Equals(s.Name, name, StringComparison.CurrentCultureIgnoreCase));
    }

    private void AddSession()
    {
        var name = (NewSessionBox.Text ?? "").Trim();
        if (name.Length == 0 || SessionCatalog.All.Any(s => string.Equals(s.Name, name, StringComparison.CurrentCultureIgnoreCase)))
            return;
        SessionCatalog.All.Add(new SessionType { Id = SessionCatalog.NewId(name), Name = name, Color = _newSessionColor, Glyph = "dot" });
        _settings.SessionTypes = SessionCatalog.All;
        _settings.Save();
        NewSessionBox.Text = "";
        RenderSessionsSettings();
        NewSessionBox.Focus();
    }

    private async Task RemoveSession(SessionType s)
    {
        if (!await AskInline($"Remove the {s.Name} session? Its time stays in History and still counts toward overall badges.", "Remove"))
            return;
        SessionCatalog.All.Remove(s);
        _settings.SessionTypes = SessionCatalog.All;
        if (_settings.CurrentSession == s.Id) _settings.CurrentSession = null;
        foreach (var k in _settings.TitleSessions.Where(kv => kv.Value == s.Id).Select(kv => kv.Key).ToList())
            _settings.TitleSessions.Remove(k);
        _settings.Save();
        RenderSessionsSettings();
        RefreshSessionChip();
        RefreshProgressStrip();
    }

    private void RenderAchievementToggles()
    {
        AchievementTogglesPanel.Children.Clear();
        AchievementTogglesPanel.Children.Add(AchievementUi.Toggle("Show achievement pop-ups", _settings.AchievementPopups,
            v => { _settings.AchievementPopups = v; _settings.Save(); }));
        AchievementTogglesPanel.Children.Add(AchievementUi.Toggle("Show pop-ups under the mini timer while minimized or in the background",
            _settings.PopupsInBackground, v => { _settings.PopupsInBackground = v; _settings.Save(); }));
        AchievementTogglesPanel.Children.Add(AchievementUi.Toggle("Show a nudge on the mini timer when a badge is under 15 min away",
            _settings.AchievementNudge, v => { _settings.AchievementNudge = v; _settings.Save(); RefreshNudge(); }));
    }
}
