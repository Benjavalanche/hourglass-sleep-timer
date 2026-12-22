// Ties the countdown to the main window, mini hourglass and notification-area icon.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

public class TimerApp
{
    const int IdleNeeded = 300;
    static readonly int[] presetHours = { 1, 2, 4, 8, 12, 16 };
    static readonly int[] warningChoices = { 30, 60, 120, 300 };

    public readonly bool Test;
    public readonly Settings Settings;
    public readonly Countdown Timer = new Countdown();
    public Func<double> IdleSeconds = Power.IdleSeconds;
    public Window Window;
    public Window Mini;
    public Forms.NotifyIcon Tray;
    public string LastFired; // used by tests

    readonly Hourglass glass = new Hourglass();
    readonly Hourglass miniGlass = new Hourglass();
    readonly TextBlock miniTime = new TextBlock();
    readonly DispatcherTimer logic = new DispatcherTimer();
    readonly DispatcherTimer frames = new DispatcherTimer(DispatcherPriority.Render);
    DateTime lastFrame = DateTime.UtcNow, lastTick = DateTime.UtcNow;
    Theme theme;
    bool warned, waiting, exiting, loading = true;
    string trayKey;
    string message = "Pick a time to turn the glass";
    HwndSource source;
    Forms.ToolStripMenuItem pauseItem, cancelItem, addItem, removeItem, miniItem, autoItem;
    readonly List<Forms.ToolStripMenuItem> actionItems = new List<Forms.ToolStripMenuItem>();

    public TimerApp(bool test, Settings settings)
    {
        Test = test;
        Settings = settings;
        using (Stream s = typeof(TimerApp).Assembly.GetManifestResourceStream("Main.xaml"))
            Window = (Window)System.Windows.Markup.XamlReader.Load(s);
        BuildMain();
        BuildMini();
        BuildTray();
        ApplyTheme(Settings.GetInt("theme", 0, 0, Theme.All.Length - 1));
        loading = false;

        if (Settings.RestoreCountdown(Timer)) TimerChanged();
        logic.Interval = TimeSpan.FromMilliseconds(250);
        logic.Tick += delegate { Tick(); };
        logic.Start();
        frames.Tick += delegate { Frame(); };
        frames.Start();
        UpdateView();
        if (Settings.GetBool("mini", false)) Mini.Show();
    }

    public T Find<T>(string name) where T : class { return (T)Window.FindName(name); }

    // ---------- Countdown ----------

    int Action { get { return Settings.GetInt("action", 0, 0, Power.Names.Length - 1); } }
    int WarnSeconds { get { return Settings.GetInt("warn", 60, 30, 300); } }

    public void Start(TimeSpan length)
    {
        if (length <= TimeSpan.Zero) return;
        Timer.Start(length);
        lastTick = Timer.Now();
        if (glass.IsVisible) glass.Flip();
        if (miniGlass.IsVisible) miniGlass.Flip();
        ClearWarning();
        TimerChanged();
    }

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
        TimerChanged();
    }

    public void Adjust(int minutes)
    {
        if (!Timer.Active) return;
        Timer.Adjust(TimeSpan.FromMinutes(minutes), TimeSpan.FromSeconds(WarnSeconds));
        if (Timer.Remaining.TotalSeconds > WarnSeconds) ClearWarning();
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
        warned = waiting = false;
        Window.Topmost = Settings.GetBool("topmost", false);
    }

    public void Tick()
    {
        DateTime now = Timer.Now();
        bool wasAsleep = (now - lastTick).TotalSeconds > 30;
        lastTick = now;
        if (!Timer.Active) CheckBedtime(now.ToLocalTime());
        if (Timer.Active && !Timer.Paused)
        {
            double left = Timer.Remaining.TotalSeconds;
            if (left <= 0)
            {
                // Already slept past the deadline: don't go straight back to sleep.
                if (wasAsleep) { Stop("Time ran out while the PC was asleep"); return; }
                waiting = Settings.GetBool("idlewait", false) && IdleSeconds() < IdleNeeded;
                if (!waiting) { Fire(); return; }
            }
            else if (!warned && left <= WarnSeconds) Warn();
        }
        UpdateView();
    }

    void CheckBedtime(DateTime now)
    {
        DateTime clock;
        if (!Settings.GetBool("bedtime", false)) return;
        if (!TryClock(Settings.Get("bedtime.at", "23:30"), out clock)) return;
        DateTime next = Countdown.NextLocal(now, clock.Hour, clock.Minute);
        string stamp = next.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture);
        if ((next - now).TotalMinutes > 15 || Settings.Get("bedtime.last", "") == stamp) return;
        Settings.Set("bedtime.last", stamp);
        Start(next.ToUniversalTime() - now.ToUniversalTime());
    }

    void Warn()
    {
        warned = true;
        ShowWindow();
        ShowPage(false);
        Window.Topmost = true;
        if (Settings.GetBool("sound", true)) System.Media.SystemSounds.Exclamation.Play();
    }

    void Fire()
    {
        int action = Action;
        LastFired = Power.Names[action];
        Stop(Test ? "TEST: would now run \"" + LastFired + "\"" : "The sand ran out");
        if (Test) return;
        Window.Dispatcher.Invoke(DispatcherPriority.Render, new System.Action(delegate { }));
        string error = Power.Run(action, new WindowInteropHelper(Window).EnsureHandle());
        lastTick = Timer.Now();
        if (error != null) { message = error; ShowWindow(); }
        UpdateView();
    }

    static bool TryClock(string text, out DateTime t)
    {
        return DateTime.TryParse(text, CultureInfo.CurrentCulture, DateTimeStyles.NoCurrentDateDefault, out t);
    }

    // ---------- Main window ----------

    void BuildMain()
    {
        Window.Title = Installer.AppName;
        Find<TextBlock>("Heading").Text = "Hourglass" + (Test ? "  (TEST)" : "");
        Window.TaskbarItemInfo = new TaskbarItemInfo();
        Window.Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new MemoryStream(IconArt.GlassPng(64, Theme.All[0])));
        Find<ContentControl>("GlassHost").Content = glass;

        double left = Settings.GetNum("left", double.NaN), top = Settings.GetNum("top", double.NaN);
        if (OnScreen(left, top))
        {
            Window.WindowStartupLocation = WindowStartupLocation.Manual;
            Window.Left = left;
            Window.Top = top;
        }
        Window.Topmost = Settings.GetBool("topmost", false);
        Window.MouseLeftButtonDown += delegate { Window.DragMove(); SavePlace(Window, ""); };
        Window.Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
        {
            if (exiting) return;
            e.Cancel = true;
            HideToTray();
        };
        Window.PreviewKeyDown += OnKey;
        glass.MouseWheel += delegate(object s, MouseWheelEventArgs e)
        {
            int step = e.Delta > 0 ? 5 : -5;
            if (Timer.Active) Adjust(step); else StepMinutes(step);
        };

        Click("CloseButton", delegate { HideToTray(); });
        Click("MinButton", delegate { Window.WindowState = WindowState.Minimized; });
        Click("MiniButton", delegate { SetMini(!Mini.IsVisible); if (Mini.IsVisible) Window.Hide(); });
        Click("SettingsButton", delegate { ShowPage(Find<UIElement>("SettingsPage").Visibility != Visibility.Visible); });
        Click("StartButton", delegate { if (Timer.Active) Stop("Cancelled. The PC will stay awake."); else StartChosen(); });
        Click("PauseButton", delegate { TogglePause(); });
        Click("Minus30", delegate { Adjust(-30); });
        Click("Minus5", delegate { Adjust(-5); });
        Click("Plus5", delegate { Adjust(5); });
        Click("Plus30", delegate { Adjust(30); });

        foreach (int hour in presetHours)
        {
            int h = hour;
            Button b = new Button();
            b.Content = h + "h";
            b.Click += delegate { StartPreset(h); };
            Find<Panel>("Presets").Children.Add(b);
        }

        for (int i = 0; i < Power.Names.Length; i++)
        {
            int index = i;
            Choice("Actions", Power.Names[i], "Action", Action == i, delegate { SetAction(index); });
        }
        foreach (int secs in warningChoices)
        {
            int s = secs;
            Choice("Warnings", s < 60 ? s + " sec" : s / 60 + " min", "Warn", WarnSeconds == s,
                delegate { Settings.SetNum("warn", s); Changed(); });
        }

        // Duration or clock time
        ShowSetup(Settings.GetInt("hours", 8, 0, 99), Settings.GetInt("minutes", 0, 0, 59));
        foreach (string n in new[] { "HourBox", "MinuteBox" })
        {
            TextBox box = Find<TextBox>(n);
            bool isHour = n == "HourBox";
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
                if (isHour) StepHours(dir); else StepMinutes(5 * dir);
            };
        }
        Find<RadioButton>("ForMode").Checked += delegate { SetMode(false); };
        Find<RadioButton>("AtMode").Checked += delegate { SetMode(true); };
        Click("AmPm", delegate { Button b = Find<Button>("AmPm"); b.Content = (string)b.Content == "AM" ? "PM" : "AM"; UpdateView(); });

        // Settings
        for (int i = 0; i < Theme.All.Length; i++)
        {
            int index = i;
            Theme t = Theme.All[i];
            Button b = new Button();
            b.Width = b.Height = 40;
            b.Margin = new Thickness(0, 2, 10, 2);
            b.ToolTip = t.Name;
            b.Background = new LinearGradientBrush(t.Accent, t.Top, 60);
            b.Click += delegate { ApplyTheme(index); Settings.SetNum("theme", index); Changed(); };
            Find<Panel>("Themes").Children.Add(b);
        }
        Slider glassSlider = Find<Slider>("GlassSlider");
        glassSlider.Value = Settings.GetNum("glass", 0.12);
        glassSlider.ValueChanged += delegate
        {
            Settings.SetNum("glass", glassSlider.Value);
            Find<Border>("Backdrop").Opacity = 1 - glassSlider.Value;
        };
        glassSlider.LostMouseCapture += delegate { Settings.Save(); };
        Find<Border>("Backdrop").Opacity = 1 - glassSlider.Value;
        Toggle("TopMostBox", "topmost", false, delegate { Window.Topmost = warned || Settings.GetBool("topmost", false); });
        Toggle("KeepAwakeBox", "keepawake", true, TimerChanged);
        Toggle("IdleBox", "idlewait", false, null);
        Toggle("SoundBox", "sound", true, null);
        Toggle("HotkeyBox", "hotkey", false, SetHotkey);
        Toggle("BedtimeBox", "bedtime", false, null);

        TextBox bed = Find<TextBox>("BedtimeText");
        bed.Text = BedtimeLabel();
        bed.LostKeyboardFocus += delegate { SaveBedtime(); };

        CheckBox auto = Find<CheckBox>("AutoStartBox");
        auto.Click += delegate { SetAutoStart(auto.IsChecked == true); };
        Click("InstallButton", delegate { InstallClicked(); });
        Click("UninstallButton", delegate { UninstallClicked(); });
        RefreshInstall();

        source = HwndSource.FromHwnd(new WindowInteropHelper(Window).EnsureHandle());
        source.AddHook(Hook);
        if (Settings.GetBool("hotkey", false)) SetHotkey();
    }

    void Click(string name, System.Action act) { Find<Button>(name).Click += delegate { act(); }; }

    void Choice(string panel, string text, string group, bool on, System.Action act)
    {
        RadioButton r = new RadioButton();
        r.Content = text;
        r.GroupName = group;
        r.IsChecked = on;
        r.FontSize = 12.5;
        r.Checked += delegate { act(); };
        Find<Panel>(panel).Children.Add(r);
    }

    void Toggle(string name, string key, bool fallback, System.Action after)
    {
        CheckBox box = Find<CheckBox>(name);
        box.IsChecked = Settings.GetBool(key, fallback);
        box.Click += delegate
        {
            Settings.SetBool(key, box.IsChecked == true);
            if (after != null) after();
            Changed();
        };
    }

    void Changed()
    {
        if (loading) return;
        Settings.Save();
        UpdateView();
    }

    public void SetAction(int index)
    {
        Settings.SetNum("action", index);
        RadioButton r = (RadioButton)Find<Panel>("Actions").Children[index];
        if (r.IsChecked != true) r.IsChecked = true;
        Changed();
    }

    public void StartPreset(int h)
    {
        Find<RadioButton>("ForMode").IsChecked = true;
        ShowSetup(h, 0);
        SaveDuration();
        Start(TimeSpan.FromHours(h));
    }

    void SaveDuration()
    {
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

    void ShowSetup(int h, int m)
    {
        Find<TextBox>("HourBox").Text = h.ToString();
        Find<TextBox>("MinuteBox").Text = m.ToString("00");
    }

    void Normalize()
    {
        int h = Read("HourBox");
        ShowSetup(AtClock ? Math.Max(1, Math.Min(12, h)) : h, Math.Min(59, Read("MinuteBox")));
    }

    void ShowClock(DateTime t)
    {
        Find<Button>("AmPm").Content = t.Hour >= 12 ? "PM" : "AM";
        ShowSetup((t.Hour + 11) % 12 + 1, t.Minute);
    }

    void SetMode(bool clock)
    {
        if (clock)
        {
            SaveDuration();
            DateTime t = DateTime.Now.AddHours(1);
            ShowClock(t.AddMinutes(-(t.Minute % 5)));
        }
        else ShowSetup(Settings.GetInt("hours", 8, 0, 99), Settings.GetInt("minutes", 0, 0, 59));
        Find<TextBlock>("HourLabel").Text = clock ? ":" : "hr";
        Find<UIElement>("MinuteLabel").Visibility = clock ? Visibility.Collapsed : Visibility.Visible;
        Find<UIElement>("AmPm").Visibility = clock ? Visibility.Visible : Visibility.Collapsed;
        UpdateView();
    }

    DateTime ClockChoice()
    {
        int h = Math.Max(1, Math.Min(12, Read("HourBox"))) % 12 + (IsPm ? 12 : 0);
        return Countdown.NextLocal(Timer.Now().ToLocalTime(), h, Math.Min(59, Read("MinuteBox")));
    }

    void StepHours(int by)
    {
        if (AtClock) ShowClock(ClockChoice().AddHours(by));
        else ShowSetup(Math.Max(0, Math.Min(99, Read("HourBox") + by)), Read("MinuteBox"));
    }

    void StepMinutes(int by)
    {
        if (AtClock) { ShowClock(ClockChoice().AddMinutes(by)); return; }
        int total = Math.Max(0, Math.Min(99 * 60 + 59, Read("HourBox") * 60 + Read("MinuteBox") + by));
        ShowSetup(total / 60, total % 60);
    }

    TimeSpan Chosen()
    {
        if (AtClock) return ClockChoice().ToUniversalTime() - Timer.Now();
        return new TimeSpan(Read("HourBox"), Math.Min(59, Read("MinuteBox")), 0);
    }

    void StartChosen()
    {
        Normalize();
        if (!AtClock) SaveDuration();
        Start(Chosen());
    }

    void OnKey(object sender, KeyEventArgs e)
    {
        bool typing = Keyboard.FocusedElement is TextBox;
        if (e.Key == Key.Escape)
        {
            if (Find<UIElement>("SettingsPage").Visibility == Visibility.Visible) ShowPage(false); else HideToTray();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && typing)
        {
            if (Keyboard.FocusedElement == Find<TextBox>("BedtimeText")) SaveBedtime();
            else if (!Timer.Active) StartChosen();
            e.Handled = true;
        }
        else if (e.Key == Key.Space && !(Keyboard.FocusedElement is Control && Keyboard.FocusedElement != Window) && Timer.Active)
        {
            TogglePause();
            e.Handled = true;
        }
    }

    public void ShowPage(bool settings)
    {
        Find<UIElement>("SettingsPage").Visibility = settings ? Visibility.Visible : Visibility.Collapsed;
        Find<UIElement>("TimerPage").Visibility = settings ? Visibility.Collapsed : Visibility.Visible;
        Find<Button>("SettingsButton").Content = settings ? "\uE72B" : "\uE713";
        Find<Button>("SettingsButton").ToolTip = settings ? "Back to the timer" : "Settings";
        if (settings) RefreshInstall();
    }

    string BedtimeLabel()
    {
        DateTime t;
        return TryClock(Settings.Get("bedtime.at", "23:30"), out t) ? t.ToShortTimeString() : "23:30";
    }

    void SaveBedtime()
    {
        DateTime t;
        TextBox box = Find<TextBox>("BedtimeText");
        if (TryClock(box.Text, out t)) Settings.Set("bedtime.at", t.ToString("HH:mm", CultureInfo.InvariantCulture));
        box.Text = BedtimeLabel();
        Changed();
    }

    public void ShowWindow()
    {
        Window.Show();
        if (Window.WindowState == WindowState.Minimized) Window.WindowState = WindowState.Normal;
        Window.Activate();
    }

    void HideToTray()
    {
        Window.Hide();
        if (Settings.GetBool("tray.tip", false)) return;
        Settings.SetBool("tray.tip", true);
        Settings.Save();
        Tray.ShowBalloonTip(5000, "Still running here", "Click the hourglass to bring the window back. Right-click it to exit.", Forms.ToolTipIcon.None);
    }

    static bool OnScreen(double left, double top)
    {
        return left > SystemParameters.VirtualScreenLeft - 200 && top > SystemParameters.VirtualScreenTop - 10 &&
            left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 150 &&
            top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 100;
    }

    void SavePlace(Window w, string prefix)
    {
        Settings.SetNum(prefix + "left", w.Left);
        Settings.SetNum(prefix + "top", w.Top);
        Settings.Save();
    }

    public void ApplyTheme(int index)
    {
        theme = Theme.All[index];
        glass.Theme = miniGlass.Theme = theme;
        Window.Resources["Accent"] = new SolidColorBrush(theme.Accent);
        Window.Resources["AccentFill"] = new LinearGradientBrush(
            Hourglass.Mix(theme.Accent, Colors.Black, 0.22), Hourglass.Mix(theme.Accent2, Colors.Black, 0.22), 30);
        Find<Border>("Backdrop").Background = new LinearGradientBrush(theme.Top, theme.Bottom, 70);
        glass.InvalidateVisual();
        miniGlass.InvalidateVisual();
        trayKey = null;
        if (!loading) UpdateView();
    }

    // ---------- Mini hourglass ----------

    void BuildMini()
    {
        Mini = new Window();
        Mini.Title = "Mini hourglass";
        Mini.WindowStyle = WindowStyle.None;
        Mini.AllowsTransparency = true;
        Mini.Background = Brushes.Transparent;
        Mini.ShowInTaskbar = false;
        Mini.ShowActivated = false;
        Mini.Topmost = true;
        Mini.ResizeMode = ResizeMode.NoResize;
        Mini.Width = 130;
        Mini.Height = 186;
        Mini.ToolTip = "Double-click to open, right-click for options, scroll for ± 5 minutes";
        double left = Settings.GetNum("mini.left", double.NaN), top = Settings.GetNum("mini.top", double.NaN);
        if (!OnScreen(left, top))
        {
            left = SystemParameters.WorkArea.Right - 150;
            top = SystemParameters.WorkArea.Bottom - 206;
        }
        Mini.Left = left;
        Mini.Top = top;

        miniTime.Foreground = Brushes.White;
        miniTime.FontFamily = new FontFamily("Segoe UI Semibold");
        miniTime.FontSize = 17;
        miniTime.HorizontalAlignment = HorizontalAlignment.Center;
        Border tag = new Border();
        tag.Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0));
        tag.CornerRadius = new CornerRadius(10);
        tag.Padding = new Thickness(9, 1, 9, 3);
        tag.HorizontalAlignment = HorizontalAlignment.Center;
        tag.Child = miniTime;
        DockPanel d = new DockPanel();
        DockPanel.SetDock(tag, Dock.Bottom);
        d.Children.Add(tag);
        d.Children.Add(miniGlass);
        Mini.Content = d;

        Mini.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2) { ShowWindow(); return; }
            Mini.DragMove();
            SavePlace(Mini, "mini.");
        };
        Mini.MouseRightButtonUp += delegate { Tray.ContextMenuStrip.Show(Forms.Cursor.Position); };
        Mini.MouseWheel += delegate(object s, MouseWheelEventArgs e) { Adjust(e.Delta > 0 ? 5 : -5); };
        Mini.Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
        {
            if (exiting) return;
            e.Cancel = true;
            SetMini(false);
        };
    }

    public void SetMini(bool on)
    {
        if (on) Mini.Show(); else Mini.Hide();
        Settings.SetBool("mini", on);
        Changed();
    }

    // ---------- Notification area ----------

    void BuildTray()
    {
        Tray = new Forms.NotifyIcon();
        Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open", null, delegate { ShowWindow(); }).Font = new System.Drawing.Font(menu.Font, System.Drawing.FontStyle.Bold);
        miniItem = Item(menu.Items, "Mini hourglass", delegate { SetMini(!Mini.IsVisible); });
        menu.Items.Add(new Forms.ToolStripSeparator());

        Forms.ToolStripMenuItem start = Item(menu.Items, "Start", null);
        foreach (int hour in presetHours)
        {
            int h = hour;
            Item(start.DropDownItems, h == 1 ? "1 hour" : h + " hours", delegate { StartPreset(h); });
        }
        pauseItem = Item(menu.Items, "Pause", delegate { TogglePause(); });
        addItem = Item(menu.Items, "Add 30 minutes", delegate { Adjust(30); });
        removeItem = Item(menu.Items, "Remove 30 minutes", delegate { Adjust(-30); });
        cancelItem = Item(menu.Items, "Cancel countdown", delegate { Stop("Cancelled. The PC will stay awake."); });
        menu.Items.Add(new Forms.ToolStripSeparator());

        Forms.ToolStripMenuItem when = Item(menu.Items, "When time runs out", null);
        for (int i = 0; i < Power.Names.Length; i++)
        {
            int index = i;
            actionItems.Add(Item(when.DropDownItems, Power.Names[i], delegate { SetAction(index); }));
        }
        autoItem = Item(menu.Items, "Start with Windows", delegate { SetAutoStart(!autoItem.Checked); });
        Item(menu.Items, "Settings", delegate { ShowWindow(); ShowPage(true); });
        menu.Items.Add(new Forms.ToolStripSeparator());
        Item(menu.Items, "Exit", delegate
        {
            if (!Timer.Active || Ask("Exit and cancel the countdown?")) { Timer.Stop(); Settings.SaveCountdown(Timer); Exit(); }
        });
        menu.Opening += delegate
        {
            pauseItem.Text = Timer.Paused ? "Resume" : "Pause";
            pauseItem.Enabled = addItem.Enabled = removeItem.Enabled = cancelItem.Enabled = Timer.Active;
            miniItem.Checked = Mini.IsVisible;
            autoItem.Checked = Installer.AutoStart;
            for (int i = 0; i < actionItems.Count; i++) actionItems[i].Checked = i == Action;
        };
        Tray.ContextMenuStrip = menu;
        Tray.MouseClick += delegate(object s, Forms.MouseEventArgs e)
        {
            if (e.Button == Forms.MouseButtons.Left) ToggleWindow();
        };
    }

    static Forms.ToolStripMenuItem Item(Forms.ToolStripItemCollection to, string text, EventHandler click)
    {
        Forms.ToolStripMenuItem i = new Forms.ToolStripMenuItem(text, null, click);
        to.Add(i);
        return i;
    }

    void ToggleWindow()
    {
        if (Window.IsVisible && Window.WindowState != WindowState.Minimized) Window.Hide(); else ShowWindow();
    }

    void UpdateTray(string tip)
    {
        Tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        string label = Timer.Active ? IconArt.Label(Timer.Remaining) : "";
        string key = label + "|" + (int)(Timer.Progress * 16) + warned + Timer.Paused + Timer.Active;
        if (key == trayKey) return;
        trayKey = key;
        int size = Math.Max(16, Forms.SystemInformation.SmallIconSize.Width);
        byte[] png = Timer.Active ? IconArt.TimerPng(size, theme, label, Timer.Progress, warned, Timer.Paused) : IconArt.GlassPng(size, theme);
        using (MemoryStream ms = new MemoryStream(png))
        using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(ms))
        {
            IntPtr h = bmp.GetHicon();
            System.Drawing.Icon old = Tray.Icon;
            using (System.Drawing.Icon borrowed = System.Drawing.Icon.FromHandle(h))
                Tray.Icon = (System.Drawing.Icon)borrowed.Clone();
            // Clone of a handle-based icon still points at it, so the handle is freed with the next icon.
            if (old != null) old.Dispose();
            if (trayHandle != IntPtr.Zero) DestroyIcon(trayHandle);
            trayHandle = h;
        }
        Tray.Visible = true;
    }
    IntPtr trayHandle;

    // ---------- Drawing state ----------

    void Frame()
    {
        DateTime now = DateTime.UtcNow;
        double dt = Math.Min(0.1, (now - lastFrame).TotalSeconds);
        lastFrame = now;
        bool main = Window.IsVisible && Window.WindowState != WindowState.Minimized && glass.IsVisible;
        if (main) glass.Advance(dt);
        if (Mini.IsVisible) miniGlass.Advance(dt);
        // Smooth while moving, slower when idle, nearly stopped when hidden.
        int ms = !main && !Mini.IsVisible ? 500 : glass.Animating || miniGlass.Animating ? 33 : 100;
        if (frames.Interval.TotalMilliseconds != ms) frames.Interval = TimeSpan.FromMilliseconds(ms);
    }

    public void UpdateView()
    {
        if (loading) return;
        bool on = Timer.Active;
        string time = Countdown.Format(on ? Timer.Remaining : Chosen());
        string status = message;
        if (on)
        {
            DateTime at = Timer.DeadlineUtc.ToLocalTime();
            string when = (at.Date == Timer.Now().ToLocalTime().Date ? "" : at.ToString("ddd ")) + at.ToShortTimeString();
            string verb = Power.Verbs[Action];
            status = Timer.Paused ? "Paused" : waiting ? "Time's up. Waiting until you've been away 5 minutes" :
                verb + " at " + when;
            if (warned && !waiting && !Timer.Paused) status = verb + " in a moment. Add time or cancel";
        }
        else if (AtClock && message.StartsWith("Pick")) status = Power.Verbs[Action] + " at " + ClockChoice().ToString("ddd ") + ClockChoice().ToShortTimeString();

        Find<TextBlock>("TimeText").Text = time;
        Find<TextBlock>("TimeText").Foreground = warned ? new SolidColorBrush(Color.FromRgb(255, 150, 130)) : Brushes.White;
        Find<TextBlock>("StatusText").Text = status;
        Find<UIElement>("SetupRow").Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        Find<UIElement>("AdjustRow").Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        Find<UIElement>("PauseButton").Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        Find<Button>("PauseButton").Content = Timer.Paused ? "Resume" : "Pause";
        Button start = Find<Button>("StartButton");
        start.Content = on ? "Cancel" : "Start";
        start.IsEnabled = on || Chosen() > TimeSpan.Zero;

        Window.Title = (on ? time + " - " : "") + Installer.AppName + (Test ? " (TEST)" : "");
        Window.TaskbarItemInfo.ProgressState = !on ? TaskbarItemProgressState.None : warned ? TaskbarItemProgressState.Error :
            Timer.Paused ? TaskbarItemProgressState.Paused : TaskbarItemProgressState.Normal;
        Window.TaskbarItemInfo.ProgressValue = 1 - Timer.Progress;

        miniTime.Text = on ? time : "Ready";
        glass.Progress = miniGlass.Progress = Timer.Progress;
        glass.Flowing = miniGlass.Flowing = on && !Timer.Paused && !waiting;
        glass.Alarm = miniGlass.Alarm = warned && !Timer.Paused;
        UpdateTray(on ? time + " left. " + status : Installer.AppName);
    }

    // ---------- Install and autostart ----------

    void RefreshInstall()
    {
        Find<CheckBox>("AutoStartBox").IsChecked = Installer.AutoStart;
        Find<Button>("InstallButton").Content = Installer.RunningInstalled ? "Installed ✓" : Installer.IsInstalled ? "Update installed copy" : "Install";
        Find<Button>("InstallButton").IsEnabled = !Installer.RunningInstalled;
        Find<Button>("UninstallButton").IsEnabled = Installer.IsInstalled;
        Find<TextBlock>("InstallNote").Text = Installer.IsInstalled
            ? "You can also uninstall from Windows Settings > Apps."
            : "Installing adds it to the Start menu, just for you. Works without installing too.";
    }

    bool Ask(string question)
    {
        return MessageBox.Show(Window, question, Installer.AppName, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
    }

    bool Guard(System.Action act)
    {
        if (Test) { MessageBox.Show(Window, "Turned off in test mode.", Installer.AppName); return false; }
        try { act(); return true; }
        catch (Exception ex)
        {
            MessageBox.Show(Window, "That didn't work: " + ex.Message, Installer.AppName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return false;
        }
    }

    void SetAutoStart(bool on)
    {
        Guard(delegate { Installer.AutoStart = on; });
        RefreshInstall();
    }

    void InstallClicked()
    {
        if (!Guard(Installer.Install)) return;
        Settings.SaveCountdown(Timer); // the installed copy picks the countdown up
        Program.Relaunch = Installer.InstalledExe;
        Exit();
    }

    void UninstallClicked()
    {
        if (!Ask("Uninstall Hourglass Sleep Timer? This also removes autostart, your settings and any running countdown.")) return;
        if (!Guard(Installer.Uninstall)) return;
        Settings.Persist = false;
        Exit();
    }

    public void Exit()
    {
        exiting = true;
        logic.Stop();
        frames.Stop();
        Power.KeepAwake(false);
        UnregisterHotKey(source.Handle, 1);
        Tray.Visible = false;
        Tray.Dispose();
        Mini.Close();
        Window.Close();
        if (Application.Current != null) Application.Current.Shutdown();
    }

    public void SessionEnding() { exiting = true; Settings.SaveCountdown(Timer); }

    // ---------- Hotkey ----------

    void SetHotkey()
    {
        UnregisterHotKey(source.Handle, 1);
        if (!Settings.GetBool("hotkey", false)) return;
        if (RegisterHotKey(source.Handle, 1, 0x4003, 0x48)) return; // Ctrl+Alt, no repeat, H
        Settings.SetBool("hotkey", false);
        Find<CheckBox>("HotkeyBox").IsChecked = false;
        if (!loading) MessageBox.Show(Window, "Another app already uses Ctrl+Alt+H.", Installer.AppName);
    }

    IntPtr Hook(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == 0x0312) { ToggleWindow(); handled = true; }
        return IntPtr.Zero;
    }

    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
}
