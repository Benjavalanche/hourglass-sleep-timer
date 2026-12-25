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
    const double Shadow = 32, PaneWidth = 470; // the shadow takes 16 on each side

    public Window Window;
    public readonly TaskbarProgress Taskbar = new TaskbarProgress();
    readonly Timepiece glass = new Timepiece();
    readonly DispatcherTimer frames = new DispatcherTimer(DispatcherPriority.Render);
    DateTime lastFrame = DateTime.UtcNow;
    Theme theme = Theme.All[Theme.Default], piece = Theme.All[Theme.Default]; // the window style and the timepiece
    HwndSource source;
    HotKeys hotkeys;
    int capturing = -1; // hotkey row waiting for a key press
    string viewKey;
    TextBlock timeText, statusText;
    double zoom = 1;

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
        Size start = Smallest(Math.Min(4000, Settings.GetNum("width", 412)), Math.Min(4000, Settings.GetNum("height", 700)), 0, 0);
        Window.MinWidth = Math.Floor(380 * MinZoom + Shadow);
        Window.MinHeight = Math.Floor(440 * MinZoom + Shadow);
        Window.Width = start.Width;
        Window.Height = start.Height;
        Window.SizeChanged += delegate { Arrange(); };
        Find<FrameworkElement>("ProgressTrack").SizeChanged += delegate { ShowProgress(); };
        Window.Topmost = Settings.GetBool("topmost", false);
        Window.MouseLeftButtonDown += delegate { Drag(Window, "", MainPad); };
        Window.PreviewMouseDown += delegate { if (alerting) { StopAlert(); UpdateView(); } };
        Window.Closing += delegate(object s, System.ComponentModel.CancelEventArgs e)
        {
            if (exiting) return;
            e.Cancel = true;
            CloseClicked();
        };
        Window.PreviewKeyDown += OnKey;
        Window.IsVisibleChanged += delegate { viewKey = null; UpdateView(); };
        Window.StateChanged += delegate { SyncSpeed(); };
        Window.Activated += delegate { CheckThemeFiles(); SyncSpeed(); };
        Window.Deactivated += delegate { SyncSpeed(); };
        glass.MouseWheel += delegate(object s, MouseWheelEventArgs e)
        {
            Nudge(e.Delta > 0 ? SmallStep : -SmallStep);
        };

        Click("CloseButton", CloseClicked);
        Click("MinButton", delegate { Window.WindowState = WindowState.Minimized; });
        Click("MiniButton", delegate { SetMini(!MiniShown); if (MiniShown) Window.Hide(); });
        Click("SettingsButton", ToggleSettings);
        Click("MenuMini", delegate { SetMini(!MiniShown); });
        Click("MenuSettings", ToggleSettings);
        Click("MenuAbout", delegate { OpenTab(7); });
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
            r.Checked += delegate
            {
                if (index != Action) SetAction(index);
            };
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
        BuildMotion();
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
        ShowNextBedtime();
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
            if (alerting) Cancel(); else if (SettingsShown) SlideSettings(false); else HideToTray();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && typing != null)
        {
            if (typing.Name.EndsWith("Box") && !Timer.Active) StartChosen();
            else typing.MoveFocus(new TraversalRequest(FocusNavigationDirection.Next)); // commits a settings box
            e.Handled = true;
        }
        else if (e.Key == Key.F1) { OpenTab(7); e.Handled = true; }
        else if (Keyboard.Modifiers == ModifierKeys.Control && Shortcut(e.Key)) e.Handled = true;
        else if (typing == null && Keyboard.Modifiers != ModifierKeys.Control && (e.Key == Key.Add || e.Key == Key.OemPlus || e.Key == Key.Subtract || e.Key == Key.OemMinus))
        {
            Nudge(e.Key == Key.Add || e.Key == Key.OemPlus ? SmallStep : -SmallStep);
            e.Handled = true;
        }
        else if (e.Key == Key.Space && Timer.Active && (Keyboard.FocusedElement == Window || Keyboard.FocusedElement == null))
        {
            TogglePause();
            e.Handled = true;
        }
    }

    // Combinations with Ctrl, while the timer window is in front.
    public bool Shortcut(Key key)
    {
        int digit = key >= Key.D1 && key <= Key.D9 ? key - Key.D1 : key >= Key.NumPad1 && key <= Key.NumPad9 ? key - Key.NumPad1 : -1;
        if (digit >= 0)
        {
            if (Timer.Active || digit >= Presets().Count) return false; // never replaces a running countdown
            StartPreset(Presets()[digit]);
        }
        else if (key == Key.OemComma) ToggleSettings();
        else if (key == Key.M) SetMini(!MiniShown);
        else return false;
        return true;
    }

    void Nudge(int minutes) { if (Timer.Active) Adjust(minutes); else StepMinutes(minutes); }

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
        else if (msg == Command.Message)
        {
            Command c = Command.Receive(l);
            if (c != null) { handled = true; return (IntPtr)Do(c); }
        }
        else if (msg == 0x0084 && Window.WindowState == WindowState.Normal) // which edge is the mouse on?
        {
            int edge = Edge(hwnd, (short)(l.ToInt64() & 0xFFFF), (short)(l.ToInt64() >> 16 & 0xFFFF));
            if (edge > 0) { handled = true; return (IntPtr)edge; }
        }
        else if (msg == 0x0024) FitMaximized(hwnd, l);
        else if (msg == 0x0214) { LimitSize(hwnd, w.ToInt32(), l); handled = true; return (IntPtr)1; }
        else if (msg == 0x0231) sizeBefore = new Size(Window.ActualWidth, Window.ActualHeight);
        else if (msg == 0x0232 && sizeBefore != new Size(Window.ActualWidth, Window.ActualHeight)) Resized();
        else if (msg == 0x007E || msg == 0x001A && w.ToInt32() == 0x2F) // screens or the taskbar changed
            Window.Dispatcher.BeginInvoke(DispatcherPriority.Background, new System.Action(Redock));
        else if (msg == 0x001A || msg == 0x0320) // Windows' own colors may have changed
            Window.Dispatcher.BeginInvoke(DispatcherPriority.Background, new System.Action(SystemColorsChanged));
        return IntPtr.Zero;
    }

    void SystemColorsChanged()
    {
        if (loading || exiting || !Theme.MatchWindows(Settings.GetInt("syscolor", 0, 0, 2)) || !theme.Modern && !piece.Modern) return;
        ApplyTheme();
    }

    void ShowProgress()
    {
        FrameworkElement fill = Find<FrameworkElement>("Progress");
        double w = Timer.Active ? Math.Max(0, Find<FrameworkElement>("ProgressTrack").ActualWidth - 2 * fill.Margin.Left) * Timer.Progress : 0;
        if (Math.Abs(w - fill.Width) > 0.4 || double.IsNaN(fill.Width) || w == 0) fill.Width = w;
    }

    // ---------- Size ----------

    const double MinZoom = 0.8; // any smaller and the text is hard to read

    // The nearest size, no smaller than asked for, where everything fits. fix: 1 width is being changed, 2 height, 0 both.
    public static Size Smallest(double w, double h, double pane, int fix)
    {
        double tallW = (380 + pane) * MinZoom + Shadow, tallH = 668 * MinZoom + Shadow, wideW = (690 + pane) * MinZoom + Shadow, wideH = 440 * MinZoom + Shadow;
        Size tall = new Size(Math.Max(w, tallW), Math.Max(h, tallH)), wide = new Size(Math.Max(w, wideW), Math.Max(h, wideH));
        if (fix == 1) return h >= tallH ? tall : wide;
        if (fix == 2) return w >= wideW ? wide : tall;
        return tall.Width - w + tall.Height - h <= wide.Width - w + wide.Height - h ? tall : wide;
    }

    // Stops an edge that's being dragged before the controls get too small.
    void LimitSize(IntPtr hwnd, int edge, IntPtr rect)
    {
        RECT r = (RECT)System.Runtime.InteropServices.Marshal.PtrToStructure(rect, typeof(RECT));
        double k = Scale(hwnd);
        Size s = Smallest((r.Right - r.Left) / k, (r.Bottom - r.Top) / k, SettingsShown ? PaneWidth : 0, edge <= 2 ? 1 : edge == 3 || edge == 6 ? 2 : 0);
        int w = (int)Math.Round(s.Width * k), h = (int)Math.Round(s.Height * k);
        if (edge == 1 || edge == 4 || edge == 7) r.Left = r.Right - w; else r.Right = r.Left + w;
        if (edge == 3 || edge == 4 || edge == 5) r.Top = r.Bottom - h; else r.Bottom = r.Top + h;
        System.Runtime.InteropServices.Marshal.StructureToPtr(r, rect, false);
    }

    Size sizeBefore;
    double plainWidth; // the width to go back to when settings close, or 0

    // Scales the controls to the window. Wide windows put the timepiece beside them.
    void Arrange()
    {
        double w = Window.ActualWidth - Shadow, h = Window.ActualHeight - Shadow, pane = SettingsShown ? PaneWidth : 0;
        if (w <= 0 || h <= 0) return;
        double tall = Math.Min(w / (380 + pane), h / 668), wide = Math.Min(w / (690 + pane), h / 440);
        bool side = wide > tall * 1.05;
        zoom = Math.Max(0.3, Math.Min(4, side ? wide : tall));
        FrameworkElement scaled = Find<FrameworkElement>("Scaled"), controls = Find<FrameworkElement>("Controls");
        ScaleTransform now = scaled.LayoutTransform as ScaleTransform;
        if (now == null || Math.Abs(now.ScaleX - zoom) > 0.001) scaled.LayoutTransform = new ScaleTransform(zoom, zoom);
        TextOptions.SetTextFormattingMode(Window, Math.Abs(zoom - 1) < 0.01 ? TextFormattingMode.Display : TextFormattingMode.Ideal);
        DockPanel.SetDock(controls, side ? Dock.Right : Dock.Bottom);
        controls.Width = side ? 350 : double.NaN;
        controls.Margin = new Thickness(side ? 12 : 0, 0, 0, 0);
        Border band = Find<Border>("TitleBand");
        band.Height = (theme.Menu ? 24 : 42) * zoom;
        band.Margin = theme.Bevel && theme.Menu ? new Thickness(theme.Edge, theme.Edge, theme.Edge, 0) : new Thickness(0);
    }

    // The user finished dragging an edge.
    void Resized()
    {
        plainWidth = 0;
        SaveSize();
        int dock = Settings.GetInt("dock", -1, -1, 8);
        if (dock >= 0) DockTo(Window, "", dock, MainPad); else SavePlace(Window, "");
        Settings.Save();
    }

    void SaveSize()
    {
        if (Window.WindowState != WindowState.Normal) return;
        Settings.SetNum("width", Math.Round(Window.ActualWidth - (SettingsShown ? PaneWidth * zoom : 0)));
        Settings.SetNum("height", Math.Round(Window.ActualHeight));
    }

    public void SetSize(double width, double height)
    {
        RECT r;
        System.Drawing.Rectangle area;
        Measure(Window, MainPad, out r, out area);
        double k = Scale(source.Handle), extra = SettingsShown ? PaneWidth * Math.Max(Math.Min((width - Shadow) / 380, (height - Shadow) / 668), Math.Min((width - Shadow) / 690, (height - Shadow) / 440)) : 0;
        Window.WindowState = WindowState.Normal;
        Window.Width = Math.Min(width + extra, area.Width / k + 24);
        Window.Height = Math.Min(height, area.Height / k + 24);
        Window.UpdateLayout();
        plainWidth = SettingsShown ? width : 0;
        Settings.SetNum("width", width);
        Settings.SetNum("height", Window.Height);
        int dock = Settings.GetInt("dock", -1, -1, 8);
        if (dock >= 0) DockTo(Window, "", dock, MainPad); else KeepOnScreen(Window, MainPad);
        Settings.Save();
    }

    void KeepOnScreen(Window win, double pad)
    {
        RECT r;
        System.Drawing.Rectangle area;
        int inset = Measure(win, pad, out r, out area), w = r.Right - r.Left, h = r.Bottom - r.Top;
        if (r.Left > area.Right || r.Right < area.Left) return; // hidden off to the side on purpose
        Move(win, Math.Max(area.Left - inset, Math.Min(r.Left, area.Right - w + inset)), Math.Max(area.Top - inset, Math.Min(r.Top, area.Bottom - h + inset)));
    }

    // Windows' code for the edge or corner at a screen position, or 0. The visible edge is 16 in from the window's.
    static int Edge(IntPtr hwnd, int x, int y)
    {
        RECT r;
        GetWindowRect(hwnd, out r);
        double k = Scale(hwnd), near = 21 * k, corner = 38 * k;
        double left = x - r.Left, right = r.Right - x, top = y - r.Top, bottom = r.Bottom - y;
        if (Math.Min(Math.Min(left, right), Math.Min(top, bottom)) > near) return 0;
        bool l = left < corner, t = top < corner, rr = right < corner, b = bottom < corner;
        if (t && l) return 13;
        if (t && rr) return 14;
        if (b && l) return 16;
        if (b && rr) return 17;
        return left <= near ? 10 : right <= near ? 11 : top <= near ? 12 : 15;
    }

    // A maximized window leaves the taskbar visible.
    static void FitMaximized(IntPtr hwnd, IntPtr info)
    {
        System.Windows.Forms.Screen s = System.Windows.Forms.Screen.FromHandle(hwnd);
        int pad = (int)(13 * Scale(hwnd));
        System.Runtime.InteropServices.Marshal.WriteInt32(info, 8, s.WorkingArea.Width + 2 * pad);
        System.Runtime.InteropServices.Marshal.WriteInt32(info, 12, s.WorkingArea.Height + 2 * pad);
        System.Runtime.InteropServices.Marshal.WriteInt32(info, 16, s.WorkingArea.Left - s.Bounds.Left - pad);
        System.Runtime.InteropServices.Marshal.WriteInt32(info, 20, s.WorkingArea.Top - s.Bounds.Top - pad);
    }

    // ---------- Theme ----------

    static Color ButtonShade(Color c) // dark enough for white text
    {
        while (Art.Brightness(c) > 118) c = Art.Dark(c, 0.06);
        return c;
    }

    // look: the window style. timepiece: another theme's timepiece, or "" for the one that matches.
    public void SetTheme(string look, string timepiece)
    {
        Settings.Set("theme", look);
        Settings.Set("piece", timepiece);
        ApplyTheme();
        Changed();
    }

    // Picks up edits to custom theme files when the window comes back to the front.
    void CheckThemeFiles()
    {
        if (loading || exiting || !Theme.Refresh(false)) return;
        ApplyTheme();
        if (SettingsShown && Settings.GetInt("tab", 0, 0, 7) == 0) ShowTab(0);
    }

    public void ApplyTheme()
    {
        theme = Theme.Find(Settings.Get("theme", Theme.All[Theme.Default].Id)) ?? Theme.All[Theme.Default];
        if (theme.PieceOnly) theme = Theme.All[Theme.Default];
        Theme own = Theme.Find(Settings.Get("piece", "")) ?? theme;
        piece = own.Piece ?? own;
        glass.Scene.Theme = piece;
        if (miniGlass != null) miniGlass.Scene.Theme = piece;
        ResourceDictionary r = Window.Resources;
        bool modern = theme.Modern;
        r["Accent"] = Art.Solid(modern ? theme.Accent2 : theme.Light ? Art.Dark(theme.Accent, 0.15) : Art.Light(theme.Accent, theme.Era ? 0.35 : 0.15));
        Brush fill = modern ? Art.Solid(theme.Accent) : Art.Ramp(20, ButtonShade(Art.Brightness(theme.Accent) > 165 ? Art.Mix(theme.Accent, theme.Accent2, 0.55) : theme.Accent), ButtonShade(theme.Accent2));
        r["AccentFill"] = fill;
        r["PrimaryFill"] = theme.Primary ?? fill;
        r["PrimaryInk"] = Art.Solid(theme.PrimaryInk);
        r["Ink"] = Art.Solid(theme.Ink);
        r["Soft"] = Art.Solid(Art.Alpha(theme.Ink, 0.78));
        r["Glass"] = Art.Solid(theme.Fill);
        r["GlassHover"] = Art.Solid(Art.Alpha(theme.Ink, theme.Light ? 0.12 : 0.24));
        r["Line"] = Art.Solid(theme.Rule);
        r["Field"] = Art.Solid(theme.Field);
        r["FieldInk"] = Art.Solid(theme.FieldInk);
        r["TitleInk"] = Art.Solid(theme.TitleInk);
        r["EdgeLight"] = theme.Bevel ? Brushes.White : Brushes.Transparent;
        r["EdgeDark"] = theme.Bevel ? Art.Solid(Color.FromRgb(96, 96, 96)) : Brushes.Transparent;
        r["Shine"] = theme.Gloss ? Art.Ramp(90, Color.FromArgb(110, 255, 255, 255), Color.FromArgb(40, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)) : Brushes.Transparent;
        // A picked button: colored in, or pressed down in the raised style.
        r["OnFill"] = theme.Bevel && theme.Era ? Art.Solid(Color.FromRgb(228, 228, 228)) : fill;
        r["OnInk"] = theme.Bevel && theme.Era ? Brushes.Black : modern ? Art.Solid(theme.PrimaryInk) : Brushes.White;
        r["Tip"] = Art.Solid(Art.Mix(theme.Top, theme.Bottom, 0.5));
        r["OnEdgeLight"] = theme.Bevel ? Art.Solid(Color.FromRgb(96, 96, 96)) : Brushes.Transparent;
        r["OnEdgeDark"] = theme.Bevel ? Brushes.White : Brushes.Transparent;
        r["NavOn"] = theme.Bevel && theme.Era || theme.Kind == Kind.WinXP && theme.Era ? Brushes.White : r["Glass"];
        r["PrimaryEdge"] = !theme.Era ? Art.Solid(Color.FromArgb(112, 255, 255, 255)) : theme.Bevel ? Brushes.Black : Art.Solid(theme.Accent);
        r["PrimaryWidth"] = new Thickness(theme.Era && theme.Kind <= Kind.Win7 ? 2 : 1);
        r["CapFill"] = theme.Menu ? theme.Bevel ? Art.Solid(theme.Fill) : Art.Ramp(80, Color.FromRgb(122, 170, 250), Color.FromRgb(36, 94, 220)) : Art.Solid(Color.FromArgb(1, 255, 255, 255));
        r["CapEdge"] = theme.Menu && !theme.Bevel ? Art.Solid(Color.FromArgb(190, 255, 255, 255)) : Brushes.Transparent;
        r["CapInk"] = theme.Menu && theme.Bevel ? Brushes.Black : Art.Solid(theme.TitleInk);
        r["CapLight"] = theme.Menu ? r["EdgeLight"] : Brushes.Transparent;
        r["CapDark"] = theme.Menu ? r["EdgeDark"] : Brushes.Transparent;
        r[typeof(CheckBox)] = r[theme.ClassicChecks ? "Classic" : "Switch"];
        r[typeof(System.Windows.Controls.Primitives.ScrollBar)] = r[theme.Bevel ? "RaisedScroll" : "SlimScroll"];
        r[typeof(Slider)] = r[theme.Bevel ? "RaisedSlider" : "SlimSlider"];
        Find<UIElement>("Sheen").Visibility = modern || theme.Bevel && theme.Era ? Visibility.Collapsed : Visibility.Visible; // these eras were flat
        ProgressStyle(r, fill);

        Border band = Find<Border>("TitleBand");
        band.Background = theme.Title;
        double round = theme.Menu && theme.Bevel ? 0 : theme.Corner;
        band.CornerRadius = new CornerRadius(round, round, 0, 0);
        Button close = Find<Button>("CloseButton");
        if (theme.RedClose) { close.Background = Art.Ramp(90, Color.FromRgb(233, 140, 120), Color.FromRgb(200, 50, 28)); close.Foreground = Brushes.White; }
        else { close.ClearValue(Control.BackgroundProperty); close.ClearValue(Control.ForegroundProperty); }

        bool menu = theme.Menu;
        Find<UIElement>("MenuBar").Visibility = menu ? Visibility.Visible : Visibility.Collapsed;
        Find<UIElement>("MiniButton").Visibility = Find<UIElement>("SettingsButton").Visibility = menu ? Visibility.Collapsed : Visibility.Visible;
        FrameworkElement header = Find<FrameworkElement>("Header");
        header.Height = menu ? 24 : 38;
        header.Margin = menu ? new Thickness(7, theme.Bevel ? 2 : 1, 7, 0) : new Thickness(14, 4, 12, 0);
        foreach (string n in new[] { "MiniButton", "SettingsButton", "MinButton", "CloseButton" })
        {
            Button b = Find<Button>(n);
            b.Width = menu ? 20 : 32;
            b.Height = menu ? 18 : 28;
            b.FontSize = menu ? 9 : 12;
            b.Margin = new Thickness(menu && theme.Kind != Kind.Win31 ? 1.5 : 0, 0, 0, 0);
        }
        TextBlock heading = Find<TextBlock>("Heading");
        heading.FontSize = menu ? 12.5 : 14;
        heading.TextAlignment = theme.Era && theme.Kind == Kind.Win31 ? TextAlignment.Center : TextAlignment.Left;
        Find<UIElement>("AppIcon").Visibility = theme.Era ? Visibility.Visible : Visibility.Collapsed;
        r["Rim"] = theme.Rim.HasValue ? Art.Solid(theme.Rim.Value) : Art.Ramp(50, Art.Light(theme.Frame, 0.5), theme.Frame, theme.FrameDark, theme.Frame);
        r["RimWidth"] = new Thickness(theme.Edge);
        r["ThemeFont"] = new FontFamily(theme.Font);
        r["Corner"] = theme.Era && theme.Kind == Kind.WinXP ? new CornerRadius(theme.Corner, theme.Corner, 0, 0) : new CornerRadius(theme.Corner);
        r["PillCorner"] = new CornerRadius(theme.Pill);
        Find<Border>("Base").Background = Art.Ramp(70, theme.Top, theme.Bottom);
        Find<Border>("Texture").Background = theme.Texture();
        Find<UIElement>("Backdrop").Opacity = 1 - Settings.GetNum("glass", 0);
        ThemeMenu();
        BitmapImage icon = Picture(IconArt.PiecePng(48, 48, piece, 0.35, false));
        Window.Icon = icon;
        Find<Image>("AppIcon").Source = icon;
        Arrange();
        if (!Timer.Active) message = null;
        ThemeOverlays();
        glass.InvalidateVisual();
        trayKey = viewKey = null;
        if (!loading) UpdateView();
    }

    // The bar under the time: a thin line, or the era's own progress bar.
    void ProgressStyle(ResourceDictionary r, Brush fill)
    {
        Border track = Find<Border>("ProgressTrack"), bar = Find<Border>("Progress");
        Kind k = theme.Kind;
        bool chunky = theme.Era && k <= Kind.Win7;
        track.Height = chunky ? 14 : 4;
        track.CornerRadius = bar.CornerRadius = new CornerRadius(chunky ? k >= Kind.WinXP ? 3 : 0 : 2);
        track.BorderThickness = new Thickness(chunky ? 1 : 0);
        bar.Height = chunky ? 10 : 4;
        bar.Margin = new Thickness(chunky ? 2 : 0, 0, chunky ? 2 : 0, 0);
        track.Background = !chunky ? Art.Solid(Art.Alpha(theme.Ink, 0.2)) : k == Kind.Win95 ? Brushes.Transparent : k == Kind.WinVista ? Art.Solid(Color.FromArgb(40, 255, 255, 255)) : Brushes.White;
        track.BorderBrush = Art.Solid(chunky ? k == Kind.WinVista ? Color.FromArgb(120, 255, 255, 255) : k == Kind.Win31 ? Colors.Black : Color.FromRgb(120, 120, 120) : Colors.Transparent);
        Brush green = Art.Ramp(90, Color.FromRgb(200, 245, 192), Color.FromRgb(47, 196, 47), Color.FromRgb(189, 240, 180));
        bar.Background = !chunky ? fill : k == Kind.Win31 ? Art.Solid(theme.Accent) : k == Kind.Win95 ? Blocks(Art.Solid(theme.Accent)) : k == Kind.WinXP ? Blocks(green)
            : Art.Ramp(90, Color.FromRgb(182, 245, 176), Color.FromRgb(16, 179, 42), Color.FromRgb(76, 224, 92));
    }

    static Brush Blocks(Brush color)
    {
        DrawingBrush b = new DrawingBrush(new GeometryDrawing(color, null, new RectangleGeometry(new Rect(0, 0, 8, 10))));
        b.TileMode = TileMode.Tile;
        b.ViewportUnits = b.ViewboxUnits = BrushMappingMode.Absolute;
        b.Viewport = b.Viewbox = new Rect(0, 0, 10, 10);
        b.Freeze();
        return b;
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
        s.Saver = piece.Kind == Kind.Win31 && s.Flowing && !s.Alarm && IdleSeconds() > 60;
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
        else status = piece.Ready;

        // Nothing below runs unless something visible changed.
        string key = time + status + on + Timer.Paused + warned + alerting + SettingsShown;
        logic.Interval = TimeSpan.FromMilliseconds(on && (MainShown || MiniShown) ? 250 : 1000);
        if (key == viewKey) return;
        viewKey = key;

        timeText.Text = time;
        timeText.Foreground = warned || alerting ? Art.Solid(theme.Light ? Color.FromRgb(190, 30, 20) : Color.FromRgb(255, 160, 140)) : Art.Solid(theme.Ink);
        ShowProgress();
        statusText.Text = status;
        Find<UIElement>("SetupRow").Visibility = on ? Visibility.Collapsed : Visibility.Visible;
        Find<UIElement>("AdjustRow").Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        Find<UIElement>("PauseButton").Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        Find<Button>("PauseButton").Content = Timer.Paused ? "Resume" : "Pause";
        Button start = Find<Button>("StartButton");
        start.Content = alerting ? "Dismiss" : on ? "Cancel" : piece.StartText;
        start.IsEnabled = on || alerting || Chosen() > TimeSpan.Zero;

        Window.Title = (on ? time + " - " : "") + Installer.AppName + (Test ? " (TEST)" : "");
        if (Window.IsVisible) Taskbar.Show(source.Handle, !on ? 0 : warned ? 4 : Timer.Paused ? 8 : 2, 1 - Timer.Progress);
        if (miniTime != null) miniTime.Text = on ? time : alerting ? "Time's up" : "Ready";
        UpdateBar();
        UpdateTray(on ? time + " left. " + status.Replace("\n", ". ") : Installer.AppName);
        SyncSpeed();
    }
}
