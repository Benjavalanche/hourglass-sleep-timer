// The settings panel beside the timer. Each tab is built when opened and dropped when closed.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Forms = System.Windows.Forms;

public partial class TimerApp
{
    public const string Version = "5.3";
    static readonly string[] tabNames = { "Themes", "Timer", "Bedtime", "Alerts", "Hotkeys", "Window", "Install", "About" };
    static readonly string[] tabIcons = { "\uE790", "\uE916", "\uE708", "\uEA8F", "\uE765", "\uE737", "\uE896", "\uE946" };
    public readonly Dictionary<string, FrameworkElement> Parts = new Dictionary<string, FrameworkElement>(); // the open tab's controls, by name
    StackPanel page;
    double shifted;
    readonly RadioButton[] tabs = new RadioButton[tabNames.Length];

    public bool SettingsShown { get { return Find<UIElement>("SettingsPane").Visibility == Visibility.Visible; } }

    void BuildTabs()
    {
        page = Find<StackPanel>("Page");
        for (int i = 0; i < tabNames.Length; i++)
        {
            int index = i;
            RadioButton r = new RadioButton();
            r.Style = (Style)Window.FindResource("Nav");
            r.Content = tabNames[index];
            r.Tag = tabIcons[index];
            tabs[index] = r;
            r.GroupName = "Tab";
            r.Checked += delegate { if (SettingsShown) ShowTab(index); };
            Find<Panel>("Tabs").Children.Add(r);
        }
    }

    void OpenTab(int index)
    {
        bool open = SettingsShown && !closing;
        if (open) { ShowTab(index); return; }
        Settings.SetNum("tab", index);
        if (closing) { EndSlide(); ShowTab(index); } else SlideSettings(true);
    }

    public void ShowSettings(bool on)
    {
        EndSlide();
        if (on == SettingsShown) return;
        bool normal = Window.WindowState == WindowState.Normal;
        double now = Window.ActualWidth > 0 ? Window.ActualWidth : Window.Width, pane = PaneWidth * zoom;
        Find<UIElement>("SettingsPane").Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (normal)
        {
            double widest = Forms.Screen.FromHandle(source.Handle).WorkingArea.Width / Scale(source.Handle) + 24;
            if (on) { plainWidth = now; Window.Width = Math.Min(widest, now + pane); }
            else { Window.Width = plainWidth > 0 ? plainWidth : Math.Max(Window.MinWidth, now - pane); plainWidth = 0; }
        }
        Window.UpdateLayout();
        Arrange();
        Window.UpdateLayout();
        Find<Button>("SettingsButton").Content = on ? "\uE72B" : "\uE713";
        Find<Button>("SettingsButton").ToolTip = on ? "Close settings" : "Settings";
        int dock = Settings.GetInt("dock", -1, -1, 8);
        if (!normal) { }
        else if (dock >= 0) DockTo(Window, "", dock, MainPad);
        else if (on) // slide left if the panel would hang off the screen, and back again afterwards
        {
            RECT r;
            System.Drawing.Rectangle area;
            int inset = Measure(Window, MainPad, out r, out area), over = r.Right - inset - area.Right;
            shifted = 0;
            if (over > 0)
            {
                double before = Window.Left;
                Move(Window, Math.Max(area.Left - inset, r.Left - over), r.Top);
                shifted = before - Window.Left;
            }
        }
        else { Window.Left += shifted; shifted = 0; }

        if (on)
        {
            int open = Settings.GetInt("tab", 0, 0, tabNames.Length - 1);
            if (tabs[open].IsChecked == true) ShowTab(open); else tabs[open].IsChecked = true;
        }
        else
        {
            if (capturing >= 0) hotkeys.Register();
            capturing = -1;
            undo = null;
            page.Children.Clear();
            Parts.Clear();
        }
        UpdateView();
    }

    public void ShowTab(int index)
    {
        if (capturing >= 0) { capturing = -1; hotkeys.Register(); }
        if (undo != null && undoPage != index) undo = null;
        bool turned = !Parts.ContainsKey("page" + index);
        Settings.SetNum("tab", index);
        Settings.Save();
        tabs[index].IsChecked = true;
        page.Children.Clear();
        Parts.Clear();
        Parts["page" + index] = page;
        if (turned) { Find<ScrollViewer>("Scroller").ScrollToTop(); EasePage(); }
        switch (index)
        {
            case 0: ThemesTab(); break;
            case 1: TimerTab(); break;
            case 2: BedtimeTab(); break;
            case 3: AlertsTab(); break;
            case 4: HotkeysTab(); break;
            case 5: WindowTab(); break;
            case 6: InstallTab(); break;
            default: AboutTab(); break;
        }
        if (index < pageKeys.Length) { Head("Defaults"); ResetRow(index); }
    }

    // ---------- Tabs ----------

    bool pickPiece; // which half of the Themes page is open

    void ThemesTab()
    {
        UniformGrid halves = new UniformGrid();
        halves.Rows = 1;
        halves.Margin = new Thickness(-3, 0, -3, 2);
        for (int i = 0; i < 2; i++)
        {
            bool second = i == 1;
            RadioButton half = Chip(second ? "Timepiece" : "Window style", "Half", second == pickPiece);
            half.Click += delegate { pickPiece = second; ShowTab(0); EasePage(); };
            Parts["half" + i] = half;
            halves.Children.Add(half);
        }
        page.Children.Add(halves);
        Note(pickPiece ? "The clock or object that counts down. Any of them works with any window style." : "How the whole program looks: colors, font, buttons and title bar.");

        UniformGrid grid = new UniformGrid();
        grid.Columns = pickPiece ? 4 : 3;
        grid.Margin = new Thickness(-3, 0, -3, 4);
        page.Children.Add(grid);
        string look = theme.Id, timepiece = Theme.Find(Settings.Get("piece", "")) == null ? "" : Settings.Get("piece", "");
        List<Theme> all = new List<Theme>(Theme.All);
        all.AddRange(Theme.Mine);
        if (pickPiece) Tile(grid, "Match window", theme.Piece ?? theme, "piece.match", timepiece == "", delegate { SetTheme(look, ""); });
        foreach (Theme each in all)
        {
            Theme t = each;
            if (t.PieceOnly && !pickPiece) continue;
            if (pickPiece) Tile(grid, PieceName(t), t.Piece ?? t, "piece" + t.Id, timepiece == t.Id, delegate { SetTheme(theme.Id, t.Id); });
            else Tile(grid, t.Name, t, "look" + t.Id, look == t.Id, delegate { SetTheme(t.Id, Settings.Get("piece", "")); });
        }

        PressRow("Surprise me", delegate
        {
            Random any = new Random();
            string look2 = Theme.All[any.Next(20)].Id;
            SetTheme(look2, any.Next(3) == 0 ? "" : Theme.All[any.Next(Theme.All.Length)].Id);
            ShowTab(0);
        });
        if (pickPiece) { Note("Match window goes back to the timepiece made for the window style. The timepiece also sets the icon, start button wording and alert sound. Windows 3.1's clock has a surprise for you after a minute away from the PC."); return; }
        Label("Windows 10 and 11 colors");
        Choices("syscolor", new[] { "Match this PC", "Light", "Dark" }, 0, delegate { Theme.MatchWindows(Settings.GetInt("syscolor", 0, 0, 2)); ApplyTheme(); ShowTab(0); });
        Head("Make your own");
        Label("1. Press Create a theme. A text file opens, with a note beside every setting.");
        Label("2. Change some colors, save, then click this window. It updates straight away.");
        Label("3. For your own timepiece, put a picture in the themes folder and type its name after \"timepiece\".");
        PressRow("Create a theme", delegate
        {
            if (Test) return;
            string path;
            try { path = Theme.CreateFile(); }
            catch (Exception ex) { MessageBox.Show(Window, "That didn't work: " + ex.Message, Installer.AppName); return; }
            Theme.Refresh(true);
            SetTheme(Path.GetFileName(path), "");
            ShowTab(0);
            using (System.Diagnostics.Process.Start("notepad.exe", "\"" + path + "\"")) { }
        });
        if (theme.File != null)
        {
            string file = theme.File;
            PressRow("Edit " + theme.Name, delegate { if (!Test) using (System.Diagnostics.Process.Start("notepad.exe", "\"" + file + "\"")) { } });
        }
        if (theme.Problems != "") Label("These lines in " + theme.Name + " couldn't be used:\n" + theme.Problems);
        PressRow("Open the themes folder", delegate
        {
            if (Test) return;
            Directory.CreateDirectory(Theme.Folder);
            using (System.Diagnostics.Process.Start("explorer.exe", "\"" + Theme.Folder + "\"")) { }
        });
        Note("Theme files are plain text, so they're safe to share. To add someone else's, put the file in the themes folder. \"Custom\" above is the example you start from.");
    }

    static string PieceName(Theme t)
    {
        if (t.PieceOnly) return t.Name;
        if (t.Kind == Kind.Win31 && !t.IsCustom) return "Clock 3.1";
        return t.Era ? t.Name.Replace("Windows ", "Progress ") : t.Name;
    }

    void Tile(Panel grid, string label, Theme t, string part, bool on, System.Action pick)
    {
        Image pic = new Image();
        pic.Source = Picture(pickPiece ? IconArt.PiecePng(68, 80, t, 0.35, true) : IconArt.WindowPng(184, 138, t));
        pic.Width = pickPiece ? 68 : 92;
        pic.Height = pickPiece ? 80 : 69;
        TextBlock name = new TextBlock();
        name.Text = label;
        name.FontSize = pickPiece ? 10 : 11;
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        name.MaxWidth = pickPiece ? 78 : 98;
        name.HorizontalAlignment = HorizontalAlignment.Center;
        StackPanel inside = new StackPanel();
        inside.Children.Add(pic);
        inside.Children.Add(name);
        RadioButton b = new RadioButton();
        b.GroupName = "Theme";
        b.Style = (Style)Window.FindResource("Tile");
        b.Height = pickPiece ? 104 : 94;
        b.Margin = new Thickness(4);
        if (pickPiece) { b.Background = Art.Ramp(70, t.Top, t.Bottom); name.Foreground = Art.Solid(t.Ink); name.FontFamily = new FontFamily(t.Font); }
        else { name.SetResourceReference(TextBlock.ForegroundProperty, "Ink"); b.SetResourceReference(Control.BackgroundProperty, "Glass"); name.Margin = new Thickness(0, 3, 0, 0); }
        b.Content = inside;
        b.ToolTip = label;
        b.IsChecked = on;
        b.Click += delegate { pick(); };
        Parts[part] = b;
        grid.Children.Add(b);
    }

    void TimerTab()
    {
        Head("Quick times");
        TextBox times = Entry("presets", Durations.Join(Presets()), delegate(string s)
        {
            List<TimeSpan> list = Durations.ParseList(s);
            if (list.Count == 0) return null;
            Settings.Set("presets", Durations.Join(list));
            BuildPresets();
            return Durations.Join(list);
        });
        times.TextAlignment = TextAlignment.Left;
        page.Children.Add(times);
        Note("Up to 12, separated by commas. Try 45s, 90m, 1h 30m, 3d or 2w. The longest is 10 years.");
        LabelRow("Small step button", Step("step.small", delegate { return SmallStep; }));
        LabelRow("Large step button", Step("step.big", delegate { return BigStep; }));

        Head("Note");
        TextBox note = Entry("note", Settings.Get("note", ""), delegate(string s) { Settings.Set("note", s.Replace('\r', ' ').Replace('\n', ' ').Trim()); return null; });
        note.MaxLength = 80;
        page.Children.Add(note);
        Note("Shown under the countdown and in alerts, such as \"Oven\" or \"Backup running\".");

        Head("When time runs out");
        Toggle("idlewait", "Wait until I've been away", false, null);
        TimeRow("Away means nothing pressed or moved for", "idle.need", 300, 10, 86400, false);
        Toggle("idle.pads", "Count game controllers too", true, null);
        Toggle("busywait", "Wait for downloads and heavy work to finish", false, null);
        Note("Holds off until the processor and network have been quiet for a minute.");
        Toggle("upwait", "Wait while this PC is streaming", false, null);
        LabelRow("Streaming means uploading over", Entry("up.limit", UploadLimit.ToString("0.#") + " Mbps", delegate(string s)
        {
            double v;
            System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(s, @"^\s*(\d+([.,]\d+)?)\s*(mbps|mb|m)?\s*$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (m.Success && double.TryParse(m.Groups[1].Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && v >= 0.1 && v <= 10000) Settings.SetNum("up.limit", v);
            return UploadLimit.ToString("0.#") + " Mbps";
        }));
        TimeRow("Stopped when it's under that for", "up.calm", 300, 10, 43200, false);
        TextBlock live = Say("Measuring this PC's upload...", 12, "Soft", new Thickness(0, 1, 0, 3));
        Parts["up.now"] = live;
        WatchUpload(live);
        Note("Games and video sent to a TV, tablet or phone upload steadily, usually at 5 to 50 Mbps. The PC stays awake until that stops.");
        TimeRow("Longest to wait", "waitmax", 0, 1, Durations.Max.TotalSeconds, true);
        Note("After this long it goes ahead anyway. Use 0 to wait as long as it takes.");
        Toggle("fade", "Fade the volume out over the last minute", false, delegate { if (!Settings.GetBool("fade", false)) Fader.Restore(); });
        Note("Your volume goes back to normal when you return.");
        Toggle("repeat", "Repeat (Just alert and Open a file only)", false, null);
        Toggle("keepawake", "Keep the PC awake while counting", true, TimerChanged);
        string file = Settings.Get("open.file", "");
        PressRow("File to open: " + (file == "" ? "none chosen" : Path.GetFileName(file)), delegate { if (PickFile()) ShowTab(1); });
    }

    // A box for a length of time, saved in seconds. zero: 0 is allowed and means never.
    void TimeRow(string label, string key, double fallback, double min, double max, bool zero)
    {
        Func<string> now = delegate
        {
            double s = Settings.GetNum(key, fallback);
            return s <= 0 ? "0" : Durations.Short(TimeSpan.FromSeconds(s));
        };
        LabelRow(label, Entry(key, now(), delegate(string s)
        {
            TimeSpan t;
            if (zero && s.Trim() == "0") Settings.SetNum(key, 0);
            else if (Durations.TryParse(s, out t) && t.TotalSeconds >= min && t.TotalSeconds <= max) Settings.SetNum(key, t.TotalSeconds);
            return now();
        }));
    }

    // Shows the current upload while the Timer page is open.
    void WatchUpload(TextBlock live)
    {
        UploadMeter meter = new UploadMeter();
        meter.Read = Upload.Read;
        meter.QuietFor(DateTime.UtcNow, 1);
        System.Windows.Threading.DispatcherTimer t = new System.Windows.Threading.DispatcherTimer();
        t.Interval = TimeSpan.FromSeconds(4.2);
        t.Tick += delegate
        {
            FrameworkElement open;
            if (exiting || !Parts.TryGetValue("up.now", out open) || open != live) { t.Stop(); return; }
            meter.QuietFor(DateTime.UtcNow, 1);
            live.Text = "This PC is uploading " + meter.Mbps.ToString("0.0") + " Mbps right now.";
        };
        t.Start();
    }

    TextBox Step(string key, Func<int> now)
    {
        return Entry(key, Durations.Short(TimeSpan.FromMinutes(now())), delegate(string s)
        {
            TimeSpan t;
            if (Durations.TryParse(s, out t) && t.TotalMinutes >= 1 && t.TotalDays <= 365) { Settings.SetNum(key, Math.Round(t.TotalMinutes)); BuildPresets(); }
            return Durations.Short(TimeSpan.FromMinutes(now()));
        });
    }

    void BedtimeTab()
    {
        Head("Bedtime");
        Toggle("bedtime", "Count down to bedtime automatically", false, null);
        LabelRow("Bedtime", Clock("bedtime.at", "23:30"));
        Toggle("bedtime.weekend", "Different time on Friday and Saturday", false, null);
        LabelRow("Friday and Saturday", Clock("bedtime.late", "23:59"));
        UniformGrid row = new UniformGrid();
        row.Rows = 1;
        row.Margin = new Thickness(-3, 6, -3, 4);
        for (int i = 0; i < 7; i++)
        {
            int day = i;
            ToggleButton b = new ToggleButton();
            b.Style = (Style)Window.FindResource("Pill");
            b.Content = CultureInfo.CurrentCulture.DateTimeFormat.AbbreviatedDayNames[i];
            b.FontSize = 11.5;
            string days = Settings.Get("bedtime.days", "1111111");
            b.IsChecked = days.Length != 7 || days[i] != '0';
            b.Click += delegate
            {
                string d = Settings.Get("bedtime.days", "1111111");
                char[] c = (d.Length == 7 ? d : "1111111").ToCharArray();
                c[day] = b.IsChecked == true ? '1' : '0';
                Settings.Set("bedtime.days", new string(c));
                Changed();
            };
            Parts["day" + i] = b;
            row.Children.Add(b);
        }
        page.Children.Add(row);
        TimeRow("Start counting this long before", "bedtime.lead", 900, 60, 43200, false);
        Parts["bedtime.next"] = Say("", 13, "Ink", new Thickness(0, 6, 0, 2));
        PressRow("Skip the next one", delegate
        {
            DateTime next;
            if (NextBedtime(Timer.Now().ToLocalTime(), out next)) Settings.Set("bedtime.last", Stamp(next));
            Changed();
        });
        ShowNextBedtime();
        Note("The countdown uses the action picked on the timer. Cancel it to skip that night. The app needs to be running, so turn on Start with Windows too.");
    }

    void ShowNextBedtime()
    {
        FrameworkElement line;
        if (!Parts.TryGetValue("bedtime.next", out line)) return;
        DateTime next;
        bool on = Settings.GetBool("bedtime", false), any = NextBedtime(Timer.Now().ToLocalTime(), out next);
        ((TextBlock)line).Text = !on ? "Bedtime is off." : any ? "Next: " + next.ToString("dddd ") + next.ToShortTimeString() : "No days are picked.";
        Parts["Skip the next one"].IsEnabled = on && any;
    }

    TextBox Clock(string key, string fallback)
    {
        Func<string> now = delegate { DateTime t; return TryClock(Settings.Get(key, fallback), out t) ? t.ToShortTimeString() : fallback; };
        return Entry(key, now(), delegate(string s)
        {
            DateTime t;
            if (TryClock(s, out t)) Settings.Set(key, t.ToString("HH:mm", CultureInfo.InvariantCulture));
            return now();
        });
    }

    void AlertsTab()
    {
        Head("Warning");
        TimeRow("Warn me this long before", "warn", 60, 1, 86400, true);
        Note("Such as 30s, 2m or 1h. Use 0 for no warning.");
        Head("How to tell me");
        Toggle("notify.window", "Bring the timer to the front", true, null);
        Toggle("notify.balloon", "Windows notification", false, null);
        Toggle("notify.flash", "Flash the taskbar button", false, null);
        Toggle("notify.banner", "Large banner across the top of the screen", false, null);
        Toggle("notify.glow", "Glow around the edge of the screen", false, null);
        PressRow("Try it", delegate
        {
            Announce("This is how a warning looks");
            PlaySound();
            System.Windows.Threading.DispatcherTimer end = new System.Windows.Threading.DispatcherTimer();
            end.Interval = TimeSpan.FromSeconds(3);
            end.Tick += delegate { end.Stop(); if (!warned && !alerting) { CloseGlow(); CloseBanner(); Window.Topmost = Settings.GetBool("topmost", false); } };
            end.Start();
        });

        Head("After a sleep");
        Toggle("notify.night", "Tell me how it went when I'm back", true, null);
        Note("A Windows notification with when the PC slept, when it woke and what woke it. The latest one is also on the About page.");

        Head("Sound");
        UniformGrid grid = new UniformGrid();
        grid.Columns = 3;
        grid.Margin = new Thickness(-3, 0, -3, 0);
        int picked = Settings.GetInt("sound.kind", Settings.GetBool("sound", true) ? 0 : 12, 0, Sound.Names.Length - 1);
        for (int i = 0; i < Sound.Names.Length; i++)
        {
            int index = i;
            RadioButton r = Chip(Sound.Names[i], "Sound", i == picked);
            r.Click += delegate
            {
                if (index == 11)
                {
                    Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog();
                    d.Filter = "Sounds|*.wav;*.mp3;*.wma;*.m4a|All files|*.*";
                    if (d.ShowDialog(Window) == true) Settings.Set("sound.file", d.FileName);
                }
                Settings.SetNum("sound.kind", index);
                Changed();
                PlaySound();
            };
            Parts["sound" + i] = r;
            grid.Children.Add(r);
        }
        page.Children.Add(grid);
        SliderRow("Loudness", "sound.volume", 0.05, 1, 0.7, null);
        TimeRow("Just alert keeps ringing for", "alert.length", 60, 1, 3600, false);
    }

    void HotkeysTab()
    {
        Head("Hotkeys that work everywhere");
        for (int i = 0; i < HotKeys.Ids.Length; i++)
        {
            int index = i;
            Button b = new Button();
            b.Content = hotkeys.Failed[i] ? HotKeys.Pretty(hotkeys.Get(i)) + " (in use)" : HotKeys.Pretty(hotkeys.Get(i));
            b.Width = 160;
            b.Click += delegate
            {
                if (capturing >= 0) ShowTab(4);
                capturing = index;
                hotkeys.Unregister(); // so the current combinations can be typed again
                ((Button)Parts["key" + index]).Content = "Press the keys...";
            };
            LabelRow(HotKeys.Labels[i], b);
            Parts["key" + i] = b;
        }
        Note("Click a box, then press a combination that includes Ctrl, Alt or the Windows key. Backspace clears it and Esc leaves it alone.\n\n\"In use\" means another app or Windows already owns that combination.");
        Head("In the timer window");
        Note("Space pauses, Enter starts from the time boxes, Esc goes back or hides the window, and the mouse wheel over the timepiece changes the time.");
        foreach (string[] k in new[] { new[] { "+  and  -", "Add or remove the small step" }, new[] { "Ctrl + 1 to 9", "Start a quick time" }, new[] { "Ctrl + ,", "Open or close settings" }, new[] { "Ctrl + M", "Show or hide the mini timer" }, new[] { "F1", "About and what's new" } })
        {
            TextBlock keys = new TextBlock();
            keys.Text = k[0];
            keys.Width = 110;
            keys.SetResourceReference(TextBlock.ForegroundProperty, "Accent");
            LabelRow(k[1], keys);
        }
    }

    void CaptureKey(KeyEventArgs e)
    {
        e.Handled = true;
        Key key = e.Key == Key.System ? e.SystemKey : e.Key;
        int index = capturing;
        if (key == Key.Escape) hotkeys.Register();
        else if (key == Key.Back || key == Key.Delete) hotkeys.Set(index, "");
        else
        {
            string combo = HotKeys.Combo(Keyboard.Modifiers, key);
            if (combo == null) return;
            hotkeys.Set(index, combo);
        }
        capturing = -1;
        Settings.Save();
        ShowTab(4);
    }

    void WindowTab()
    {
        Head("Look");
        SliderRow("Transparency", "glass", 0, 0.65, 0, delegate(double v) { Find<UIElement>("Backdrop").Opacity = 1 - v; });
        Toggle("topmost", "Always on top", false, delegate { Window.Topmost = warned || Settings.GetBool("topmost", false); });
        Label("Size");
        UniformGrid sizes = new UniformGrid();
        sizes.Rows = 1;
        sizes.Margin = new Thickness(-3, 0, -3, 0);
        string[] names = { "Small", "Normal", "Large", "Wide" };
        double[,] wh = { { 340, 575 }, { 412, 700 }, { 520, 890 }, { 860, 550 } };
        for (int i = 0; i < 4; i++)
        {
            int index = i;
            Button b = new Button();
            b.Content = names[i];
            b.FontSize = 11.5;
            b.Click += delegate { SetSize(wh[index, 0], wh[index, 1]); };
            Parts["size" + i] = b;
            sizes.Children.Add(b);
        }
        page.Children.Add(sizes);
        Note("Or drag any edge or corner. It stops where the text would get too small to read.");
        Label("Animation");
        Choices("smooth", new[] { "Barely moves", "Balanced", "Smoothest" }, 1, SyncSpeed);
        Note("Balanced is easy on the battery. Nothing is drawn while the timer is hidden.");
        Label("Settings motion");
        Choices("motion", new[] { "Off", "Smooth", "Springy" }, 1, delegate { });
        Toggle("close.exit", "Close button exits the app", false, null);
        Note("Otherwise it hides in the notification area. It always hides during a countdown.");

        Head("Docking");
        Toggle("snap", "Snap to screen edges when dragged close", true, null);
        Grid both = new Grid();
        both.ColumnDefinitions.Add(new ColumnDefinition());
        both.ColumnDefinitions.Add(new ColumnDefinition());
        both.Children.Add(DockPad("This window", "", 0));
        both.Children.Add(DockPad("Mini timer", "mini.", 1));
        page.Children.Add(both);
        Note("Pick a spot and it stays there, even if your screen or taskbar changes. Drag to free it.");

        Head("Mini timer");
        Toggle("mini", "Show the mini timer", false, delegate { SetMini(Settings.GetBool("mini", false)); });
        SliderRow("Size", "mini.size", 0.6, 2.5, 1, delegate { SizeMini(); });
        SliderRow("Transparency", "mini.glass", 0, 0.8, 0, delegate { SizeMini(); });
        Note("It grows away from the nearest screen edge. You can also hold Ctrl and scroll over it.");
        Head("Edge bar");
        Choices("bar", new[] { "Off", "Top", "Bottom", "Left", "Right" }, 0, ApplyEdgeBar);
        Note("A thin line along the edge of your main screen that shrinks as time runs out. Clicks pass straight through it.");
    }

    UIElement DockPad(string title, string prefix, int column)
    {
        StackPanel p = new StackPanel();
        Grid.SetColumn(p, column);
        TextBlock t = new TextBlock();
        t.Text = title;
        p.Children.Add(t);
        UniformGrid g = new UniformGrid();
        g.Columns = 3;
        g.Width = 132;
        g.HorizontalAlignment = HorizontalAlignment.Left;
        g.Margin = new Thickness(-2, 2, 0, 6);
        string[] arrows = { "↖", "↑", "↗", "←", "●", "→", "↙", "↓", "↘" };
        int now = Settings.GetInt(prefix + "dock", -1, -1, 8);
        for (int i = 0; i < 9; i++)
        {
            int cell = i;
            RadioButton b = Chip(arrows[i], "Dock" + prefix, i == now);
            b.Margin = new Thickness(2);
            b.Height = 28;
            b.Click += delegate
            {
                if (prefix == "") DockTo(Window, prefix, cell, MainPad);
                else
                {
                    if (!MiniShown) { SetMini(true); ((CheckBox)Parts["mini"]).IsChecked = true; }
                    DockTo(Mini, prefix, cell, MiniPad);
                }
            };
            Parts[prefix + "dock" + i] = b;
            g.Children.Add(b);
        }
        p.Children.Add(g);
        return p;
    }

    void InstallTab()
    {
        Head("Startup");
        CheckBox auto = new CheckBox();
        auto.Content = "Start with Windows";
        auto.IsChecked = Installer.AutoStart;
        auto.Click += delegate { SetAutoStart(auto.IsChecked == true); };
        Parts["autostart"] = auto;
        page.Children.Add(auto);
        Note("Starts hidden in the notification area. Turn it off here at any time.");
        Head("Install");
        Note(Installer.IsInstalled ? "Installed for you. You can also uninstall from Windows Settings > Apps."
            : "Not installed. It works fine as it is, but installing adds it to your Start menu. No administrator rights needed.");
        if (!Installer.RunningInstalled) PressRow(Installer.IsInstalled ? "Update the installed copy" : "Install", InstallClicked);
        if (Installer.IsInstalled) PressRow("Uninstall and remove everything", UninstallClicked);
        BackupRows();
        Head("Defaults");
        PressRow("Return everything to defaults", delegate
        {
            if (Test || !Ask("Return every setting to its default, including themes, times and hotkeys? This cancels any countdown. Theme files you made are kept.")) return;
            Timer.Stop();
            Program.Relaunch = Installer.CurrentExe;
            Exit();
            Settings.Clear();
        });
    }

    void AboutTab()
    {
        Image logo = new Image();
        logo.Source = Picture(IconArt.PiecePng(104, 130, piece, 0.4, true));
        logo.Width = 104;
        logo.Height = 130;
        page.Children.Add(logo);
        Centered(Installer.AppName, 19, "Ink");
        Centered("Version " + Version, 12.5, "Soft");
        Head("Credits");
        Label("Idea and direction: Benjavalanche");
        Label("Design and code: Claude Opus 5.6, by Anthropic");
        Note("Made together in December 2026. The flying toasters in Windows 3.1 are a fond nod to the screen savers of the day.");

        Head("Your timers");
        double count = Settings.GetNum("stats.count", 0), minutes = Settings.GetNum("stats.minutes", 0);
        Label(count == 0 ? "No finished countdowns yet." : string.Format("{0:0} finished, {1} counted down in total.", count, Durations.Short(TimeSpan.FromMinutes(Math.Min(minutes, 5e8)))));
        List<string> lines = History.Read();
        for (int i = 0; i < Math.Min(8, lines.Count); i++)
        {
            string[] f = lines[i].Split('|');
            if (f.Length == 3) Small(f[0] + "   " + f[1] + "   " + f[2]);
        }
        string[] night = Settings.Get("night.report", "").Split('|');
        if (night[0] != "")
        {
            Head("The last sleep");
            Label(night[0]);
            for (int i = 1; i < night.Length; i++) Small(night[i]);
        }
        if (lines.Count > 0) PressRow("Clear history", delegate { History.Clear(); Settings.Remove("night.report"); Settings.SetNum("stats.count", 0); Settings.SetNum("stats.minutes", 0); Settings.Save(); ShowTab(7); });

        using (StreamReader r = new StreamReader(typeof(TimerApp).Assembly.GetManifestResourceStream("Changelog")))
        {
            string line;
            while ((line = r.ReadLine()) != null)
            {
                if (line.StartsWith("## ")) Head("What's new in " + line.Substring(3));
                else if (line.StartsWith("- ")) Small("•  " + line.Substring(2));
            }
        }
    }

    // ---------- Building blocks ----------

    TextBlock Say(string text, double size, string color, Thickness margin)
    {
        TextBlock t = new TextBlock();
        t.Text = text;
        t.FontSize = size;
        t.SetResourceReference(TextBlock.ForegroundProperty, color);
        t.Margin = margin;
        t.TextWrapping = TextWrapping.Wrap;
        page.Children.Add(t);
        return t;
    }

    void Head(string text)
    {
        TextBlock t = new TextBlock();
        t.Text = text;
        t.Style = (Style)Window.FindResource("Head");
        t.FontSize = 14;
        page.Children.Add(t);
    }

    void Label(string text) { Say(text, 13, "Ink", new Thickness(0, 4, 0, 2)); }
    void Note(string text) { Say(text, 12, "Soft", new Thickness(0, 1, 0, 6)); }
    void Small(string text) { Say(text, 12, "Soft", new Thickness(0, 1, 0, 3)); }
    void Centered(string text, double size, string color) { Say(text, size, color, new Thickness(0, 2, 0, 0)).TextAlignment = TextAlignment.Center; }

    void Toggle(string key, string text, bool fallback, System.Action after)
    {
        CheckBox box = new CheckBox();
        box.Content = text;
        box.IsChecked = Settings.GetBool(key, fallback);
        box.Click += delegate
        {
            Settings.SetBool(key, box.IsChecked == true);
            if (after != null) after();
            Changed();
        };
        Parts[key] = box;
        page.Children.Add(box);
    }

    // commit saves the text and returns what to show, or null to leave it as typed.
    TextBox Entry(string key, string text, Func<string, string> commit)
    {
        TextBox box = new TextBox();
        box.Text = text;
        box.FontSize = 13;
        box.Height = 32;
        box.LostKeyboardFocus += delegate
        {
            string shown = commit(box.Text);
            if (shown != null) box.Text = shown;
            Changed();
        };
        Parts[key] = box;
        return box;
    }

    void LabelRow(string text, FrameworkElement control)
    {
        DockPanel d = new DockPanel();
        d.Margin = new Thickness(0, 3, 0, 3);
        if (control is TextBox) control.Width = 110;
        DockPanel.SetDock(control, Dock.Right);
        d.Children.Add(control);
        TextBlock t = new TextBlock();
        t.Text = text;
        t.TextWrapping = TextWrapping.Wrap;
        t.VerticalAlignment = VerticalAlignment.Center;
        d.Children.Add(t);
        page.Children.Add(d);
    }

    void PressRow(string text, System.Action act)
    {
        Button b = new Button();
        TextBlock t = new TextBlock();
        t.Text = text;
        t.TextTrimming = TextTrimming.CharacterEllipsis;
        b.Content = t;
        b.Margin = new Thickness(0, 4, 0, 4);
        b.Click += delegate { act(); };
        Parts[text] = b;
        page.Children.Add(b);
    }

    static RadioButton Chip(string text, string group, bool on)
    {
        RadioButton r = new RadioButton();
        r.Content = text;
        r.GroupName = group;
        r.FontSize = 11.5;
        r.IsChecked = on;
        return r;
    }

    void Choices(string key, string[] names, int fallback, System.Action after)
    {
        UniformGrid row = new UniformGrid();
        row.Rows = 1;
        row.Margin = new Thickness(-3, 0, -3, 0);
        int now = Settings.GetInt(key, fallback, 0, names.Length - 1);
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            RadioButton r = Chip(names[i], key, i == now);
            r.Click += delegate { Settings.SetNum(key, index); after(); Changed(); };
            Parts[key + i] = r;
            row.Children.Add(r);
        }
        page.Children.Add(row);
    }

    void SliderRow(string text, string key, double min, double max, double fallback, Action<double> live)
    {
        Slider s = new Slider();
        s.Minimum = min;
        s.Maximum = max;
        s.Value = Settings.GetNum(key, fallback);
        s.IsMoveToPointEnabled = true;
        s.Width = 160;
        TextBlock value = new TextBlock(); // shows the value, and puts the default back when clicked
        value.Width = 42;
        value.TextAlignment = TextAlignment.Right;
        value.VerticalAlignment = VerticalAlignment.Center;
        value.Cursor = Cursors.Hand;
        value.ToolTip = "Click for the default, " + (fallback * 100).ToString("0") + "%";
        value.Text = (s.Value * 100).ToString("0") + "%";
        value.SetResourceReference(TextBlock.ForegroundProperty, "Soft");
        value.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { s.Value = fallback; Settings.Save(); e.Handled = true; };
        s.ValueChanged += delegate
        {
            Settings.SetNum(key, s.Value);
            value.Text = (s.Value * 100).ToString("0") + "%";
            if (live != null) live(s.Value);
        };
        s.LostMouseCapture += delegate { Settings.Save(); };
        s.LostKeyboardFocus += delegate { Settings.Save(); };
        Parts[key] = s;
        Parts[key + ".value"] = value;
        StackPanel both = new StackPanel();
        both.Orientation = Orientation.Horizontal;
        both.Children.Add(s);
        both.Children.Add(value);
        LabelRow(text, both);
    }

    // ---------- Install and autostart ----------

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
        if (Parts.ContainsKey("autostart")) ((CheckBox)Parts["autostart"]).IsChecked = Installer.AutoStart;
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
        if (!Ask("Uninstall " + Installer.AppName + "? This also removes autostart, your settings, history and any running countdown.")) return;
        Fader.Restore();
        if (!Guard(Installer.Uninstall)) return;
        Settings.Persist = false;
        Exit();
    }
}
