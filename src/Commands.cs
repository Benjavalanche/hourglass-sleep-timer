// Controlling the timer from a shortcut, a Stream Deck button or a script. A second copy passes the command to the one already open.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;

public class Command
{
    public const int Done = 1, NothingRunning = 2, NoFile = 3, NoTime = 4, Failed = 5, TooOld = 6;
    static readonly string[] flags = { "tray", "show", "quiet", "test", "install", "uninstall", "relaunched", "help", "?", "start", "at", "add", "pause", "cancel", "do" };
    static readonly string[] actions = { "sleep", "hibernate", "shutdown", "restart", "lock", "screenoff", "alert", "open" };
    public const string Help = "SleepTimer.exe with:\n\n" +
        "/start 8h\tStart a countdown (or /start alone for your usual time)\n/at 11:30 PM\tCount down to a time of day\n/do sleep\tWhat to do at the end, with /start or /at:\n" +
        "\tsleep, hibernate, shutdown, restart, lock, screenoff, alert or open\n/add 30m\tAdd time\n/pause\t\tPause or resume\n/cancel\t\tCancel the countdown\n\n" +
        "/tray\t\tStart hidden\n/show\t\tBring the window forward\n/quiet\t\tNo messages\n/install, /uninstall\n/test\t\tDry run: never sleeps or saves";

    public string Verb;
    public int Seconds;     // a length, or for "at" the seconds after midnight. 0 with "start" means the usual time
    public int Action = -1; // -1 keeps the current one

    // Accepts --start and -start as well as /start.
    public static string[] Tidy(string[] args)
    {
        return Array.ConvertAll(args, delegate(string a) { return Regex.Replace(a, @"^--?(?=[A-Za-z?])", "/"); });
    }

    // Returns what's wrong, or null. command is null if there's nothing to do beyond opening.
    public static string Read(string[] args, out Command command)
    {
        command = null;
        Command c = new Command();
        for (int i = 0; i < args.Length; i++)
        {
            if (!args[i].StartsWith("/")) continue;
            string flag = args[i].Substring(1).ToLowerInvariant(), value = "";
            if (Array.IndexOf(flags, flag) < 0) return "\"" + args[i] + "\" isn't something the timer knows.\n\n" + Help;
            while (i + 1 < args.Length && !args[i + 1].StartsWith("/")) value += (value == "" ? "" : " ") + args[++i];
            if (Array.IndexOf(new[] { "start", "at", "add", "pause", "cancel" }, flag) >= 0)
            {
                if (c.Verb != null) return "Use just one of /start, /at, /add, /pause and /cancel.";
                c.Verb = flag;
                TimeSpan t;
                DateTime clock;
                if (flag == "at")
                {
                    if (!DateTime.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.NoCurrentDateDefault, out clock) || clock.Date != DateTime.MinValue) return "/at needs a time of day, such as /at 11:30 PM or /at 23:30.";
                    c.Seconds = (int)clock.TimeOfDay.TotalSeconds;
                }
                else if (flag == "add" || flag == "start" && value != "")
                {
                    if (!Durations.TryParse(value, out t)) return "/" + flag + " needs a length of time, such as /" + flag + " 8h, 90m or 1h 30m.";
                    c.Seconds = (int)t.TotalSeconds;
                }
            }
            else if (flag == "do")
            {
                c.Action = Array.IndexOf(actions, value.Replace(" ", "").ToLowerInvariant());
                if (c.Action < 0) return "/do needs one of: " + string.Join(", ", actions) + ".";
            }
        }
        if (c.Action >= 0 && c.Verb != "start" && c.Verb != "at") return "/do goes with /start or /at, such as /start 8h /do sleep.";
        if (c.Verb != null) command = c;
        return null;
    }

    public override string ToString() { return Verb + "|" + Seconds + "|" + Action; }

    public static Command FromText(string text)
    {
        string[] f = (text ?? "").Split('|');
        Command c = new Command();
        if (f.Length != 3 || !int.TryParse(f[1], out c.Seconds) || !int.TryParse(f[2], out c.Action)) return null;
        if (c.Seconds < 0 || c.Action < -1 || c.Action >= actions.Length) return null;
        c.Verb = f[0];
        return c;
    }

    public static string Explain(int result)
    {
        return result == NothingRunning ? "There's no countdown running."
            : result == NoFile ? "Choose which file to open first, in Settings > Timer."
            : result == NoTime ? "Choose a time in the timer first, or add one, such as /start 8h."
            : result == TooOld ? "The timer that's open is an older version, or isn't responding. Exit it and try again."
            : "The timer couldn't do that.";
    }

    // ---------- Between two copies ----------

    // Leaves the open window's handle where another copy can find it.
    public static MemoryMappedFile Publish(string name, IntPtr window)
    {
        MemoryMappedFile m = MemoryMappedFile.CreateOrOpen(name, 8);
        using (MemoryMappedViewAccessor v = m.CreateViewAccessor()) v.Write(0, window.ToInt64());
        return m;
    }

    public int Send(string name)
    {
        long window = 0;
        for (int tries = 0; window == 0 && tries < 25; tries++) // it may still be starting
        {
            try
            {
                using (MemoryMappedFile m = MemoryMappedFile.OpenExisting(name, MemoryMappedFileRights.Read))
                using (MemoryMappedViewAccessor v = m.CreateViewAccessor(0, 8, MemoryMappedFileAccess.Read)) window = v.ReadInt64(0);
            }
            catch (FileNotFoundException) { }
            catch (UnauthorizedAccessException) { break; }
            if (window == 0) Thread.Sleep(200);
        }
        if (window == 0) return TooOld;
        string text = ToString();
        COPYDATA d = new COPYDATA();
        d.Id = (IntPtr)Id;
        d.Size = text.Length * 2;
        d.Data = Marshal.StringToHGlobalUni(text);
        try
        {
            IntPtr result;
            return SendMessageTimeout((IntPtr)window, Message, IntPtr.Zero, ref d, 2, 5000, out result) == IntPtr.Zero ? TooOld : result == IntPtr.Zero ? Failed : (int)result;
        }
        finally { Marshal.FreeHGlobal(d.Data); }
    }

    public static Command Receive(IntPtr data)
    {
        COPYDATA d = (COPYDATA)Marshal.PtrToStructure(data, typeof(COPYDATA));
        return d.Id != (IntPtr)Id || d.Size < 2 || d.Size > 200 ? null : FromText(Marshal.PtrToStringUni(d.Data, d.Size / 2));
    }

    public const int Message = 0x004A; // WM_COPYDATA
    const int Id = 0x48475354;
    [StructLayout(LayoutKind.Sequential)] struct COPYDATA { public IntPtr Id; public int Size; public IntPtr Data; }
    [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")]
    static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr w, ref COPYDATA d, uint flags, uint ms, out IntPtr result);
}

public partial class TimerApp
{
    public IntPtr Handle { get { return source.Handle; } }

    // Carries out a command and says how it went. Never opens a dialog, since another program is waiting.
    public int Do(Command c)
    {
        if (c == null) return Command.Failed;
        switch (c.Verb)
        {
            case "start":
            case "at":
                if ((c.Action < 0 ? Action : c.Action) == Power.OpenFile && !File.Exists(Settings.Get("open.file", ""))) return Command.NoFile;
                if (c.Verb == "start" && c.Seconds == 0 && Chosen() <= TimeSpan.Zero) return Command.NoTime;
                if (c.Action >= 0) SetAction(c.Action);
                if (c.Verb == "at") Start(Countdown.NextLocal(Timer.Now().ToLocalTime(), c.Seconds / 3600 % 24, c.Seconds / 60 % 60).ToUniversalTime() - Timer.Now());
                else if (c.Seconds == 0) StartChosen();
                else Start(TimeSpan.FromSeconds(c.Seconds));
                break;
            case "add":
                if (!Timer.Active) return Command.NothingRunning;
                Extend(TimeSpan.FromSeconds(c.Seconds));
                break;
            case "pause":
                if (!Timer.Active) return Command.NothingRunning;
                TogglePause();
                break;
            case "cancel":
                if (!Timer.Active && !alerting) return Command.NothingRunning;
                Cancel();
                break;
            default: return Command.Failed;
        }
        if (!MainShown && !MiniShown) // otherwise nothing on screen would show that it worked
            Tray.ShowBalloonTip(4000, !Timer.Active ? "Countdown cancelled" : Timer.Paused ? "Countdown paused" : Durations.Short(Whole(Timer.Remaining)) + " left",
                statusText.Text, System.Windows.Forms.ToolTipIcon.None);
        return Command.Done;
    }
}
