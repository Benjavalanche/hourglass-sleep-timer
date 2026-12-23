// Durations, sounds, volume fade, activity meter, history and hotkeys.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Input;
using System.Windows.Media;

public static class Durations
{
    public static readonly TimeSpan Max = TimeSpan.FromDays(3650);

    // Accepts "90" (minutes), "1:30" (h:mm), "45s", "2h 15m", "3d", "1w 2d".
    public static bool TryParse(string text, out TimeSpan result)
    {
        result = TimeSpan.Zero;
        text = (text ?? "").Trim().ToLowerInvariant();
        double total = 0;
        Match clock = Regex.Match(text, @"^(\d{1,5}):(\d{2})$");
        if (clock.Success) total = double.Parse(clock.Groups[1].Value) * 3600 + double.Parse(clock.Groups[2].Value) * 60;
        else if (Regex.IsMatch(text, @"^\d{1,7}(\.\d+)?$")) total = Number(text) * 60;
        else
        {
            if (!Regex.IsMatch(text, @"^(\d{1,7}(\.\d+)?\s*(w|d|h|m|s)[a-z]*\s*)+$")) return false;
            foreach (Match m in Regex.Matches(text, @"(\d+(?:\.\d+)?)\s*([wdhms])"))
                total += Number(m.Groups[1].Value) * Unit(m.Groups[2].Value[0]);
        }
        if (total < 1 || total > Max.TotalSeconds) return false;
        result = TimeSpan.FromSeconds(Math.Round(total));
        return true;
    }

    static double Number(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }
    static int Unit(char c) { return c == 'w' ? 604800 : c == 'd' ? 86400 : c == 'h' ? 3600 : c == 'm' ? 60 : 1; }

    public static string Short(TimeSpan t)
    {
        StringBuilder b = new StringBuilder();
        if (t.Days > 0) b.Append(t.Days + "d ");
        if (t.Hours > 0) b.Append(t.Hours + "h ");
        if (t.Minutes > 0) b.Append(t.Minutes + "m ");
        if (t.Seconds > 0) b.Append(t.Seconds + "s ");
        return b.Length == 0 ? "0m" : b.ToString().TrimEnd();
    }

    public static List<TimeSpan> ParseList(string text)
    {
        List<TimeSpan> list = new List<TimeSpan>();
        foreach (string part in (text ?? "").Split(',', ';'))
        {
            TimeSpan t;
            if (TryParse(part, out t) && list.Count < 12) list.Add(t);
        }
        return list;
    }

    public static string Join(List<TimeSpan> list)
    {
        List<string> parts = new List<string>();
        foreach (TimeSpan t in list) parts.Add(Short(t));
        return string.Join(", ", parts.ToArray());
    }
}

// Every sound is generated when it's needed, so nothing sits in memory between uses.
public static class Sound
{
    public static readonly string[] Names = { "Match theme", "Glass bell", "Gong", "Church bell", "Alarm beeps", "Fuse and boom",
        "Space chord", "Metal drops", "Heartbeat", "PC speaker", "Windows sound", "My own file", "Silent", "Startup chime" };
    const int Rate = 22050;
    static System.Media.SoundPlayer player;
    static MediaPlayer file;

    public static void Play(int choice, int themeSound, double volume, string path)
    {
        Stop();
        if (choice == 0) choice = themeSound;
        if (choice == 12 || volume <= 0) return;
        if (choice == 10) { System.Media.SystemSounds.Exclamation.Play(); return; }
        if (choice == 11)
        {
            if (!File.Exists(path)) { System.Media.SystemSounds.Exclamation.Play(); return; }
            file = new MediaPlayer();
            file.Volume = volume;
            file.MediaEnded += delegate { Stop(); };
            file.Open(new Uri(path));
            file.Play();
            return;
        }
        player = new System.Media.SoundPlayer(new MemoryStream(Wave(choice, volume)));
        player.Play();
    }

    public static void Stop()
    {
        if (player != null) { player.Stop(); player.Dispose(); player = null; }
        if (file != null) { file.Close(); file = null; }
    }

    public static byte[] Wave(int kind, double volume)
    {
        double length = kind == 5 ? 2.6 : kind == 2 || kind == 3 ? 2.8 : 2.0;
        int n = (int)(Rate * length);
        double[] s = new double[n];
        Random random = new Random(7);
        double low = 0;
        for (int i = 0; i < n; i++)
        {
            double t = i / (double)Rate, v = 0;
            switch (kind)
            {
                case 1: v = Bell(t, 1318, 3) + 0.7 * Bell(t - 0.22, 1568, 3) + 0.7 * Bell(t - 0.44, 2093, 2.5); break;
                case 2: v = 1.2 * Bell(t, 98, 1.3) + 0.6 * Bell(t, 147.3, 1.6) + 0.3 * Bell(t, 233, 2.4); break;
                case 3: v = Bell(t, 392, 1.6) + 0.6 * Bell(t, 470, 2) + Bell(t - 1.2, 311, 1.8); break;
                case 4: v = t % 1.0 < 0.55 && t % 0.14 < 0.08 ? 0.55 * Math.Sign(Math.Sin(2 * Math.PI * 1000 * t)) : 0; break;
                case 5:
                    double noise = random.NextDouble() * 2 - 1;
                    low += (noise - low) * 0.05;
                    v = t < 1 ? noise * 0.12 * (0.4 + t) : (low * 6 + Math.Sin(2 * Math.PI * 48 * t)) * Math.Exp(-(t - 1) * 3.2);
                    break;
                case 6:
                    double swell = Math.Sin(Math.PI * t / length);
                    foreach (double f in new[] { 220.0, 277.2, 329.6, 440.0, 659.3 }) v += 0.28 * Math.Sin(2 * Math.PI * f * t + 2 * Math.Sin(5 * t)) * swell;
                    break;
                case 7:
                    for (int k = 0; k < 5; k++)
                    {
                        double u = t - k * 0.3;
                        if (u > 0) v += 0.8 * Math.Sin(2 * Math.PI * (500 + k * 90) * (u + 0.05 * Math.Exp(-u * 30)) * (1 + u * 0.5)) * Math.Exp(-u * 11);
                    }
                    break;
                case 8:
                    for (int k = 0; k < 2; k++)
                        v += Thump(t - k * 0.95) + 0.7 * Thump(t - k * 0.95 - 0.24);
                    v += 0.10 * Math.Sin(2 * Math.PI * (180 + 30 * Math.Sin(9 * t)) * t) * Math.Sin(Math.PI * t / length);
                    break;
                case 9: // two square-wave beeps, as if from inside the case
                    v = t < 0.22 || t > 0.32 && t < 0.54 || t > 0.64 && t < 1.05 ? 0.5 * Math.Sign(Math.Sin(2 * Math.PI * (t < 0.6 ? 880 : 1175) * t)) : 0;
                    break;
                default: // a warm chord that opens note by note
                    double[] notes = { 311.1, 466.2, 622.3, 784, 932.3 };
                    for (int k = 0; k < 5; k++)
                    {
                        double u = t - k * 0.16;
                        if (u > 0) v += 0.42 * (Math.Sin(2 * Math.PI * notes[k] * u) + 0.3 * Math.Sin(4 * Math.PI * notes[k] * u)) * Math.Exp(-u * 1.7) * Math.Min(1, u * 60);
                    }
                    break;
            }
            s[i] = v * Math.Min(1, (length - t) * 20);
        }
        MemoryStream ms = new MemoryStream(44 + n * 2);
        BinaryWriter w = new BinaryWriter(ms);
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * 2); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(n * 2);
        foreach (double v in s) w.Write((short)(Math.Max(-1, Math.Min(1, v * 0.5)) * volume * 32000));
        return ms.ToArray();
    }

    static double Bell(double t, double f, double decay)
    {
        if (t < 0) return 0;
        return (Math.Sin(2 * Math.PI * f * t) + 0.4 * Math.Sin(2 * Math.PI * f * 2.76 * t) * Math.Exp(-t * 4)) * Math.Exp(-t * decay) * Math.Min(1, t * 400);
    }

    static double Thump(double t)
    {
        return t < 0 ? 0 : 1.6 * Math.Sin(2 * Math.PI * (45 * t + 1.6 * (1 - Math.Exp(-t * 25)))) * Math.Exp(-t * 14);
    }
}

// Turns the PC volume down over the last minute and puts it back afterwards.
public class VolumeFader
{
    readonly Settings settings;
    public Func<float> Read = Master.Get;
    public Action<float> Write = Master.Set;
    public bool Active { get; private set; }
    float original;

    public VolumeFader(Settings s)
    {
        settings = s;
        // If the PC shut down or the app stopped mid-fade, recover the saved level.
        double saved = s.GetNum("volume.restore", -1);
        if (saved < 0) return;
        original = (float)Math.Min(1, saved);
        Active = true;
    }

    public void Fade(double share)
    {
        try
        {
            if (!Active)
            {
                original = Read();
                Active = true;
                settings.SetNum("volume.restore", original);
                settings.Save();
            }
            Write((float)(original * Math.Max(0, Math.Min(1, share))));
        }
        catch (Exception) { } // no audio device
    }

    public void Restore()
    {
        if (!Active) return;
        Active = false;
        try { Write(original); } catch (Exception) { }
        settings.SetNum("volume.restore", -1);
        settings.Save();
    }

    static class Master
    {
        public static float Get()
        {
            float v = 0;
            Use(delegate(IAudioEndpointVolume e) { Marshal.ThrowExceptionForHR(e.GetMasterVolumeLevelScalar(out v)); });
            return v;
        }

        public static void Set(float v)
        {
            Use(delegate(IAudioEndpointVolume e) { Guid none = Guid.Empty; Marshal.ThrowExceptionForHR(e.SetMasterVolumeLevelScalar(v, ref none)); });
        }

        static void Use(Action<IAudioEndpointVolume> act)
        {
            object enumerator = null, device = null, volume = null;
            try
            {
                enumerator = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")));
                IMMDevice d;
                Marshal.ThrowExceptionForHR(((IMMDeviceEnumerator)enumerator).GetDefaultAudioEndpoint(0, 1, out d));
                device = d;
                Guid id = typeof(IAudioEndpointVolume).GUID;
                Marshal.ThrowExceptionForHR(d.Activate(ref id, 23, IntPtr.Zero, out volume));
                act((IAudioEndpointVolume)volume);
            }
            finally
            {
                foreach (object o in new[] { volume, device, enumerator }) if (o != null) Marshal.ReleaseComObject(o);
            }
        }
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int mask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid id, int context, IntPtr parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IntPtr n);
        [PreserveSig] int UnregisterControlChangeNotify(IntPtr n);
        [PreserveSig] int GetChannelCount(out int count);
        [PreserveSig] int SetMasterVolumeLevel(float db, ref Guid context);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid context);
        [PreserveSig] int GetMasterVolumeLevel(out float db);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
    }
}

// Tells whether the PC is still working: processor above 20% or network above 150 KB/s.
public class BusyMeter
{
    public const int QuietNeeded = 60;
    DateTime last = DateTime.MinValue, lastBusy;
    long idle, total, bytes;

    public void Reset() { last = DateTime.MinValue; }

    // Seconds of quiet still needed before the PC counts as finished.
    public double Sample(DateTime now)
    {
        if (last == DateTime.MinValue)
        {
            Read(out idle, out total, out bytes);
            last = lastBusy = now;
        }
        else if ((now - last).TotalSeconds >= 5)
        {
            long i, t, b;
            Read(out i, out t, out b);
            double cpu = t > total ? 1 - (i - idle) / (double)(t - total) : 0;
            double rate = Math.Max(0, b - bytes) / (now - last).TotalSeconds;
            if (cpu > 0.20 || rate > 150 * 1024) lastBusy = now;
            idle = i; total = t; bytes = b; last = now;
        }
        return Math.Max(0, QuietNeeded - (now - lastBusy).TotalSeconds);
    }

    static void Read(out long idle, out long total, out long bytes)
    {
        long kernel, user;
        GetSystemTimes(out idle, out kernel, out user);
        total = kernel + user; // kernel time includes idle time
        bytes = 0;
        try
        {
            foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
                if (n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                {
                    IPInterfaceStatistics s = n.GetIPStatistics();
                    bytes += s.BytesReceived + s.BytesSent;
                }
        }
        catch (NetworkInformationException) { }
    }

    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
}

// Tells whether the PC is sending a steady stream, such as a game or video going to another screen.
public class UploadMeter
{
    public Func<Dictionary<string, long>> Read = ReadAdapters; // bytes sent so far, by network adapter
    public double Mbps;                                        // the latest reading
    Dictionary<string, long> before;
    DateTime last = DateTime.MinValue, quietSince;
    int loud;

    public void Reset() { before = null; last = DateTime.MinValue; loud = 0; Mbps = 0; }

    // Seconds the upload has stayed under the limit. A single short burst is ignored.
    public double QuietFor(DateTime now, double limit)
    {
        double gap = (now - last).TotalSeconds;
        if (before == null || gap > 60 || gap < 0) { before = Read(); last = quietSince = now; loud = 0; return 0; }
        if (gap < 4) return (now - quietSince).TotalSeconds;
        Dictionary<string, long> after = Read();
        long most = 0; // the busiest adapter, since a VPN repeats what the real one sends
        foreach (KeyValuePair<string, long> a in after)
        {
            long old;
            if (before.TryGetValue(a.Key, out old)) most = Math.Max(most, a.Value - old);
        }
        Mbps = most * 8 / gap / 1e6;
        loud = Mbps >= limit ? loud + 1 : 0;
        if (loud >= 2) quietSince = now;
        before = after;
        last = now;
        return (now - quietSince).TotalSeconds;
    }

    static Dictionary<string, long> ReadAdapters()
    {
        Dictionary<string, long> d = new Dictionary<string, long>();
        try
        {
            foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
                if (n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback) d[n.Id] = n.GetIPStatistics().BytesSent;
        }
        catch (NetworkInformationException) { }
        return d;
    }
}

public static class History
{
    const int Keep = 40;
    public static string FilePath { get { return Path.Combine(Settings.Folder, "history.txt"); } }

    public static string ErrorPath { get { return Path.Combine(Settings.Folder, "error.txt"); } }

    public static void Error(Exception e)
    {
        try
        {
            Directory.CreateDirectory(Settings.Folder);
            File.WriteAllText(ErrorPath, DateTime.Now + "\r\n" + e); // only the latest is kept
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static void Add(Settings s, TimeSpan length, string what)
    {
        if (!s.Persist) return;
        try
        {
            Directory.CreateDirectory(Settings.Folder);
            List<string> lines = Read();
            lines.Insert(0, DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + "|" + Durations.Short(length) + "|" + what);
            if (lines.Count > Keep) lines.RemoveRange(Keep, lines.Count - Keep);
            File.WriteAllLines(FilePath, lines.ToArray());
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    public static List<string> Read()
    {
        try { if (File.Exists(FilePath)) return new List<string>(File.ReadAllLines(FilePath)); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return new List<string>();
    }

    public static void Clear()
    {
        try { File.Delete(FilePath); File.Delete(ErrorPath); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}

public class HotKeys
{
    public static readonly string[] Ids = { "show", "start", "pause", "add", "mini" };
    public static readonly string[] Labels = { "Show or hide the timer", "Start or cancel", "Pause or resume", "Add time (the larger step)", "Show or hide the mini timer" };
    readonly Settings settings;
    readonly IntPtr window;
    public readonly bool[] Failed = new bool[Ids.Length];

    public HotKeys(Settings s, IntPtr handle)
    {
        settings = s;
        window = handle;
        if (s.GetBool("hotkey", false)) // from version 2
        {
            s.SetBool("hotkey", false);
            s.Set("key.show", "Control+Alt+H");
        }
    }

    public string Get(int i) { return settings.Get("key." + Ids[i], ""); }

    public void Set(int i, string combo)
    {
        for (int k = 0; k < Ids.Length; k++) // one job per combination
            if (k != i && combo != "" && Get(k) == combo) settings.Set("key." + Ids[k], "");
        settings.Set("key." + Ids[i], combo);
        Register();
    }

    public void Register()
    {
        Unregister();
        for (int i = 0; i < Ids.Length; i++)
        {
            uint mods, key;
            Failed[i] = Parse(Get(i), out mods, out key) && !RegisterHotKey(window, i + 1, mods | 0x4000, key);
        }
    }

    public void Unregister() { for (int i = 0; i < Ids.Length; i++) UnregisterHotKey(window, i + 1); }

    // Null until a real key is pressed together with Ctrl, Alt or Windows.
    public static string Combo(ModifierKeys mods, Key key)
    {
        if (key >= Key.LeftShift && key <= Key.RightAlt || key == Key.LWin || key == Key.RWin || key == Key.None) return null;
        if ((mods & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) == 0) return null;
        string s = "";
        foreach (ModifierKeys m in new[] { ModifierKeys.Control, ModifierKeys.Alt, ModifierKeys.Shift, ModifierKeys.Windows })
            if ((mods & m) != 0) s += m + "+";
        return s + key;
    }

    public static bool Parse(string combo, out uint mods, out uint key)
    {
        mods = key = 0;
        if (string.IsNullOrEmpty(combo)) return false;
        string[] parts = combo.Split('+');
        for (int i = 0; i < parts.Length - 1; i++)
        {
            ModifierKeys m;
            if (!Enum.TryParse(parts[i], out m)) return false;
            mods |= (uint)m; // WPF uses the same bits as Windows
        }
        Key k;
        if (!Enum.TryParse(parts[parts.Length - 1], out k)) return false;
        key = (uint)KeyInterop.VirtualKeyFromKey(k);
        return key != 0 && mods != 0;
    }

    public static string Pretty(string combo)
    {
        return combo == "" ? "Not set" : Regex.Replace(combo.Replace("Control", "Ctrl").Replace("Windows", "Win"), @"\+D(\d)$", "+$1").Replace("+", " + ");
    }

    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
}

// Progress on the taskbar button. WPF's own version crashes the app if the taskbar isn't ready
// (which can happen right after signing in), so this one quietly tries again later.
public class TaskbarProgress
{
    public Func<object> Create = delegate { return Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11D0-958A-006097C9A090"))); };
    ITaskbarList3 list;
    DateTime retryAt;

    // state: 0 none, 2 normal, 4 warning, 8 paused
    public void Show(IntPtr window, int state, double share)
    {
        if (list == null && DateTime.UtcNow < retryAt) return;
        try
        {
            if (list == null)
            {
                ITaskbarList3 made = (ITaskbarList3)Create();
                Marshal.ThrowExceptionForHR(made.HrInit());
                list = made;
            }
            list.SetProgressState(window, state);
            if (state != 0) list.SetProgressValue(window, (ulong)(1000 * share), 1000);
        }
        catch (Exception)
        {
            Release();
            retryAt = DateTime.UtcNow.AddSeconds(20);
        }
    }

    public void Release()
    {
        if (list != null) Marshal.ReleaseComObject(list);
        list = null;
    }

    [ComImport, Guid("EA1AFB91-9E28-4B86-90E9-9E9F8A5EEFAF"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITaskbarList3
    {
        [PreserveSig] int HrInit();
        [PreserveSig] int AddTab(IntPtr h);
        [PreserveSig] int DeleteTab(IntPtr h);
        [PreserveSig] int ActivateTab(IntPtr h);
        [PreserveSig] int SetActiveAlt(IntPtr h);
        [PreserveSig] int MarkFullscreenWindow(IntPtr h, [MarshalAs(UnmanagedType.Bool)] bool on);
        [PreserveSig] int SetProgressValue(IntPtr h, ulong done, ulong total);
        [PreserveSig] int SetProgressState(IntPtr h, int state);
    }
}
