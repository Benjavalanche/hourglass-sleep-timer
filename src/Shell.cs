// Everything outside the main window: notification area, mini timer, docking, edge bar and screen glow.
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Forms = System.Windows.Forms;

public partial class TimerApp
{
    const double MainPad = 12, MiniPad = -6; // the main window's shadow may hang over the edge
    public Window Mini;
    public Forms.NotifyIcon Tray;
    Timepiece miniGlass;
    TextBlock miniTime;
    Window bar, glowWindow;
    ScaleTransform barScale;
    string trayKey;
    IntPtr trayHandle;
    Forms.ToolStripMenuItem startMenu, pauseItem, cancelItem, addItem, removeItem, miniItem, autoItem;
    readonly List<Forms.ToolStripMenuItem> actionItems = new List<Forms.ToolStripMenuItem>();

    // ---------- Showing and hiding ----------

    public void ShowWindow()
    {
        Window.Show();
        if (Window.WindowState == WindowState.Minimized) Window.WindowState = WindowState.Normal;
        if (!placed && Window.WindowState == WindowState.Normal) // the screen may be smaller than last time
        {
            placed = true;
            RECT r;
            System.Drawing.Rectangle area;
            Measure(Window, MainPad, out r, out area);
            double tallest = area.Height / Scale(source.Handle) + 24;
            if (Window.Height > tallest) Window.Height = tallest;
            KeepOnScreen(Window, MainPad);
        }
        Window.Activate();
    }
    bool placed;

    void CloseClicked()
    {
        if (!Settings.GetBool("close.exit", false) || Timer.Active || alerting) { HideToTray(); return; }
        Window.Dispatcher.BeginInvoke(new System.Action(Exit)); // not while the window is still handling the click
    }

    void ToggleWindow() { if (MainShown) Window.Hide(); else ShowWindow(); }

    void HideToTray()
    {
        ShowSettings(false);
        Window.Hide();
        if (Settings.GetBool("tray.tip", false)) return;
        Settings.SetBool("tray.tip", true);
        Settings.Save();
        Tray.ShowBalloonTip(5000, "Still running here", "Click the icon to bring the window back. Right-click it to exit.", Forms.ToolTipIcon.None);
    }

    static bool OnScreen(double left, double top)
    {
        return left > SystemParameters.VirtualScreenLeft - 200 && top > SystemParameters.VirtualScreenTop - 20 &&
            left < SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 100 &&
            top < SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 100;
    }

    // ---------- Docking ----------

    // cell: 0 to 8, left to right then top to bottom, like a phone keypad.
    public void DockTo(Window w, string prefix, int cell, double pad)
    {
        Settings.SetNum(prefix + "dock", cell);
        if (cell >= 0 && w != null && w.IsVisible)
        {
            RECT r;
            System.Drawing.Rectangle area;
            int inset = Measure(w, pad, out r, out area), width = r.Right - r.Left, height = r.Bottom - r.Top, col = cell % 3, row = cell / 3;
            int x = col == 0 ? area.Left - inset : col == 1 ? (area.Left + area.Right - width) / 2 : area.Right - width + inset;
            int y = row == 0 ? area.Top - inset : row == 1 ? (area.Top + area.Bottom - height) / 2 : area.Bottom - height + inset;
            Move(w, x, y);
            SavePlace(w, prefix);
        }
        Settings.Save();
    }

    static int Measure(Window w, double pad, out RECT r, out System.Drawing.Rectangle area)
    {
        IntPtr h = new WindowInteropHelper(w).Handle;
        GetWindowRect(h, out r);
        area = Forms.Screen.FromHandle(h).WorkingArea;
        return (int)Math.Round(pad * Scale(h));
    }

    static double Scale(IntPtr h) { return Math.Max(96, GetDpiForWindow(h)) / 96.0; }
    static void Move(Window w, int x, int y) { SetWindowPos(new WindowInteropHelper(w).Handle, IntPtr.Zero, x, y, 0, 0, 0x15); }

    // Dragging near an edge pulls the window onto it.
    void Drag(Window w, string prefix, double pad)
    {
        double left = w.Left, top = w.Top;
        w.DragMove();
        if (w.Left == left && w.Top == top) return;
        Settings.SetNum(prefix + "dock", -1);
        if (Settings.GetBool("snap", true)) Snap(w, pad);
        SavePlace(w, prefix);
        Settings.Save();
    }

    public void Snap(Window w, double pad)
    {
        RECT r;
        System.Drawing.Rectangle area;
        int inset = Measure(w, pad, out r, out area), near = (int)(28 * Scale(new WindowInteropHelper(w).Handle)), x = r.Left, y = r.Top;
        if (Math.Abs(r.Left + inset - area.Left) < near) x = area.Left - inset;
        else if (Math.Abs(r.Right - inset - area.Right) < near) x = area.Right - (r.Right - r.Left) + inset;
        if (Math.Abs(r.Top + inset - area.Top) < near) y = area.Top - inset;
        else if (Math.Abs(r.Bottom - inset - area.Bottom) < near) y = area.Bottom - (r.Bottom - r.Top) + inset;
        if (x != r.Left || y != r.Top) Move(w, x, y);
    }

    void SavePlace(Window w, string prefix)
    {
        Settings.SetNum(prefix + "left", w.Left);
        Settings.SetNum(prefix + "top", w.Top);
    }

    void Redock()
    {
        if (exiting) return;
        int main = Settings.GetInt("dock", -1, -1, 8), mini = Settings.GetInt("mini.dock", -1, -1, 8);
        if (main >= 0) DockTo(Window, "", main, MainPad);
        if (mini >= 0) DockTo(Mini, "mini.", mini, MiniPad);
        PlaceBar();
    }

    // ---------- Mini timer (created only when used) ----------

    bool MiniShown { get { return Mini != null && Mini.IsVisible; } }

    public void SetMini(bool on)
    {
        if (on)
        {
            if (Mini == null) BuildMini();
            Mini.Show();
            int dock = Settings.GetInt("mini.dock", -1, -1, 8);
            if (dock >= 0) DockTo(Mini, "mini.", dock, MiniPad); else KeepOnScreen(Mini, MiniPad);
        }
        else if (Mini != null)
        {
            Window old = Mini;
            Mini = null;
            miniGlass = null;
            miniTime = null;
            old.Close();
        }
        Settings.SetBool("mini", on);
        viewKey = null;
        Changed();
        SyncSpeed();
    }

    void BuildMini()
    {
        Mini = new Window();
        Mini.Title = "Mini timer";
        Mini.WindowStyle = WindowStyle.None;
        Mini.AllowsTransparency = true;
        Mini.Background = Brushes.Transparent;
        Mini.ShowInTaskbar = false;
        Mini.ShowActivated = false;
        Mini.Topmost = true;
        Mini.ResizeMode = ResizeMode.NoResize;
        Mini.ToolTip = "Double-click to open, right-click for options, scroll to change the time, Ctrl and scroll to resize";
        Mini.Resources.MergedDictionaries.Add(Window.Resources);
        SizeMini();
        double left = Settings.GetNum("mini.left", double.NaN), top = Settings.GetNum("mini.top", double.NaN);
        if (!OnScreen(left, top))
        {
            left = SystemParameters.WorkArea.Right - Mini.Width - 16;
            top = SystemParameters.WorkArea.Bottom - Mini.Height - 16;
        }
        Mini.Left = left;
        Mini.Top = top;

        miniTime = new TextBlock();
        miniTime.FontSize = 17;
        Border tag = new Border();
        tag.BorderThickness = new Thickness(1);
        tag.Padding = new Thickness(9, 1, 9, 3);
        tag.HorizontalAlignment = HorizontalAlignment.Center;
        tag.Child = miniTime;
        miniGlass = new Timepiece();
        miniGlass.Width = 130;
        miniGlass.Height = 160;
        StackPanel p = new StackPanel();
        p.Children.Add(miniGlass);
        p.Children.Add(tag);
        Viewbox v = new Viewbox();
        v.Child = p;
        Mini.Content = v;
        ThemeOverlays();

        Mini.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
        {
            if (alerting) { StopAlert(); UpdateView(); return; }
            if (e.ClickCount == 2) { ShowWindow(); return; }
            if (Mini != null) Drag(Mini, "mini.", MiniPad);
        };
        Mini.MouseRightButtonUp += delegate { Tray.ContextMenuStrip.Show(Forms.Cursor.Position); };
        Mini.MouseWheel += delegate(object s, MouseWheelEventArgs e) 
        {
            if (Keyboard.Modifiers != ModifierKeys.Control) { Adjust(e.Delta > 0 ? SmallStep : -SmallStep); return; }
            double size = Math.Max(0.6, Math.Min(2.5, Settings.GetNum("mini.size", 1) + (e.Delta > 0 ? 0.1 : -0.1)));
            Settings.SetNum("mini.size", size);
            FrameworkElement slider;
            if (Parts.TryGetValue("mini.size", out slider)) ((Slider)slider).Value = size;
            SizeMini();
            Settings.Save();
        };
    }

    // Grows away from the nearest screen edges, so it never runs off the screen.
    void SizeMini()
    {
        if (Mini == null) return;
        double k = Math.Max(0.6, Math.Min(2.5, Settings.GetNum("mini.size", 1)));
        Mini.Opacity = 1 - Math.Max(0, Math.Min(0.8, Settings.GetNum("mini.glass", 0)));
        if (!Mini.IsVisible) { Mini.Width = 130 * k; Mini.Height = 190 * k; return; }
        RECT old, now;
        System.Drawing.Rectangle area;
        Measure(Mini, MiniPad, out old, out area);
        Mini.Width = 130 * k;
        Mini.Height = 190 * k;
        Mini.UpdateLayout();
        GetWindowRect(new WindowInteropHelper(Mini).Handle, out now);
        if (now.Right - now.Left == old.Right - old.Left && now.Bottom - now.Top == old.Bottom - old.Top) return;
        int dock = Settings.GetInt("mini.dock", -1, -1, 8);
        if (dock >= 0) { DockTo(Mini, "mini.", dock, MiniPad); return; }
        bool right = old.Left + old.Right > area.Left + area.Right, low = old.Top + old.Bottom > area.Top + area.Bottom;
        Move(Mini, right ? old.Right - (now.Right - now.Left) : old.Left, low ? old.Bottom - (now.Bottom - now.Top) : old.Top);
        KeepOnScreen(Mini, MiniPad);
        SavePlace(Mini, "mini.");
    }

    void ThemeOverlays()
    {
        if (miniTime != null)
        {
            miniGlass.Scene.Theme = piece;
            Border tag = (Border)miniTime.Parent;
            tag.Background = Art.Solid(Art.Alpha(theme.Bottom, 0.82));
            tag.BorderBrush = Art.Solid(theme.Frame);
            tag.CornerRadius = new CornerRadius(theme.Pill);
            miniTime.Foreground = Art.Solid(theme.Ink);
            miniTime.FontFamily = new FontFamily(theme.Font);
        }
        if (bar != null) ((Border)((Grid)bar.Content).Children[0]).Background = Art.Ramp(0, theme.Accent, theme.Accent2);
    }

    // ---------- Click-through overlays ----------

    static Window Overlay(UIElement content, System.Drawing.Rectangle px)
    {
        Window w = new Window();
        w.WindowStyle = WindowStyle.None;
        w.AllowsTransparency = true;
        w.Background = Brushes.Transparent;
        w.ShowInTaskbar = w.ShowActivated = false;
        w.Topmost = true;
        w.ResizeMode = ResizeMode.NoResize;
        w.IsHitTestVisible = false;
        w.WindowStartupLocation = WindowStartupLocation.Manual;
        w.Left = w.Top = 0;
        w.Width = w.Height = 1;
        w.Content = content;
        w.SourceInitialized += delegate
        {
            IntPtr h = new WindowInteropHelper(w).Handle;
            SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x080000A0); // transparent to clicks, not in Alt+Tab, never focused
        };
        w.Show();
        PlacePx(w, px);
        return w;
    }

    static void PlacePx(Window w, System.Drawing.Rectangle r)
    {
        SetWindowPos(new WindowInteropHelper(w).Handle, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, 0x14);
    }

    // Edge bar: 0 off, 1 top, 2 bottom, 3 left, 4 right.
    public void ApplyEdgeBar()
    {
        if (bar != null) { bar.Close(); bar = null; }
        if (Settings.GetInt("bar", 0, 0, 4) == 0) return;
        Grid g = new Grid();
        g.Background = Art.Solid(Color.FromArgb(70, 0, 0, 0));
        Border fill = new Border();
        barScale = new ScaleTransform(0, 1);
        fill.RenderTransform = barScale;
        g.Children.Add(fill);
        bar = Overlay(g, BarPlace());
        ThemeOverlays();
        UpdateBar();
    }

    System.Drawing.Rectangle BarPlace()
    {
        System.Drawing.Rectangle a = Forms.Screen.PrimaryScreen.WorkingArea;
        int thick = (int)Math.Round(5 * Scale(source.Handle)), edge = Settings.GetInt("bar", 0, 0, 4);
        if (edge == 1) return new System.Drawing.Rectangle(a.Left, a.Top, a.Width, thick);
        if (edge == 2) return new System.Drawing.Rectangle(a.Left, a.Bottom - thick, a.Width, thick);
        if (edge == 3) return new System.Drawing.Rectangle(a.Left, a.Top, thick, a.Height);
        return new System.Drawing.Rectangle(a.Right - thick, a.Top, thick, a.Height);
    }

    void PlaceBar() { if (bar != null) PlacePx(bar, BarPlace()); }

    void UpdateBar()
    {
        if (bar == null) return;
        bool wide = Settings.GetInt("bar", 0, 0, 4) <= 2;
        double share = Timer.Active ? 1 - Timer.Progress : 0;
        barScale.ScaleX = wide ? share : 1;
        barScale.ScaleY = wide ? 1 : share;
        bar.Visibility = Timer.Active ? Visibility.Visible : Visibility.Hidden;
    }

    void OpenGlow()
    {
        if (glowWindow != null) return;
        Color c = Art.Mix(theme.Accent, Color.FromRgb(255, 60, 40), 0.35);
        Grid g = new Grid();
        for (int side = 0; side < 4; side++)
        {
            Border b = new Border();
            bool flat = side < 2;
            if (flat) { b.Height = 90; b.VerticalAlignment = side == 0 ? VerticalAlignment.Top : VerticalAlignment.Bottom; }
            else { b.Width = 90; b.HorizontalAlignment = side == 2 ? HorizontalAlignment.Left : HorizontalAlignment.Right; }
            Color near = Art.Alpha(c, 0.75), far = Art.Alpha(c, 0);
            b.Background = Art.Ramp(flat ? 90 : 0, side % 2 == 0 ? near : far, side % 2 == 0 ? far : near);
            g.Children.Add(b);
        }
        glowWindow = Overlay(g, Forms.Screen.FromHandle(source.Handle).Bounds);
    }

    void CloseGlow()
    {
        if (glowWindow == null) return;
        glowWindow.Close();
        glowWindow = null;
    }

    // ---------- Banner ----------

    public Window Banner;
    System.Windows.Threading.DispatcherTimer bannerEnd;

    // A large message across the top of the main screen, so it's also seen on a screen the PC is streaming to.
    public void ShowBanner(string text)
    {
        CloseBanner();
        TextBlock big = new TextBlock();
        big.Text = text;
        big.FontSize = 30;
        big.Foreground = Art.Solid(theme.Ink);
        StackPanel words = new StackPanel();
        words.VerticalAlignment = VerticalAlignment.Center;
        words.Margin = new Thickness(14, 0, 22, 0);
        words.Children.Add(big);
        string note = Settings.Get("note", "");
        if (note != "" && note != text)
        {
            TextBlock small = new TextBlock();
            small.Text = note;
            small.FontSize = 17;
            small.Foreground = Art.Solid(Art.Alpha(theme.Ink, 0.8));
            words.Children.Add(small);
        }
        Image pic = new Image();
        pic.Source = Picture(IconArt.PiecePng(136, 170, piece, 0.6, false));
        pic.Width = 68;
        pic.Height = 85;
        DockPanel row = new DockPanel();
        row.Children.Add(pic);
        row.Children.Add(words);
        Border card = new Border();
        card.Background = Art.Ramp(70, theme.Top, theme.Bottom);
        card.BorderBrush = Art.Solid(theme.Frame);
        card.BorderThickness = new Thickness(Math.Max(1.5, theme.Edge));
        card.CornerRadius = new CornerRadius(Math.Min(24, theme.Corner));
        card.Padding = new Thickness(12, 4, 4, 4);
        card.Child = row;
        Viewbox fit = new Viewbox();
        fit.Child = card;
        System.Drawing.Rectangle s = Forms.Screen.PrimaryScreen.Bounds;
        int w = s.Width / 2, h = s.Height / 8;
        Banner = Overlay(fit, new System.Drawing.Rectangle(s.Left + (s.Width - w) / 2, s.Top + s.Height / 40, w, h));
        Banner.FontFamily = new FontFamily(theme.Font);
        if (bannerEnd == null)
        {
            bannerEnd = new System.Windows.Threading.DispatcherTimer();
            bannerEnd.Interval = TimeSpan.FromSeconds(9);
            bannerEnd.Tick += delegate { CloseBanner(); };
        }
        bannerEnd.Start();
    }

    void CloseBanner()
    {
        if (bannerEnd != null) bannerEnd.Stop();
        if (Banner == null) return;
        Banner.Close();
        Banner = null;
    }

    // ---------- Telling you time is nearly up ----------

    void Announce(string text)
    {
        string note = Settings.Get("note", "");
        if (Settings.GetBool("notify.window", true))
        {
            ShowWindow();
            Window.Topmost = true;
        }
        if (Settings.GetBool("notify.balloon", false)) Tray.ShowBalloonTip(8000, text, note == "" || note == text ? "Click the timer to add time or cancel." : note, Forms.ToolTipIcon.None);
        if (Settings.GetBool("notify.glow", false)) OpenGlow();
        if (Settings.GetBool("notify.banner", false)) ShowBanner(text);
        if (Settings.GetBool("notify.flash", false))
        {
            if (!Window.IsVisible) { Window.WindowState = WindowState.Minimized; Window.Show(); }
            FLASHWINFO f = new FLASHWINFO();
            f.cbSize = (uint)Marshal.SizeOf(typeof(FLASHWINFO));
            f.hwnd = source.Handle;
            f.dwFlags = 14; // taskbar button, until the window comes forward
            FlashWindowEx(ref f);
        }
    }

    // ---------- Notification area ----------

    void BuildTray()
    {
        Tray = new Forms.NotifyIcon();
        Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Open", null, delegate { ShowWindow(); }).Font = new System.Drawing.Font(menu.Font, System.Drawing.FontStyle.Bold);
        miniItem = Item(menu.Items, "Mini timer", delegate { SetMini(!MiniShown); });
        menu.Items.Add(new Forms.ToolStripSeparator());

        startMenu = Item(menu.Items, "Start", null);
        BuildStartMenu();
        pauseItem = Item(menu.Items, "Pause", delegate { TogglePause(); });
        addItem = Item(menu.Items, "Add", delegate { Adjust(BigStep); });
        removeItem = Item(menu.Items, "Remove", delegate { Adjust(-BigStep); });
        cancelItem = Item(menu.Items, "Cancel countdown", delegate { Cancel(); });
        menu.Items.Add(new Forms.ToolStripSeparator());

        Forms.ToolStripMenuItem when = Item(menu.Items, "When time runs out", null);
        for (int i = 0; i < Power.Names.Length; i++)
        {
            int index = i;
            actionItems.Add(Item(when.DropDownItems, Power.Names[i], delegate { SetAction(index); }));
        }
        autoItem = Item(menu.Items, "Start with Windows", delegate { SetAutoStart(!autoItem.Checked); });
        Item(menu.Items, "Settings", delegate { ShowWindow(); SlideSettings(true); });
        menu.Items.Add(new Forms.ToolStripSeparator());
        Item(menu.Items, "Exit", delegate
        {
            if (!Timer.Active || Ask("Exit and cancel the countdown?")) { Timer.Stop(); Settings.SaveCountdown(Timer); Exit(); }
        });
        menu.Opening += delegate
        {
            string big = Durations.Short(TimeSpan.FromMinutes(BigStep));
            addItem.Text = "Add " + big;
            removeItem.Text = "Remove " + big;
            pauseItem.Text = Timer.Paused ? "Resume" : "Pause";
            pauseItem.Enabled = addItem.Enabled = removeItem.Enabled = Timer.Active;
            cancelItem.Enabled = Timer.Active || alerting;
            cancelItem.Text = alerting ? "Dismiss alert" : "Cancel countdown";
            miniItem.Checked = MiniShown;
            autoItem.Checked = Installer.AutoStart;
            for (int i = 0; i < actionItems.Count; i++) actionItems[i].Checked = i == Action;
        };
        Tray.ContextMenuStrip = menu;
        Tray.BalloonTipClicked += delegate { ShowWindow(); };
        Tray.MouseClick += delegate(object s, Forms.MouseEventArgs e)
        {
            if (e.Button != Forms.MouseButtons.Left) return;
            if (alerting) { StopAlert(); UpdateView(); }
            ToggleWindow();
        };
    }

    void ThemeMenu()
    {
        if (Tray == null) return;
        Color back = Art.Mix(theme.Top, theme.Bottom, 0.5), pick = theme.Modern ? theme.Accent : ButtonShade(theme.Accent);
        MenuLook look = new MenuLook(back, theme.Ink, pick, Art.On(pick));
        Tray.ContextMenuStrip.Renderer = look;
        foreach (Forms.ToolStripItem i in Tray.ContextMenuStrip.Items)
            if (i is Forms.ToolStripMenuItem) ((Forms.ToolStripMenuItem)i).DropDown.Renderer = look;
    }

    void BuildStartMenu()
    {
        while (startMenu.DropDownItems.Count > 0) startMenu.DropDownItems[0].Dispose(); // also removes it
        foreach (TimeSpan preset in Presets())
        {
            TimeSpan t = preset;
            Item(startMenu.DropDownItems, Durations.Short(t), delegate { StartPreset(t); });
        }
    }

    static Forms.ToolStripMenuItem Item(Forms.ToolStripItemCollection to, string text, EventHandler click)
    {
        Forms.ToolStripMenuItem i = new Forms.ToolStripMenuItem(text, null, click);
        to.Add(i);
        return i;
    }

    void UpdateTray(string tip)
    {
        Tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        string label = Timer.Active ? IconArt.Label(Timer.Remaining) : "";
        string key = label + "|" + (int)(Timer.Progress * 16) + warned + Timer.Paused + Timer.Active;
        if (key == trayKey) return;
        trayKey = key;
        int size = Math.Max(16, Forms.SystemInformation.SmallIconSize.Width);
        byte[] png = Timer.Active ? IconArt.TimerPng(size, piece, label, Timer.Progress, warned, Timer.Paused) : IconArt.PiecePng(size, size, piece, 0.3, false);
        using (MemoryStream ms = new MemoryStream(png))
        using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(ms))
        {
            IntPtr handle = bmp.GetHicon();
            System.Drawing.Icon old = Tray.Icon;
            Tray.Icon = System.Drawing.Icon.FromHandle(handle);
            if (old != null) old.Dispose();
            if (trayHandle != IntPtr.Zero) DestroyIcon(trayHandle); // FromHandle doesn't own it, so free it here
            trayHandle = handle;
        }
        Tray.Visible = true;
    }

    void DisposeTray()
    {
        Tray.Visible = false;
        Tray.ContextMenuStrip.Dispose();
        Tray.Dispose();
        if (trayHandle != IntPtr.Zero) DestroyIcon(trayHandle);
        trayHandle = IntPtr.Zero;
    }

    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct FLASHWINFO { public uint cbSize; public IntPtr hwnd; public uint dwFlags, uCount, dwTimeout; }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int ht, uint flags);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int index, int value);
    [DllImport("user32.dll")] static extern bool FlashWindowEx(ref FLASHWINFO f);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
}
