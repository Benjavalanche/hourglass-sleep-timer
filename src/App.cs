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
    const int IdleNeeded = 300;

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
        BuildMain();
        BuildTray();
        ApplyTheme(Settings.GetInt("theme", 0, 0, Theme.All.Length - 1));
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
        Timer.Adjust(TimeSpan.FromMinutes(minutes), TimeSpan.FromSeconds(Math.Max(10, WarnSeconds)));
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
        busy.Reset();
        Window.Topmost = Settings.GetBool("topmost", false);
        CloseGlow();
    }

    public void Tick()
    {
        DateTime now = Timer.Now();
        bool wasAsleep = (now - lastTick).TotalSeconds > 30;
        lastTick = now;
        if (Fader.Active && !Timer.Active && (now - firedAt).TotalSeconds > 5 && IdleSeconds() < 3) Fader.Restore(); // you're back
        if (alerting) Ring(now);
        if (!Timer.Active) CheckBedtime(now.ToLocalTime());
        if (Timer.Active && !Timer.Paused)
        {
            double left = Timer.Remaining.TotalSeconds;
            bool waitBusy = Settings.GetBool("busywait", false);
            double quiet = waitBusy && left < 75 ? BusySeconds(now) : 0;
            if (left <= 0)
            {
                // Already slept past the deadline: don't go straight back to sleep.
                if (wasAsleep) { Fader.Restore(); Stop("Time ran out while the PC was asleep"); return; }
                waiting = Settings.GetBool("idlewait", false) && IdleSeconds() < IdleNeeded ? "Time's up. Waiting until you've been away 5 minutes"
                    : quiet > 0 ? "Time's up. Waiting for the PC to finish working" : null;
                if (waiting == null) { Fire(); return; }
                Fader.Restore();
            }
            else
            {
                if (!warned && left <= WarnSeconds) Warn();
                if (left <= 60 && Action < Power.Alert && Settings.GetBool("fade", false)) Fader.Fade(left / 60);
            }
        }
        UpdateView();
    }

    void CheckBedtime(DateTime now)
    {
        DateTime clock;
        if (!Settings.GetBool("bedtime", false)) return;
        if (!TryClock(Settings.Get("bedtime.at", "23:30"), out clock)) return;
        DateTime next = Countdown.NextLocal(now, clock.Hour, clock.Minute);
        string days = Settings.Get("bedtime.days", "1111111"), stamp = next.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture);
        if (days.Length == 7 && days[(int)next.DayOfWeek] == '0') return;
        if ((next - now).TotalMinutes > 15 || Settings.Get("bedtime.last", "") == stamp) return;
        Settings.Set("bedtime.last", stamp);
        Start(next.ToUniversalTime() - now.ToUniversalTime());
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
            theme.Sound, Settings.GetNum("sound.volume", 0.7), Settings.Get("sound.file", ""));
    }

    void Fire()
    {
        int action = Action;
        bool canRepeat = action >= Power.Alert && Settings.GetBool("repeat", false);
        LastFired = Power.Names[action];
        firedAt = Timer.Now();
        History.Add(Settings, Timer.Total, LastFired);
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
            string error = Power.Run(action, new WindowInteropHelper(Window).EnsureHandle(), Settings.Get("open.file", ""));
            lastTick = firedAt = Timer.Now();
            if (error != null) { Fader.Restore(); message = error; ShowWindow(); }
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
        alertUntil = now.AddSeconds(once ? 1 : 60);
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
