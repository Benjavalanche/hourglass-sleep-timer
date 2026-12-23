// Countdown logic, saved settings and Windows power calls. No UI in this file.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

public class Countdown
{
    public Func<DateTime> Now = delegate { return DateTime.UtcNow; };
    public bool Active { get; private set; }
    public bool Paused { get; private set; }
    public TimeSpan Total { get; private set; }
    DateTime deadline;
    TimeSpan held;

    public TimeSpan Remaining
    {
        get
        {
            if (!Active) return TimeSpan.Zero;
            TimeSpan left = Paused ? held : deadline - Now();
            return left > TimeSpan.Zero ? left : TimeSpan.Zero;
        }
    }

    public DateTime DeadlineUtc { get { return Paused ? Now() + held : deadline; } }

    // 0 = just started, 1 = finished.
    public double Progress
    {
        get
        {
            if (!Active || Total <= TimeSpan.Zero) return 1;
            return Math.Max(0, Math.Min(1, 1 - Remaining.TotalSeconds / Total.TotalSeconds));
        }
    }

    public void Start(TimeSpan length) { Restore(Now() + length, length, false, length); }

    public void Restore(DateTime deadlineUtc, TimeSpan total, bool paused, TimeSpan heldTime)
    {
        deadline = deadlineUtc;
        Total = total;
        Paused = paused;
        held = heldTime;
        Active = true;
    }

    public void TogglePause()
    {
        if (!Active) return;
        if (Paused) deadline = Now() + held;
        else held = Remaining;
        Paused = !Paused;
    }

    // Subtracting never goes below the floor, so it can't trigger the action by surprise.
    public void Adjust(TimeSpan change, TimeSpan floor)
    {
        if (!Active) return;
        TimeSpan old = Remaining;
        TimeSpan left = old + change;
        if (change < TimeSpan.Zero && left < floor) left = old < floor ? old : floor;
        if (left > old) Total += left - old;
        if (Paused) held = left;
        else if (left != old) deadline = Now() + left;
    }

    public void Stop() { Active = false; Paused = false; }

    // The next time the clock shows hour:minute.
    public static DateTime NextLocal(DateTime localNow, int hour, int minute)
    {
        DateTime t = localNow.Date.AddHours(hour).AddMinutes(minute);
        return t > localNow ? t : t.AddDays(1);
    }

    public static string Format(TimeSpan t)
    {
        int s = Math.Max(0, (int)Math.Ceiling(t.TotalSeconds));
        string clock = string.Format("{0}:{1:00}:{2:00}", s / 3600 % 24, s / 60 % 60, s % 60);
        return s >= 86400 ? s / 86400 + "d " + clock : clock;
    }
}

public class Settings
{
    public static string Folder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HourglassSleepTimer");
    public static string FilePath { get { return Path.Combine(Folder, "settings.txt"); } }

    readonly Dictionary<string, string> values = new Dictionary<string, string>();
    public bool Persist = true;
    public Dictionary<string, string> All { get { return values; } }

    public static Settings Load(bool persist)
    {
        Settings s = new Settings();
        s.Persist = persist;
        if (!persist) return s;
        try
        {
            foreach (string line in File.ReadAllLines(FilePath))
            {
                int eq = line.IndexOf('=');
                if (eq > 0) s.values[line.Substring(0, eq)] = line.Substring(eq + 1);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return s;
    }

    public void Save()
    {
        if (!Persist) return;
        try
        {
            Directory.CreateDirectory(Folder);
            List<string> lines = new List<string>();
            foreach (KeyValuePair<string, string> kv in values) lines.Add(kv.Key + "=" + kv.Value);
            // Written beside the old file and swapped in, so losing power mid-save can't lose the settings.
            string fresh = FilePath + ".new";
            File.WriteAllLines(fresh, lines.ToArray());
            if (File.Exists(FilePath)) File.Replace(fresh, FilePath, null); else File.Move(fresh, FilePath);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public string Get(string key, string fallback)
    {
        string v;
        return values.TryGetValue(key, out v) ? v : fallback;
    }

    public void Remove(string key) { values.Remove(key); }
    public void Clear() { values.Clear(); Save(); }
    public void Set(string key, string value) { values[key] = value; }
    public bool GetBool(string key, bool fallback) { return Get(key, fallback ? "1" : "0") == "1"; }
    public void SetBool(string key, bool value) { Set(key, value ? "1" : "0"); }

    public double GetNum(string key, double fallback)
    {
        double d;
        bool ok = double.TryParse(Get(key, ""), NumberStyles.Float, CultureInfo.InvariantCulture, out d);
        return ok && !double.IsNaN(d) && !double.IsInfinity(d) ? d : fallback;
    }

    public void SetNum(string key, double value) { Set(key, value.ToString("R", CultureInfo.InvariantCulture)); }

    public int GetInt(string key, int fallback, int min, int max)
    {
        return (int)Math.Max(min, Math.Min(max, GetNum(key, fallback)));
    }

    public void SaveCountdown(Countdown c)
    {
        SetBool("timer.active", c.Active);
        if (c.Active)
        {
            Set("timer.deadline", c.DeadlineUtc.Ticks.ToString(CultureInfo.InvariantCulture));
            Set("timer.total", c.Total.Ticks.ToString(CultureInfo.InvariantCulture));
            Set("timer.held", c.Remaining.Ticks.ToString(CultureInfo.InvariantCulture));
            SetBool("timer.paused", c.Paused);
        }
        Save();
    }

    // Picks up a countdown that was running when the app last closed, if it hasn't expired.
    public bool RestoreCountdown(Countdown c)
    {
        long deadline, total, held;
        if (!GetBool("timer.active", false)) return false;
        if (!long.TryParse(Get("timer.deadline", ""), out deadline) || deadline <= 0 || deadline > DateTime.MaxValue.Ticks) return false;
        if (!long.TryParse(Get("timer.total", ""), out total) || total <= 0) return false;
        if (!long.TryParse(Get("timer.held", ""), out held) || held <= 0) return false;
        bool paused = GetBool("timer.paused", false);
        DateTime d = new DateTime(deadline, DateTimeKind.Utc);
        if (!paused && d <= c.Now()) return false;
        c.Restore(d, TimeSpan.FromTicks(total), paused, TimeSpan.FromTicks(held));
        return true;
    }
}

public static class Power
{
    public static readonly string[] Names = { "Sleep", "Hibernate", "Shut down", "Restart", "Lock", "Screen off", "Just alert", "Open a file" };
    public static readonly string[] Verbs = { "Sleeps", "Hibernates", "Shuts down", "Restarts", "Locks", "Turns the screen off", "Alerts you", "Opens your file" };

    // Returns null on success, otherwise a message.
    public const int Alert = 6, OpenFile = 7;

    public static string Run(int action, IntPtr window, string file)
    {
        try
        {
            switch (action)
            {
                case 0: return Check(SetSuspendState(false, false, false));
                case 1: return Check(SetSuspendState(true, false, false));
                // No /f: apps with unsaved work can still stop a shutdown or restart.
                case 2: return Shutdown("/s /t 0");
                case 3: return Shutdown("/r /t 0");
                case 4: return Check(LockWorkStation());
                case Alert: return null;
                case OpenFile:
                    ProcessStartInfo open = new ProcessStartInfo(file);
                    open.UseShellExecute = true;
                    using (Process.Start(open)) { }
                    return null;
                default:
                    PostMessage(window, 0x0112, (IntPtr)0xF170, (IntPtr)2); // SC_MONITORPOWER, off
                    return null;
            }
        }
        catch (Exception ex) { return ex.Message; }
    }

    static string Check(bool ok)
    {
        return ok ? null : "Windows refused (error " + Marshal.GetLastWin32Error() + ")";
    }

    static string Shutdown(string args)
    {
        ProcessStartInfo p = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "shutdown.exe"), args);
        p.UseShellExecute = false;
        p.CreateNoWindow = true;
        Process.Start(p).Dispose();
        return null;
    }

    public static void KeepAwake(bool on)
    {
        SetThreadExecutionState(on ? 0x80000001u : 0x80000000u); // CONTINUOUS | SYSTEM_REQUIRED
    }

    public static double IdleSeconds()
    {
        LASTINPUTINFO i = new LASTINPUTINFO();
        i.cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO));
        if (!GetLastInputInfo(ref i)) return double.MaxValue;
        return unchecked((uint)Environment.TickCount - i.dwTime) / 1000.0;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

    [DllImport("powrprof.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.U1)]
    static extern bool SetSuspendState([MarshalAs(UnmanagedType.U1)] bool hibernate,
        [MarshalAs(UnmanagedType.U1)] bool force, [MarshalAs(UnmanagedType.U1)] bool disableWakeEvents);
    [DllImport("user32.dll", SetLastError = true)] static extern bool LockWorkStation();
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
    [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);
}
