// The main window: controls, keyboard, theme colors and animation speed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

public partial class TimerApp
{
    const double PlainWidth = 412, WideWidth = 806;

    public Window Window;
    public readonly TaskbarProgress Taskbar = new TaskbarProgress();
    readonly Timepiece glass = new Timepiece();
    readonly DispatcherTimer frames = new DispatcherTimer(DispatcherPriority.Render);
    DateTime lastFrame = DateTime.UtcNow;
    Theme theme = Theme.All[0];
    HwndSource source;
    HotKeys hotkeys;
    int capturing = -1; // hotkey row waiting for a key press
    string viewKey;
    TextBlock timeText, statusText;

    public T Find<T>(string name) where T : class { return (T)Window.FindName(name); }

    void BuildMain()
    {
        Window.Title = Installer.AppName;
        Find<TextBlock>("Heading").Text = "Sleep timer" + (Test ? "  (TEST)" : "");
        timeText = Find<TextBlock>("TimeText");
        statusText = Find<TextBlock>("StatusText");
        Find<ContentControl>("GlassHost").Content = glass;

        double left = Settings.GetNum("left", double.NaN), top = Settings.GetNum("top", double.NaN);
        if (OnScreen(left, top))
        {
            Window.WindowStartupLocation = WindowStartupLocation.Manual;
            Window.Left = left;
            Window.Top = top;
        }
        Window.Topmost = Settings.GetBool("topmost", false);
        Window.MouseLeftButtonDown += delegate { Drag(Window, "", MainPad); };
        Window.PreviewMouseDown += delegate { if (alerting) { StopAlert(); UpdateView(); } };
        Window.Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
        {
            if (exiting) return;
            e.Cancel = true;
            HideToTray();
        };
        Window.PreviewKeyDown += OnKey;
        Window.IsVisibleChanged += delegate { viewKey = null; UpdateView(); };
        Window.StateChanged += delegate { SyncSpeed(); };
        Window.Activated += delegate { SyncSpeed(); };
        Window.Deactivated += delegate { SyncSpeed(); };
        glass.MouseWheel += delegate(object s, MouseWheelEventArgs e)
        {
            int step = e.Delta > 0 ? SmallStep : -SmallStep;
            if (Timer.Active) Adjust(step); else StepMinutes(step);
        };

        Click("CloseButton", HideToTray);
        Click("MinButton", delegate { Window.WindowState = WindowState.Minimized; });
        Click("MiniButton", delegate { SetMini(!MiniShown); if (MiniShown) Window.Hide(); });
        Click("SettingsButton", delegate { ShowSettings(!SettingsShown); });
        Click("StartButton", delegate { if (Timer.Active || alerting) Cancel(); else StartChosen(); });
        Click("PauseButton", TogglePause);
        Click("MinusBig", delegate { Adjust(-BigStep); });
        Click("MinusSmall", delegate { Adjust(-SmallStep); });
        Click("PlusSmall", delegate { Adjust(SmallStep); });
        Click("PlusBig", delegate { Adjust(BigStep); });

        for (int i = 0; i < Power.Names.Length; i++)
        {
            int index = i;
            RadioButton r = new RadioButton();
            r.Content = Fit(Power.Names[i]);
            r.GroupName = "Action";
            r.IsChecked = Action == i;
            r.FontSize = 12;
            r.Checked += delegate { SetAction(index); };
            Find<Panel>("Actions").Children.Add(r);
        }

        ShowSetup(Settings.GetInt("days", 0, 0, 3650), Settings.GetInt("hours", 8, 0, 999), Settings.GetInt("minutes", 0, 0, 999));
        foreach (string n in new[] { "DayBox", "HourBox", "MinuteBox" })
        {
            TextBox box = Find<TextBox>(n);
            string which = n;
            box.PreviewTextInput += delegate(object s, TextCompositionEventArgs e)
            {
                foreach (char c in e.Text) if (c < '0' || c > '9') e.Handled = true;
            };
            box.GotKeyboardFocus += delegate { box.SelectAll(); };
            box.TextChanged += delegate { UpdateView(); };
            box.LostFocus += delegate { Normalize(); };
            box.PreviewMouseWheel += delegate(object s, MouseWheelEventArgs e)
            {
                e.Handled = true;
                int dir = e.Delta > 0 ? 1 : -1;
                if (which == "DayBox") Find<TextBox>("DayBox").Text = Math.Max(0, Math.Min(3650, Read("DayBox") + dir)).ToString();
                else StepMinutes(which == "HourBox" ? 60 * dir : 5 * dir);
            };
        }
        Find<RadioButton>("ForMode").Checked += delegate { SetMode(false); };
        Find<RadioButton>("AtMode").Checked += delegate { SetMode(true); };
        Click("AmPm", delegate { Button b = Find<Button>("AmPm"); b.Content = (string)b.Content == "AM" ? "PM" : "AM"; UpdateView(); });

        source = HwndSource.FromHwnd(new WindowInteropHelper(Window).EnsureHandle());
        source.AddHook(Hook);
        hotkeys = new HotKeys(Settings, source.Handle);
        hotkeys.Register();
        BuildTabs();
        BuildPresets();
    }

    void Click(string name, System.Action act) { Find<Button>(name).Click += delegate { act(); }; }

    // Text that shrinks when a theme's font is too wide for its button.
    static Viewbox Fit(string text)
    {
        TextBlock t = new TextBlock();
        t.Text = text;
        Viewbox v = new Viewbox();
        v.StretchDirection = StretchDirection.DownOnly;
        v.Child = t;
        return v;
    }

    // The quick-start buttons and step buttons, rebuilt when their times change.
    public void BuildPresets()
    {
        Panel p = Find<Panel>("Presets");
        p.Children.Clear();
        List<TimeSpan> list = Presets();
        ((UniformGrid)p).Columns = Math.Min(6, list.Count);
        foreach (TimeSpan preset in list)
        {
            TimeSpan t = preset;
            Button b = new Button();
            b.Content = Fit(Durations.Short(t));
            b.Click += delegate { StartPreset(t); };
            p.Children.Add(b);
        }
        string small = Durations.Short(TimeSpan.FromMinutes(SmallStep)), big = Durations.Short(TimeSpan.FromMinutes(BigStep));
        Find<Button>("MinusBig").Content = "− " + big;
        Find<Button>("MinusSmall").Content = "− " + small;
        Find<Button>("PlusSmall").Content = "+ " + small;
        Find<Button>("PlusBig").Content = "+ " + big;
        if (Tray != null) BuildStartMenu();
    }

    public void SetAction(int index)
    {
        if (index == Power.OpenFile && !loading && Settings.Get("open.file", "") == "") PickFile();
        Settings.SetNum("action", index);
        RadioButton r = (RadioButton)Find<Panel>("Actions").Children[index];
        if (r.IsChecked != true) r.IsChecked = true;
        Changed();
    }

    bool PickFile()
    {
        Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog();
        d.Title = "Choose what to open when time runs out";
        if (d.ShowDialog(Window) != true) return false;
        Settings.Set("open.file", d.FileName);
        Changed();
        return true;
    }

    void Changed()
    {
        if (loading) return;
        Settings.Save();
        UpdateView();
    }

    // ---------- Choosing a time ----------

    public void StartPreset(TimeSpan t)
    {
        Find<RadioButton>("ForMode").IsChecked = true;
        ShowSetup(t.Days, t.Hours, t.Minutes);
        SaveDuration();
        Start(t);
    }

    void SaveDuration()
    {
        Settings.SetNum("days", Read("DayBox"));
        Settings.SetNum("hours", Read("HourBox"));
        Settings.SetNum("minutes", Read("MinuteBox"));
    }

    bool AtClock { get { return Find<RadioButton>("AtMode").IsChecked == true; } }
    bool IsPm { get { return (string)Find<Button>("AmPm").Content == "PM"; } }

    int Read(string box)
    {
        int v;
        return int.TryParse(Find<TextBox>(box).Text, out v) ? v : 0;
    }

    void ShowSetup(int d, int h, int m)
    {
        Find<TextBox>("DayBox").Text = d.ToString();
        Find<TextBox>("HourBox").Text = h.ToString();
        Find<TextBox>("MinuteBox").Text = m.ToString("00");
    }

    void Normalize()
    {
        if (AtClock) { ShowSetup(Math.Min(3650, Read("DayBox")), Math.Max(1, Math.Min(12, Read("HourBox"))), Math.Min(59, Read("MinuteBox"))); return; }
        TimeSpan t = Chosen(); // 90 minutes becomes 1 h 30 m
        ShowSetup(t.Days, t.Hours, t.Minutes);
    }

    void ShowClock(DateTime t)
    {
        Find<Button>("AmPm").Content = t.Hour >= 12 ? "PM" : "AM";
        ShowSetup(Read("DayBox"), (t.Hour + 11) % 12 + 1, t.Minute);
    }

    void SetMode(bool clock)
    {
        if (clock)
        {
            SaveDuration();
            Find<TextBox>("DayBox").Text = "0";
            DateTime t = DateTime.Now.AddHours(1);
            ShowClock(t.AddMinutes(-(t.Minute % 5)));
        }
        else ShowSetup(Settings.GetInt("days", 0, 0, 3650), Settings.GetInt("hours", 8, 0, 999), Settings.GetInt("minutes", 0, 0, 999));
        Find<TextBlock>("DayLabel").Text = clock ? "d +" : "d";
        Find<TextBlock>("HourLabel").Text = clock ? ":" : "h";
        Find<UIElement>("MinuteLabel").Visibility = clock ? Visibility.Collapsed : Visibility.Visible;
        Find<UIElement>("AmPm").Visibility = clock ? Visibility.Visible : Visibility.Collapsed;
        UpdateView();
    }

    DateTime ClockChoice()
    {
        int h = Math.Max(1, Math.Min(12, Read("HourBox"))) % 12 + (IsPm ? 12 : 0);
        return Countdown.NextLocal(Timer.Now().ToLocalTime(), h, Math.Min(59, Read("MinuteBox"))).AddDays(Math.Min(3650, Read("DayBox")));
    }

    void StepMinutes(int by)
    {
        if (AtClock) { ShowClock(ClockChoice().AddMinutes(by)); return; }
        TimeSpan t = Chosen() + TimeSpan.FromMinutes(by);
        if (t < TimeSpan.Zero) t = TimeSpan.Zero;
        if (t > Durations.Max) t = Durations.Max;
        ShowSetup(t.Days, t.Hours, t.Minutes);
    }

    TimeSpan Chosen()
    {
        if (AtClock) return ClockChoice().ToUniversalTime() - Timer.Now();
        TimeSpan t = new TimeSpan(Read("DayBox"), Read("HourBox"), Read("MinuteBox"), 0);
        return t > Durations.Max ? Durations.Max : t;
    }

    void StartChosen()
    {
        Normalize();
        if (!AtClock) SaveDuration();
        Start(Chosen());
    }

    // ---------- Keyboard ----------

    void OnKey(object sender, KeyEventArgs e)
    {
        if (capturing >= 0) { CaptureKey(e); return; }
        TextBox typing = Keyboard.FocusedElement as TextBox;
        if (e.Key == Key.Escape)
        {
            if (alerting) Cancel(); else if (SettingsShown) ShowSettings(false); else HideToTray();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && typing != null)
        {
            if (typing.Name.EndsWith("Box") && !Timer.Active) StartChosen();
            else typing.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)); // commits a settings box
            e.Handled = true;
        }
        else if (e.Key == Key.Space && Timer.Active && (Keyboard.FocusedElement == Window || Keyboard.FocusedElement == null))
        {
            TogglePause();
            e.Handled = true;
        }
    }

    void HotKey(int i)
    {
        if (i == 0) ToggleWindow();
        else if (i == 1) { if (Timer.Active || alerting) Cancel(); else StartChosen(); }
        else if (i == 2) TogglePause();
        else if (i == 3) Adjust(BigStep);
        else if (i == 4) SetMini(!MiniShown);
    }

    IntPtr Hook(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == 0x0312) { HotKey(w.ToInt32() - 1); handled = true; }
        else if (msg == 0x007E || msg == 0x001A && w.ToInt32() == 0x2F) // screens or the taskbar changed
            Window.Dispatcher.BeginInvoke(DispatcherPriority.Background, new System.Action(Redock));
        return IntPtr.Zero;
    }

    // ---------- Theme ----------

    static double Brightness(Color c) { return 0.299 * c.R + 0.587 * c.G + 0.114 * c.B; }

    static Color ButtonShade(Color c) // dark enough for white text
    {
        while (Brightness(c) > 118) c = Art.Dark(c, 0.06);
        return c;
    }

    public void ApplyTheme(int index)
    {
        theme = Theme.All[index];
        glass.Scene.Theme = theme;
        if (miniGlass != null) miniGlass.Scene.Theme = theme;
        ResourceDictionary r = Window.Resources;
        r["Accent"] = Art.Solid(Art.Light(theme.Accent, 0.15));
        r["AccentFill"] = Art.Ramp(20, ButtonShade(Brightness(theme.Accent) > 165 ? Art.Mix(theme.Accent, theme.Accent2, 0.55) : theme.Accent), ButtonShade(theme.Accent2));
        r["Rim"] = Art.Ramp(50, Art.Light(theme.Frame, 0.5), theme.Frame, theme.FrameDark, theme.Frame);
        r["RimWidth"] = new Thickness(theme.Edge);
        r["ThemeFont"] = new FontFamily(theme.Font);
        r["Corner"] = new CornerRadius(theme.Corner);
        r["PillCorner"] = new CornerRadius(theme.Pill);
        Find<Border>("Base").Background = Art.Ramp(70, theme.Top, theme.Bottom);
        Find<Border>("Texture").Background = theme.Texture();
        Find<UIElement>("Backdrop").Opacity = 1 - Settings.GetNum("glass", 0.12);
        BitmapImage icon = Picture(IconArt.PiecePng(48, 48, theme, 0.35, false));
        Window.Icon = icon;
        if (!Timer.Active) message = null;
        ThemeOverlays();
        glass.InvalidateVisual();
        trayKey = viewKey = null;
        if (!loading) UpdateView();
    }

    static BitmapImage Picture(byte[] png)
    {
        BitmapImage b = new BitmapImage();
        b.BeginInit();
        b.CacheOption = BitmapCacheOption.OnLoad; // don't hold on to the stream
        b.StreamSource = new MemoryStream(png);
        b.EndInit();
        b.StreamSource = null;
        b.Freeze();
        return b;
    }

    // ---------- Keeping it light ----------

    bool MainShown { get { return Window.IsVisible && Window.WindowState != WindowState.Minimized; } }

    // Animates only what's on screen, and stops completely when nothing is.
    void SyncSpeed()
    {
        if (loading || exiting) return;
        bool shown = MainShown || MiniShown;
        int level = Settings.GetInt("smooth", 1, 0, 2);
        bool transition = glass.Transition || miniGlass != null && miniGlass.Transition;
        double fps = 0;
        if (shown)
        {
            if (transition) fps = 30;
            else if (Timer.Active && !Timer.Paused || alerting) fps = new[] { 1.0, 15, 30 }[level];
            else fps = new[] { 0.0, 5, 15 }[level];
            if (!transition && fps > 8 && !Window.IsActive) fps = level == 2 ? 20 : 8;
        }
        if (fps == 0) { frames.Stop(); if (shown) Frame(); return; }
        double ms = 1000 / fps;
        if (Math.Abs(frames.Interval.TotalMilliseconds - ms) > 1) frames.Interval = TimeSpan.FromMilliseconds(ms);
        if (!frames.IsEnabled) { lastFrame = DateTime.UtcNow; frames.Start(); }
    }

    void Frame()
    {
        DateTime now = DateTime.UtcNow;
        double dt = Math.Min(0.25, (now - lastFrame).TotalSeconds);
        lastFrame = now;
        bool moving = glass.Transition || miniGlass != null && miniGlass.Transition;
        if (MainShown) Step(glass, dt);
        if (MiniShown) Step(miniGlass, dt);
        if (moving && !glass.Transition && (miniGlass == null || !miniGlass.Transition)) SyncSpeed();
    }

    void Step(Timepiece t, double dt)
    {
        Scene s = t.Scene;
        s.Active = Timer.Active;
        s.Flowing = Timer.Active && !Timer.Paused && waiting == null;
        s.Alarm = warned && !Timer.Paused || alerting;
        s.Progress = Timer.Active ? Timer.Progress : 0;
        s.Left = Timer.Active ? Timer.Remaining : Chosen();
        t.Advance(dt);
    }

    public void UpdateView()
    {
        if (loading || exiting) return;
        bool on = Timer.Active;
        string time = Countdown.Format(on ? Timer.Remaining : alerting ? TimeSpan.Zero : Chosen());
        string note = Settings.Get("note", ""), verb = Power.Verbs[Action], status;
        if (on)
        {
            DateTime at = Timer.DeadlineUtc.ToLocalTime(), today = Timer.Now().ToLocalTime().Date;
            string when = (at.Date == today ? "" : at.ToString((at.Date - today).TotalDays < 7 ? "ddd " : "d MMM yyyy ")) + at.ToShortTimeString();
            status = Timer.Paused ? "Paused" : waiting ?? (warned ? verb + " in a moment. Add time or cancel" : verb + " at " + when);
            if (note != "") status += "\n" + note;
        }
        else if (message != null) status = message;
        else if (AtClock) status = verb + " at " + ClockChoice().ToString("ddd d MMM ") + ClockChoice().ToShortTimeString();
        else status = theme.Ready;

        // Nothing below runs unless something visible changed.
        string key = time + status + on + Timer.Paused + warned + alerting + SettingsShown;
        logic.Interval = TimeSpan.FromMilliseconds(on && (MainShown || MiniShown) ? 250 : 1000);
        if (key == viewKey) return;
        viewKey = key;

        timeText.Text = time;
        timeText.Foreground = warned || alerting ? Art.Solid(Color.FromRgb(255, 160, 140)) : Brushes.White;
        statusText.Text = status;
        Find<UIElement>("SetupRow").Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        Find<UIElement>("AdjustRow").Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        Find<UIElement>("PauseButton").Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        Find<Button>("PauseButton").Content = Timer.Paused ? "Resume" : "Pause";
        Button start = Find<Button>("StartButton");
        start.Content = alerting ? "Dismiss" : on ? "Cancel" : theme.StartText;
        start.IsEnabled = on || alerting || Chosen() > TimeSpan.Zero;

        Window.Title = (on ? time + " - " : "") + Installer.AppName + (Test ? " (TEST)" : "");
        if (Window.IsVisible) Taskbar.Show(source.Handle, !on ? 0 : warned ? 4 : Timer.Paused ? 8 : 2, 1 - Timer.Progress);
        if (miniTime != null) miniTime.Text = on ? time : alerting ? "Time's up" : "Ready";
        UpdateBar();
        UpdateTray(on ? time + " left. " + status.Replace("\n", ". ") : Installer.AppName);
        SyncSpeed();
    }
}
