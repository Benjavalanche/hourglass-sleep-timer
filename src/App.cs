// The timer's behavior: starting, warning, waiting and finishing. The other TimerApp files hold the interface.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

public partial class TimerApp
{
    public readonly bool Test;
    public readonly Settings Settings;
    public readonly Countdown Timer = new Countdown();
    public readonly VolumeFader Fader;
    public Func<double> IdleSeconds = Power.IdleSeconds;
    public Func<DateTime, double> BusySeconds; // seconds of quiet still needed
    public string LastFired;                   // used by tests

    readonly BusyMeter busy = new BusyMeter();
    readonly DispatcherTimer logic = new DispatcherTimer();
    DateTime lastTick = DateTime.UtcNow, firedAt, alertUntil, nextRing;
    TimeSpan length;
    bool warned, alerting, exiting, loading = true;
    DateTime waitingSince;
    public readonly UploadMeter Upload = new UploadMeter();
    public readonly PadMeter Pads = new PadMeter();
    string waiting; // why the action is being held back, or null
    string message;

    public TimerApp(bool test, Settings settings)
    {
        Test = test;
        Settings = settings;
        Fader = new VolumeFader(settings);
        Fader.Restore();
        BusySeconds = busy.Sample;
        using (Stream s = typeof(TimerApp).Assembly.GetManifestResourceStream("Main.xaml"))
            Window = (Window)System.Windows.Markup.XamlReader.Load(s);
        if (Settings.GetInt("format", 3, 0, 99) < 4) // 3.0's bone theme and sound are gone
        {
            if (Settings.GetInt("theme", 0, 0, 99) == 12) Settings.SetNum("theme", 0);
            if (Settings.GetInt("sound.kind", 0, 0, 99) == 9) Settings.SetNum("sound.kind", 0);
        }
        if (Settings.GetInt("format", 3, 0, 99) < 5) // 5.0 dropped the PIN, Steam check and reminders
        {
            foreach (string old in new[] { "pin", "steamwait", "remind", "remind.sound" }) Settings.Remove(old);
            if (Settings.GetInt("tab", 0, 0, 99) == 8) Settings.SetNum("tab", 0);
            Settings.SetNum("format", 5);
        }
        Theme.Refresh(true);
        Theme.MatchWindows(Settings.GetInt("syscolor", 0, 0, 2));
        BuildMain();
        BuildTray();
        ApplyTheme();
        loading = false;

        if (Settings.RestoreCountdown(Timer)) { length = Timer.Total; TimerChanged(); }
        logic.Tick += delegate { Tick(); };
        frames.Tick += delegate { Frame(); };
        UpdateView();
        logic.Start();
        if (Settings.GetBool("mini", false)) SetMini(true);
        ApplyEdgeBar();
    }

    int Action { get { return Settings.GetInt("action", 0, 0, Power.Names.Length - 1); } }
    double UploadLimit { get { return Math.Max(0.1, Settings.GetNum("up.limit", 3)); } } // megabits a second
    double UploadCalm { get { return Math.Max(10, Settings.GetNum("up.calm", 300)); } }  // seconds
    int AwayNeeded { get { return Settings.GetInt("idle.need", 300, 10, 86400); } }
    int RingSeconds { get { return Settings.GetInt("alert.length", 60, 1, 3600); } }
    int BedtimeLead { get { return Settings.GetInt("bedtime.lead", 900, 60, 43200); } }
    int WarnSeconds { get { return Settings.GetInt("warn", 60, 0, 86400); } }
    int SmallStep { get { return Settings.GetInt("step.small", 5, 1, 1440 * 365); } }
    int BigStep { get { return Settings.GetInt("step.big", 30, 1, 1440 * 365); } }

    public List<TimeSpan> Presets()
    {
        List<TimeSpan> list = Durations.ParseList(Settings.Get("presets", DefaultPresets));
        return list.Count > 0 ? list : Durations.ParseList(DefaultPresets);
    }
    public const string DefaultPresets = "1h, 2h, 4h, 8h, 12h, 16h";

    // ---------- Countdown ----------

    public void Start(TimeSpan howLong)
    {
        if (howLong <= TimeSpan.Zero) return;
        if (howLong > Durations.Max) howLong = Durations.Max;
        if (Action == Power.OpenFile && !File.Exists(Settings.Get("open.file", "")) && !PickFile()) return;
        StopAlert();
        Fader.Restore();
        length = howLong;
        Timer.Start(howLong);
        lastTick = Timer.Now();
        if (glass.IsVisible) glass.PlayIntro();
        if (miniGlass != null && miniGlass.IsVisible) miniGlass.PlayIntro();
        ClearWarning();
        TimerChanged();
    }

    public void Cancel()
    {
        if (alerting) { StopAlert(); UpdateView(); return; }
        if (!Timer.Active) return;
        History.Add(Settings, Timer.Total, "Cancelled with " + Durations.Short(Whole(Timer.Remaining)) + " left");
        Fader.Restore();
        Stop("Cancelled. The PC will stay awake.");
    }

    static TimeSpan Whole(TimeSpan t) { return TimeSpan.FromSeconds(Math.Ceiling(t.TotalSeconds)); }

    public void Stop(string why)
    {
        Timer.Stop();
        message = why;
        ClearWarning();
        TimerChanged();
    }

    public void TogglePause()
    {
        if (!Timer.Active) return;
        Timer.TogglePause();
        lastTick = Timer.Now();
        if (Timer.Paused) Fader.Restore();
        TimerChanged();
    }

    public void Adjust(int minutes)
    {
        if (!Timer.Active) return;
        Extend(TimeSpan.FromMinutes(minutes));
    }

    void Extend(TimeSpan change)
    {
        Timer.Adjust(change, TimeSpan.FromSeconds(Math.Max(10, WarnSeconds)));
        if (Timer.Remaining.TotalSeconds > WarnSeconds) ClearWarning();
        if (Timer.Remaining.TotalSeconds > 60) Fader.Restore();
        TimerChanged();
    }

    void TimerChanged()
    {
        Power.KeepAwake(Timer.Active && !Timer.Paused && Settings.GetBool("keepawake", true));
        Settings.SaveCountdown(Timer);
        UpdateView();
    }

    void ClearWarning()
    {
        warned = false;
        waiting = null;
        waits.Clear();
        waitingSince = DateTime.MinValue;
        busy.Reset();
        Window.Topmost = Settings.GetBool("topmost", false);
        CloseGlow();
    }

    public void Tick()
    {
        DateTime now = Timer.Now();
        bool wasAsleep = (now - lastTick).TotalSeconds > 30;
        if (wasAsleep) Woke(lastTick, now);
        lastTick = now;
        CheckNight(now);
        if (Fader.Active && !Timer.Active && (now - firedAt).TotalSeconds > 5 && IdleSeconds() < 3) Fader.Restore(); // you're back
        if (alerting) Ring(now);
        if (!Timer.Active) CheckBedtime(now.ToLocalTime());
        if (Timer.Active && !Timer.Paused)
        {
            double left = Timer.Remaining.TotalSeconds;
            bool waitBusy = Settings.GetBool("busywait", false);
            double quiet = waitBusy && left < 75 ? BusySeconds(now) : 0;
            double calm = UploadCalm, sending = 0; // seconds of low upload still needed
            if (!Settings.GetBool("upwait", false)) { }
            else if (left < calm + 30) sending = Math.Max(0, calm - Upload.QuietFor(now, UploadLimit));
            else Upload.Reset();
            // Controllers have to be watched for the whole time you're supposed to be away.
            bool mind = Settings.GetBool("idlewait", false);
            double still = mind && left < AwayNeeded + 30 && Settings.GetBool("idle.pads", true) ? Pads.StillFor(now) : double.MaxValue;
            if (left <= 0)
            {
                // Already slept past the deadline: don't go straight back to sleep.
                if (wasAsleep) { Fader.Restore(); Stop("Time ran out while the PC was asleep"); return; }
                bool here = mind && Math.Min(IdleSeconds(), still) < AwayNeeded;
                waiting = here ? "Time's up. Waiting until you've been away " + Durations.Short(TimeSpan.FromSeconds(AwayNeeded))
                    : sending > 0 ? "Time's up. Waiting for streaming to stop\nUploading " + Upload.Mbps.ToString("0.0") + " Mbps, needs " + Durations.Short(TimeSpan.FromSeconds(Math.Ceiling(sending))) + " of quiet"
                    : quiet > 0 ? "Time's up. Waiting for the PC to finish working" : null;
                if (waitingSince == DateTime.MinValue) waitingSince = now;
                string reason = waiting == null ? null : here ? "you to step away" : sending > 0 ? "streaming to stop" : "the PC to finish working";
                if (reason != null && !waits.Contains(reason)) waits.Add(reason);
                double limit = Settings.GetNum("waitmax", 0);
                if (waiting == null || limit > 0 && (now - waitingSince).TotalSeconds >= limit) { Fire(); return; }
                Fader.Restore();
            }
            else
            {
                if (!warned && left <= WarnSeconds) Warn();
                if (left <= 60 && sending == 0 && Action < Power.Alert && Settings.GetBool("fade", false)) Fader.Fade(left / 60);
            }
        }
        UpdateView();
    }

    void CheckBedtime(DateTime now)
    {
        DateTime next;
        if (!Settings.GetBool("bedtime", false) || !NextBedtime(now, out next) || (next - now).TotalSeconds > BedtimeLead) return;
        Settings.Set("bedtime.last", Stamp(next));
        Start(next.ToUniversalTime() - now.ToUniversalTime());
    }

    static string Stamp(DateTime t) { return t.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture); }

    // The next bedtime that hasn't been started or skipped.
    public bool NextBedtime(DateTime now, out DateTime next)
    {
        string days = Settings.Get("bedtime.days", "1111111");
        next = now;
        for (int ahead = 0; ahead < 9; ahead++)
        {
            DateTime day = now.Date.AddDays(ahead), clock;
            bool late = Settings.GetBool("bedtime.weekend", false) && (day.DayOfWeek == DayOfWeek.Friday || day.DayOfWeek == DayOfWeek.Saturday);
            if (!TryClock(late ? Settings.Get("bedtime.late", "23:59") : Settings.Get("bedtime.at", "23:30"), out clock)) continue;
            next = day.AddHours(clock.Hour).AddMinutes(clock.Minute);
            if (next <= now || Settings.Get("bedtime.last", "") == Stamp(next) || days.Length == 7 && days[(int)next.DayOfWeek] == '0') continue;
            return true;
        }
        return false;
    }

    void Warn()
    {
        warned = true;
        Announce(Power.Verbs[Action] + " in " + Durations.Short(Whole(Timer.Remaining)));
        PlaySound();
    }

    public void PlaySound()
    {
        Sound.Play(Settings.GetInt("sound.kind", Settings.GetBool("sound", true) ? 0 : 12, 0, Sound.Names.Length - 1),
            piece.Sound, Settings.GetNum("sound.volume", 0.7), Settings.Get("sound.file", ""));
    }

    void Fire()
    {
        int action = Action;
        bool canRepeat = action >= Power.Alert && Settings.GetBool("repeat", false);
        LastFired = Power.Names[action];
        firedAt = Timer.Now();
        string waited = WaitSummary(firedAt, waiting != null);
        History.Add(Settings, Timer.Total, LastFired + (waited == "" ? "" : ". " + waited));
        Settings.SetNum("stats.count", Settings.GetNum("stats.count", 0) + 1);
        Settings.SetNum("stats.minutes", Settings.GetNum("stats.minutes", 0) + Timer.Total.TotalMinutes);
        string note = Settings.Get("note", "");
        Stop(Test && action != Power.Alert ? "TEST: would now run \"" + LastFired + "\"" : note != "" ? note : "Time's up");
        if (glass.IsVisible) glass.PlayBoom();
        if (miniGlass != null && miniGlass.IsVisible) miniGlass.PlayBoom();
        UpdateView();

        if (action == Power.Alert) StartAlert(canRepeat);
        else if (!Test)
        {
            Window.Dispatcher.Invoke(DispatcherPriority.Render, new System.Action(delegate { }));
            DateTime asked = Timer.Now();
            if (action <= 1) ExpectSleep(asked, action == 1, waited);
            string error = Power.Run(action, new WindowInteropHelper(Window).EnsureHandle(), Settings.Get("open.file", ""));
            lastTick = firedAt = Timer.Now();
            if ((firedAt - asked).TotalSeconds > 30) Woke(asked, firedAt); // Windows only answers once it's awake again
            if (error != null) { sentToSleep = DateTime.MinValue; Fader.Restore(); message = error; ShowWindow(); }
        }
        if (canRepeat)
        {
            Timer.Start(length);
            TimerChanged();
        }
        UpdateView();
    }

    // ---------- "Just alert" ----------

    void StartAlert(bool once)
    {
        DateTime now = Timer.Now();
        alerting = true;
        alertUntil = now.AddSeconds(once ? 1 : RingSeconds);
        nextRing = now;
        Announce(message);
        Ring(now);
    }

    void Ring(DateTime now)
    {
        if (now >= alertUntil) { StopAlert(); return; }
        if (now < nextRing) return;
        nextRing = now.AddSeconds(4);
        PlaySound();
    }

    public void StopAlert()
    {
        if (!alerting) return;
        alerting = false;
        if (alertUntil > Timer.Now()) Sound.Stop(); // dismissed early
        if (!warned) ClearWarning();
    }

    static bool TryClock(string text, out DateTime t)
    {
        return DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.NoCurrentDateDefault, out t);
    }

    public void Exit()
    {
        exiting = true;
        logic.Stop();
        frames.Stop();
        Sound.Stop();
        Fader.Restore();
        Power.KeepAwake(false);
        hotkeys.Unregister();
        Taskbar.Release();
        CloseGlow();
        CloseBanner();
        if (bar != null) bar.Close();
        if (Mini != null) Mini.Close();
        DisposeTray();
        Window.Close();
        if (Application.Current != null) Application.Current.Shutdown();
    }

    public void SessionEnding()
    {
        exiting = true;
        Fader.Restore();
        Settings.SaveCountdown(Timer);
    }
}
