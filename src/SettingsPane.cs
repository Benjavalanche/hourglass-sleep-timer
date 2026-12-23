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

public partial class TimerApp
{
    public const string Version = "3.0";
    static readonly string[] tabNames = { "Themes", "Timer", "Bedtime", "Alerts", "Hotkeys", "Window", "Install", "About" };
    public readonly Dictionary<string, FrameworkElement> Parts = new Dictionary<string, FrameworkElement>(); // the open tab's controls, by name
    StackPanel page;
    double shifted;

    public bool SettingsShown { get { return Find<UIElement>("SettingsPane").Visibility == Visibility.Visible; } }

    void BuildTabs()
    {
        page = Find<StackPanel>("Page");
        for (int i = 0; i < tabNames.Length; i++)
        {
            int index = i;
            RadioButton r = new RadioButton();
            r.Content = tabNames[i];
            r.GroupName = "Tab";
            r.Checked += delegate { if (SettingsShown) ShowTab(index); };
            Find<Panel>("Tabs").Children.Add(r);
        }
    }

    public void ShowSettings(bool on)
    {
        if (on == SettingsShown) return;
        Find<UIElement>("SettingsPane").Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        Window.Width = on ? WideWidth : PlainWidth;
        Window.UpdateLayout();
        Find<Button>("SettingsButton").Content = on ? "\uE72B" : "\uE713";
        Find<Button>("SettingsButton").ToolTip = on ? "Close settings" : "Settings";
        int dock = Settings.GetInt("dock", -1, -1, 8);
        if (dock >= 0) DockTo(Window, "", dock, MainPad);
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
            RadioButton tab = (RadioButton)Find<Panel>("Tabs").Children[Settings.GetInt("tab", 0, 0, tabNames.Length - 1)];
            if (tab.IsChecked == true) ShowTab(Find<Panel>("Tabs").Children.IndexOf(tab)); else tab.IsChecked = true;
        }
        else
        {
            capturing = -1;
            page.Children.Clear();
            Parts.Clear();
        }
        UpdateView();
    }

    public void ShowTab(int index)
    {
        if (capturing >= 0) { capturing = -1; hotkeys.Register(); }
        Settings.SetNum("tab", index);
        Settings.Save();
        ((RadioButton)Find<Panel>("Tabs").Children[index]).IsChecked = true;
        page.Children.Clear();
        Parts.Clear();
        Find<ScrollViewer>("Scroller").ScrollToTop();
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
    }

    // ---------- Tabs ----------

    void ThemesTab()
    {
        string group = null;
        UniformGrid grid = null;
        for (int i = 0; i < Theme.All.Length; i++)
        {
            int index = i;
            Theme t = Theme.All[i];
            string g = i < 5 ? "Hourglasses" : i < 7 ? "Long ago" : i < 9 ? "The 20th century" : "The far future";
            if (g != group)
            {
                Head(group = g);
                grid = new UniformGrid();
                grid.Columns = 4;
                grid.HorizontalAlignment = HorizontalAlignment.Left;
                page.Children.Add(grid);
            }
            Image pic = new Image();
            pic.Source = Picture(IconArt.PiecePng(68, 80, t, 0.35, true));
            pic.Width = 68;
            pic.Height = 80;
            TextBlock name = new TextBlock();
            name.Text = t.Name;
            name.FontSize = 10.5;
            name.FontFamily = new FontFamily(t.Font);
            name.HorizontalAlignment = HorizontalAlignment.Center;
            StackPanel inside = new StackPanel();
            inside.Children.Add(pic);
            inside.Children.Add(name);
            RadioButton b = new RadioButton();
            b.GroupName = "Theme";
            b.Height = 106;
            b.Width = 82;
            b.Margin = new Thickness(2);
            b.Background = Art.Ramp(70, t.Top, t.Bottom);
            b.Content = inside;
            b.ToolTip = t.Name;
            b.IsChecked = t == theme;
            b.Click += delegate { ApplyTheme(index); Settings.SetNum("theme", index); Changed(); };
            grid.Children.Add(b);
        }
        Note("Each theme changes the timepiece, colors, font, shapes, wording, icon and sound together.");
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
        PressRow("Back to 1h to 16h", delegate { Settings.Set("presets", DefaultPresets); BuildPresets(); Changed(); ShowTab(1); });
        LabelRow("Small step button", Step("step.small", delegate { return SmallStep; }));
        LabelRow("Large step button", Step("step.big", delegate { return BigStep; }));

        Head("Note");
        TextBox note = Entry("note", Settings.Get("note", ""), delegate(string s) { Settings.Set("note", s.Replace('\r', ' ').Replace('\n', ' ').Trim()); return null; });
        note.MaxLength = 80;
        page.Children.Add(note);
        Note("Shown under the countdown and in alerts, such as \"Oven\" or \"Backup running\".");

        Head("When time runs out");
        Toggle("idlewait", "Wait until I've been away for 5 minutes", false, null);
        Toggle("busywait", "Wait for downloads and heavy work to finish", false, null);
        Note("Holds off until the processor and network have been quiet for a minute.");
        Toggle("fade", "Fade the volume out over the last minute", false, delegate { if (!Settings.GetBool("fade", false)) Fader.Restore(); });
        Note("Your volume goes back to normal when you return.");
        Toggle("repeat", "Repeat (Just alert and Open a file only)", false, null);
        Toggle("keepawake", "Keep the PC awake while counting", true, TimerChanged);
        string file = Settings.Get("open.file", "");
        PressRow("File to open: " + (file == "" ? "none chosen" : Path.GetFileName(file)), delegate { if (PickFile()) ShowTab(1); });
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
        LabelRow("Bedtime", Entry("bedtime.at", BedtimeLabel(), delegate(string s)
        {
            DateTime t;
            if (TryClock(s, out t)) Settings.Set("bedtime.at", t.ToString("HH:mm", CultureInfo.InvariantCulture));
            return BedtimeLabel();
        }));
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
        Note("The countdown starts 15 minutes before, and uses the action picked on the timer. Cancel it to skip that night. The app needs to be running, so turn on Start with Windows too.");
    }

    string BedtimeLabel()
    {
        DateTime t;
        return TryClock(Settings.Get("bedtime.at", "23:30"), out t) ? t.ToShortTimeString() : "23:30";
    }

    void AlertsTab()
    {
        Head("Warning");
        LabelRow("Warn me this long before", Entry("warn", WarnSeconds == 0 ? "0" : Durations.Short(TimeSpan.FromSeconds(WarnSeconds)), delegate(string s)
        {
            TimeSpan t;
            if (s.Trim() == "0") Settings.SetNum("warn", 0);
            else if (Durations.TryParse(s, out t) && t.TotalDays <= 1) Settings.SetNum("warn", t.TotalSeconds);
            return WarnSeconds == 0 ? "0" : Durations.Short(TimeSpan.FromSeconds(WarnSeconds));
        }));
        Note("Such as 30s, 2m or 1h. Use 0 for no warning.");
        Head("How to tell me");
        Toggle("notify.window", "Bring the timer to the front", true, null);
        Toggle("notify.balloon", "Windows notification", false, null);
        Toggle("notify.flash", "Flash the taskbar button", false, null);
        Toggle("notify.glow", "Glow around the edge of the screen", false, null);
        PressRow("Try it", delegate
        {
            Announce("This is how a warning looks");
            PlaySound();
            System.Windows.Threading.DispatcherTimer end = new System.Windows.Threading.DispatcherTimer();
            end.Interval = TimeSpan.FromSeconds(3);
            end.Tick += delegate { end.Stop(); if (!warned && !alerting) { CloseGlow(); Window.Topmost = Settings.GetBool("topmost", false); } };
            end.Start();
        });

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
    }

    void HotkeysTab()
    {
        Head("Hotkeys that work everywhere");
        for (int i = 0; i < HotKeys.Ids.Length; i++)
        {
            int index = i;
            Button b = new Button();
            b.Content = hotkeys.Failed[i] ? HotKeys.Pretty(hotkeys.Get(i)) + " (in use)" : HotKeys.Pretty(hotkeys.Get(i));
            b.Width = 170;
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
        Note("Space pauses, Enter starts from the time boxes, Esc hides the window, and the mouse wheel over the timepiece changes the time.");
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
        SliderRow("Transparency", "glass", 0, 0.65, 0.12, delegate(double v) { Find<UIElement>("Backdrop").Opacity = 1 - v; });
        Toggle("topmost", "Always on top", false, delegate { Window.Topmost = warned || Settings.GetBool("topmost", false); });
        Label("Animation");
        Choices("smooth", new[] { "Barely moves", "Balanced", "Smoothest" }, 1, SyncSpeed);
        Note("Balanced is easy on the battery. Nothing is drawn while the timer is hidden.");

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
        Head("Start over");
        PressRow("Reset all settings", delegate
        {
            if (Test || !Ask("Reset every setting, including themes, times and hotkeys? This cancels any countdown.")) return;
            Timer.Stop();
            Program.Relaunch = Installer.CurrentExe;
            Exit();
            Settings.Clear();
        });
    }

    void AboutTab()
    {
        Image logo = new Image();
        logo.Source = Picture(IconArt.PiecePng(104, 130, theme, 0.4, true));
        logo.Width = 104;
        logo.Height = 130;
        page.Children.Add(logo);
        Centered(Installer.AppName, 19, Brushes.White);
        Centered("Version " + Version, 12.5, (Brush)Window.FindResource("Soft"));
        Head("Credits");
        Label("Idea and direction: Benjavalanche");
        Label("Design and code: Claude Opus 5.6, by Anthropic");
        Note("Made together in December 2026. The living ship is a fond nod to Moya from Farscape, and the bone theme to eXistenZ.");

        Head("Your timers");
        double count = Settings.GetNum("stats.count", 0), minutes = Settings.GetNum("stats.minutes", 0);
        Label(count == 0 ? "No finished countdowns yet." : string.Format("{0:0} finished, {1} counted down in total.", count, Durations.Short(TimeSpan.FromMinutes(Math.Min(minutes, 5e8)))));
        List<string> lines = History.Read();
        for (int i = 0; i < Math.Min(8, lines.Count); i++)
        {
            string[] f = lines[i].Split('|');
            if (f.Length == 3) Small(f[0] + "   " + f[1] + "   " + f[2]);
        }
        if (lines.Count > 0) PressRow("Clear history", delegate { History.Clear(); Settings.SetNum("stats.count", 0); Settings.SetNum("stats.minutes", 0); Settings.Save(); ShowTab(7); });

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

    TextBlock Say(string text, double size, Brush color, Thickness margin)
    {
        TextBlock t = new TextBlock();
        t.Text = text;
        t.FontSize = size;
        t.Foreground = color;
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

    void Label(string text) { Say(text, 13, Brushes.White, new Thickness(0, 4, 0, 2)); }
    void Note(string text) { Say(text, 12, (Brush)Window.FindResource("Soft"), new Thickness(0, 1, 0, 6)); }
    void Small(string text) { Say(text, 12, (Brush)Window.FindResource("Soft"), new Thickness(0, 1, 0, 3)); }
    void Centered(string text, double size, Brush color) { Say(text, size, color, new Thickness(0, 2, 0, 0)).TextAlignment = TextAlignment.Center; }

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
        s.Width = 210;
        s.ValueChanged += delegate { Settings.SetNum(key, s.Value); if (live != null) live(s.Value); };
        s.LostMouseCapture += delegate { Settings.Save(); };
        s.LostKeyboardFocus += delegate { Settings.Save(); };
        Parts[key] = s;
        LabelRow(text, s);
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
