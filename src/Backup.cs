// Returning to defaults, undoing that, and saving or loading every setting as a file.
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;

public partial class TimerApp
{
    // What each settings page is responsible for, in page order.
    static readonly string[][] pageKeys =
    {
        new[] { "theme", "piece", "syscolor" },
        new[] { "presets", "step.small", "step.big", "note", "idlewait", "idle.need", "idle.pads", "busywait", "upwait", "up.limit", "up.calm", "waitmax", "fade", "repeat", "keepawake", "open.file" },
        new[] { "bedtime", "bedtime.at", "bedtime.weekend", "bedtime.late", "bedtime.days", "bedtime.lead" },
        new[] { "warn", "notify.window", "notify.balloon", "notify.flash", "notify.banner", "notify.glow", "notify.night", "sound", "sound.kind", "sound.volume", "sound.file", "alert.length" },
        new[] { "key.show", "key.start", "key.pause", "key.add", "key.mini" },
        new[] { "glass", "topmost", "width", "height", "smooth", "motion", "close.exit", "snap", "dock", "mini", "mini.dock", "mini.size", "mini.glass", "bar" },
    };
    Dictionary<string, string> undo; // the page's settings from before it was reset
    int undoPage;

    void ResetRow(int index)
    {
        if (undo != null && undoPage == index)
        {
            Note("This page is back to its defaults.");
            PressRow("Undo", delegate
            {
                foreach (KeyValuePair<string, string> kv in undo) if (kv.Value == null) Settings.Remove(kv.Key); else Settings.Set(kv.Key, kv.Value);
                undo = null;
                ApplySettings();
                ShowTab(index);
            });
        }
        else PressRow("Return this page to defaults", delegate { ResetPage(index); });
    }

    public void ResetPage(int index)
    {
        Dictionary<string, string> before = new Dictionary<string, string>();
        foreach (string k in pageKeys[index]) { before[k] = Settings.Get(k, null); Settings.Remove(k); }
        if (Action == Power.OpenFile && index == 1) SetAction(0); // its file was just cleared
        ApplySettings();
        undo = before;
        undoPage = index;
        ShowTab(index);
        Find<ScrollViewer>("Scroller").ScrollToBottom(); // keeps Undo in view
    }

    // Puts every saved setting into effect.
    void ApplySettings()
    {
        Theme.MatchWindows(Settings.GetInt("syscolor", 0, 0, 2));
        ApplyTheme();
        BuildPresets();
        hotkeys.Register();
        Window.Topmost = warned || Settings.GetBool("topmost", false);
        if (!Settings.GetBool("fade", false)) Fader.Restore();
        double w = Settings.GetNum("width", 412), h = Settings.GetNum("height", 700);
        double plain = plainWidth > 0 ? plainWidth : Window.Width - (SettingsShown ? PaneWidth * zoom : 0);
        if (Window.WindowState == WindowState.Normal && (Math.Abs(w - plain) > 1 || Math.Abs(h - Window.Height) > 1)) SetSize(w, h);
        if (Settings.GetBool("mini", false) != MiniShown) SetMini(!MiniShown);
        SizeMini();
        ApplyEdgeBar();
        Redock();
        TimerChanged();
    }

    // Personal to this PC or this moment, so never copied from a file. open.file and sound.file could point at anything.
    static bool Portable(string key)
    {
        return !key.StartsWith("timer.") && !key.StartsWith("stats.") && key != "night.report" && Array.IndexOf(new[] { "volume.restore", "open.file", "sound.file", "left", "top", "mini.left", "mini.top", "bedtime.last", "tab" }, key) < 0;
    }

    public void ExportSettings(string path)
    {
        List<string> lines = new List<string>();
        lines.Add("Hourglass Sleep Timer settings");
        foreach (KeyValuePair<string, string> kv in Settings.All) if (Portable(kv.Key)) lines.Add(kv.Key + "=" + kv.Value);
        File.WriteAllLines(path, lines.ToArray());
    }

    // Returns false if the file isn't one of ours.
    public bool ImportSettings(string path)
    {
        if (new FileInfo(path).Length > 1000000) return false;
        string[] lines = File.ReadAllLines(path);
        if (lines.Length == 0 || lines[0] != "Hourglass Sleep Timer settings") return false;
        foreach (string k in new List<string>(Settings.All.Keys)) if (Portable(k)) Settings.Remove(k);
        foreach (string line in lines)
        {
            int eq = line.IndexOf('=');
            if (eq > 0 && Portable(line.Substring(0, eq))) Settings.Set(line.Substring(0, eq), line.Substring(eq + 1));
        }
        if (Action == Power.OpenFile && Settings.Get("open.file", "") == "") Settings.SetNum("action", 0);
        undo = null;
        ApplySettings();
        SetAction(Action);
        if (!AtClock) ShowSetup(Settings.GetInt("days", 0, 0, 3650), Settings.GetInt("hours", 8, 0, 999), Settings.GetInt("minutes", 0, 0, 999));
        return true;
    }

    void BackupRows()
    {
        Head("Backup");
        PressRow("Save settings to a file", delegate
        {
            Microsoft.Win32.SaveFileDialog d = new Microsoft.Win32.SaveFileDialog();
            d.FileName = "Sleep timer settings.txt";
            d.Filter = "Settings|*.txt";
            if (d.ShowDialog(Window) == true) TryFile(delegate { ExportSettings(d.FileName); });
        });
        PressRow("Load settings from a file", delegate
        {
            Microsoft.Win32.OpenFileDialog d = new Microsoft.Win32.OpenFileDialog();
            d.Filter = "Settings|*.txt";
            if (d.ShowDialog(Window) != true) return;
            bool ours = true;
            if (TryFile(delegate { ours = ImportSettings(d.FileName); }) && !ours) MessageBox.Show(Window, "That isn't a settings file from this app.", Installer.AppName);
            ShowTab(6);
        });
        Note("Handy for a new PC. Your own theme files, history and countdown aren't included.");
    }

    bool TryFile(System.Action act)
    {
        try { act(); return true; }
        catch (IOException ex) { MessageBox.Show(Window, "That didn't work: " + ex.Message, Installer.AppName); }
        catch (UnauthorizedAccessException ex) { MessageBox.Show(Window, "That didn't work: " + ex.Message, Installer.AppName); }
        return false;
    }
}
