// What happened after the timer put the PC to sleep: when it slept, when it woke and what woke it.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Xml;
using Forms = System.Windows.Forms;

public class Nap
{
    public DateTime Slept, Woke; // UTC
    public string By = "";       // what woke it, if Windows knows
}

public static class Night
{
    // Windows writes each sleep to its System log. Returns null if that can't be read.
    public static List<Nap> Read(DateTime sinceUtc)
    {
        List<Nap> naps = new List<Nap>(), light = new List<Nap>();
        string query = "*[System[(Provider[@Name='Microsoft-Windows-Power-Troubleshooter'] and EventID=1 or Provider[@Name='Microsoft-Windows-Kernel-Power'] and (EventID=506 or EventID=507))" +
            " and TimeCreated[@SystemTime>='" + sinceUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) + "']]]";
        try
        {
            using (EventLogReader log = new EventLogReader(new EventLogQuery("System", PathType.LogName, query)))
                for (EventRecord e; (e = log.ReadEvent()) != null; )
                    using (e)
                    {
                        if (e.Id == 1) { Nap n = Parse(e.ToXml()); if (n != null && n.Slept >= sinceUtc) naps.Add(n); }
                        else if (!e.TimeCreated.HasValue) { }
                        else if (e.Id == 506) // PCs with Modern Standby note going in and out separately
                        {
                            Nap n = new Nap();
                            n.Slept = e.TimeCreated.Value.ToUniversalTime();
                            light.Add(n);
                        }
                        else if (light.Count > 0 && light[light.Count - 1].Woke == DateTime.MinValue) light[light.Count - 1].Woke = e.TimeCreated.Value.ToUniversalTime();
                    }
        }
        catch (EventLogException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        light.RemoveAll(delegate(Nap n) { return n.Woke == DateTime.MinValue; });
        return naps.Count > 0 ? naps : light;
    }

    public static Nap Parse(string xml)
    {
        XmlDocument d = new XmlDocument();
        d.LoadXml(xml);
        Dictionary<string, string> v = new Dictionary<string, string>();
        foreach (XmlNode n in d.GetElementsByTagName("Data")) if (n.Attributes["Name"] != null) v[n.Attributes["Name"].Value] = n.InnerText.Trim();
        Nap nap = new Nap();
        string slept, woke, type, device, task;
        const DateTimeStyles utc = DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal;
        if (!v.TryGetValue("SleepTime", out slept) || !DateTime.TryParse(slept, CultureInfo.InvariantCulture, utc, out nap.Slept)) return null;
        if (!v.TryGetValue("WakeTime", out woke) || !DateTime.TryParse(woke, CultureInfo.InvariantCulture, utc, out nap.Woke)) return null;
        v.TryGetValue("WakeSourceType", out type);
        v.TryGetValue("WakeSourceText", out device);
        v.TryGetValue("WakeTimerContext", out task);
        if (type == "1") nap.By = "the power button";
        else if (type == "5") nap.By = string.IsNullOrEmpty(device) ? "a connected device" : "a connected device (" + device + ")";
        else if (type == "6") nap.By = (task ?? "").Contains("UpdateOrchestrator") ? "Windows Update" : "a scheduled task";
        return nap;
    }

    // The first line is the headline. naps is in order and may be empty.
    public static string[] Report(DateTime firedUtc, bool hibernate, string waited, List<Nap> naps, DateTime backUtc)
    {
        List<string> lines = new List<string>();
        string did = hibernate ? "Hibernated" : "Slept";
        Func<DateTime, string> at = delegate(DateTime t)
        {
            DateTime local = t.ToLocalTime();
            return ((backUtc - firedUtc).TotalHours > 22 ? local.ToString("ddd ") : "") + local.ToShortTimeString();
        };
        if (naps.Count == 0)
        {
            lines.Add("The PC stayed awake");
            lines.Add("It was told to " + (hibernate ? "hibernate" : "sleep") + " at " + at(firedUtc) + ", but Windows has no record that it did.");
            if (waited != "") lines.Add(waited + ".");
            return lines.ToArray();
        }
        Nap last = naps[naps.Count - 1];
        lines.Add(naps.Count == 1 ? did + " from " + at(last.Slept) + " to " + at(last.Woke) : did + " at " + at(naps[0].Slept) + ", woke " + naps.Count + " times");
        if (waited != "") lines.Add(waited + ".");
        if (naps.Count == 1) { if (last.By != "") lines.Add("Woken by " + last.By + "."); }
        else
            for (int i = Math.Max(0, naps.Count - 4); i < naps.Count; i++) // the latest few are enough
                lines.Add("Woke at " + at(naps[i].Woke) + (naps[i].By == "" ? "." : ", by " + naps[i].By + "."));
        if ((backUtc - last.Woke).TotalMinutes >= 10) lines.Add("Then stayed on until you were back at " + at(backUtc) + ".");
        return lines.ToArray();
    }

    // True while the lock or sign-in screen is up.
    public static bool Locked()
    {
        IntPtr info;
        int size;
        if (!WTSQuerySessionInformation(IntPtr.Zero, -1, 25, out info, out size)) return false; // WTSSessionInfoEx, this session
        try { return size >= 20 && Marshal.ReadInt32(info, 16) == 0; }
        finally { WTSFreeMemory(info); }
    }

    [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "WTSQuerySessionInformationW")]
    static extern bool WTSQuerySessionInformation(IntPtr server, int session, int kind, out IntPtr info, out int size);
    [DllImport("wtsapi32.dll")] static extern void WTSFreeMemory(IntPtr p);
}

public partial class TimerApp
{
    public Func<DateTime, List<Nap>> ReadNaps = Night.Read;
    public Func<bool> Locked = Night.Locked;
    public string LastReport; // used by tests
    readonly List<string> waits = new List<string>(); // everything this countdown has waited for
    DateTime sentToSleep, reportAfter; // MinValue when there's nothing to report
    string sleptAfter;
    bool hibernated;
    Nap measured; // our own reading, for when Windows' log has nothing

    // "Waited 40m for streaming to stop", or "".
    string WaitSummary(DateTime now, bool gaveUp)
    {
        if (waits.Count == 0 || waitingSince == DateTime.MinValue) return "";
        return "Waited " + Durations.Short(Whole(now - waitingSince)) + " for " + string.Join(", then for ", waits.ToArray()) + (gaveUp ? ", then went ahead at your time limit" : "");
    }

    public void ExpectSleep(DateTime at, bool hibernate, string waited)
    {
        sentToSleep = at;
        reportAfter = at.AddMinutes(2); // time enough to have gone to sleep
        hibernated = hibernate;
        sleptAfter = waited;
        measured = null;
    }

    // The clock jumped, so the PC has just been asleep.
    void Woke(DateTime from, DateTime now)
    {
        if (sentToSleep == DateTime.MinValue) return;
        if (measured == null) { measured = new Nap(); measured.Slept = from; }
        measured.Woke = now;
        reportAfter = now.AddSeconds(10); // Windows writes its log a moment after waking
    }

    void CheckNight(DateTime now)
    {
        if (sentToSleep == DateTime.MinValue || now < reportAfter || IdleSeconds() > 30 || Locked()) return; // wait for someone to see it
        DateTime since = sentToSleep;
        Nap own = measured;
        bool deep = hibernated;
        string waited = sleptAfter;
        sentToSleep = DateTime.MinValue;
        ThreadPool.QueueUserWorkItem(delegate // reading the log can take a moment
        {
            List<Nap> naps = null;
            try { naps = ReadNaps(since.AddSeconds(-2)); } catch (Exception) { }
            if (own != null && (naps == null || naps.Count == 0)) { naps = new List<Nap>(); naps.Add(own); }
            if (naps == null) return; // nothing known, so nothing to say
            Window.Dispatcher.BeginInvoke(new System.Action(delegate { if (!exiting) TellNight(Night.Report(since, deep, waited, naps, now)); }));
        });
    }

    void TellNight(string[] lines)
    {
        LastReport = string.Join("|", lines);
        Settings.Set("night.report", LastReport);
        Settings.Save();
        if (!Timer.Active && !alerting) { message = lines[0] + (lines.Length > 1 ? "\n" + lines[1] : ""); UpdateView(); }
        if (!Settings.GetBool("notify.night", true)) return;
        StringBuilder rest = new StringBuilder();
        for (int i = 1; i < lines.Length; i++) rest.AppendLine(lines[i]);
        string text = rest.Length == 0 ? "Welcome back." : rest.ToString().Trim();
        Tray.ShowBalloonTip(8000, lines[0], text.Length > 250 ? text.Substring(0, 250) : text, Forms.ToolTipIcon.None);
    }
}
