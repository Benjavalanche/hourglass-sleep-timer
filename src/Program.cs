// Startup, single instance and command line:
//   /tray                 start hidden in the notification area
//   /install [/quiet]     install for this user        /uninstall [/quiet]   remove everything
//   /test [seconds]       dry run: never sleeps, saves or installs anything
//   /start, /at, /add, /pause, /cancel, /do     see Commands.cs
using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("Hourglass Sleep Timer")]
[assembly: AssemblyProduct("Hourglass Sleep Timer")]
[assembly: AssemblyVersion("5.3.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

public static class Program
{
    const string Name = @"Local\HourglassSleepTimer.";
    public static string Relaunch;

    [STAThread]
    public static int Main(string[] args)
    {
        args = Command.Tidy(args);
        if (Has(args, "/makeicon")) { IconArt.WriteIco(args[1]); return 0; }
        bool quiet = Has(args, "/quiet");
        try
        {
            if (Has(args, "/install")) { CloseRunning(); Installer.Install(); if (!quiet) Say("Installed. Find it in the Start menu."); return 0; }
            if (Has(args, "/uninstall")) return Uninstall(quiet);
        }
        catch (Exception ex)
        {
            if (!quiet) Say("That didn't work: " + ex.Message);
            return 1;
        }

        Command command;
        string wrong = Command.Read(args, out command);
        if (wrong != null) { if (!quiet) Say(wrong); return 1; }
        if (Has(args, "/help") || Has(args, "/?")) { Say(Command.Help); return 0; }

        bool test = Has(args, "/test");
        string suffix = test ? "Test" : "";
        using (Mutex mutex = new Mutex(false, Name + "Mutex" + suffix))
        using (EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, Name + "Show" + suffix))
        using (EventWaitHandle quit = new EventWaitHandle(false, EventResetMode.AutoReset, Name + "Quit" + suffix))
        {
            if (!Take(mutex, Has(args, "/relaunched") ? 8000 : 0))
            {
                if (command == null ? !Has(args, "/tray") : Has(args, "/show")) show.Set();
                int result = command == null ? Command.Done : command.Send(Name + "Window" + suffix);
                if (result != Command.Done && !quiet) Say(Command.Explain(result));
                return result == Command.Done ? 0 : 1;
            }
            quit.Reset();
            if (command != null && command.Verb != "start" && command.Verb != "at") // nothing is open to add to, pause or cancel
            {
                mutex.ReleaseMutex();
                if (!quiet) Say(Command.Explain(Command.NothingRunning));
                return 1;
            }
            Run(args, command, test, show, quit);
            mutex.ReleaseMutex();
        }
        if (Relaunch != null) Process.Start(Relaunch, "/relaunched").Dispose();
        return 0;
    }

    static void Run(string[] args, Command command, bool test, EventWaitHandle show, EventWaitHandle quit)
    {
        Application wpf = new Application();
        wpf.ShutdownMode = ShutdownMode.OnExplicitShutdown;
        System.Windows.Forms.Application.EnableVisualStyles();
        TimerApp app = new TimerApp(test, Settings.Load(!test));
        int errors = 0;
        wpf.DispatcherUnhandledException += delegate(object o, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            // One odd error shouldn't end an overnight countdown, but don't limp on if they keep coming.
            if (!test) History.Error(e.Exception);
            if (++errors <= 5) e.Handled = true; else app.Fader.Restore();
        };
        wpf.SessionEnding += delegate { app.SessionEnding(); };
        RegisteredWaitHandle a = ThreadPool.RegisterWaitForSingleObject(show,
            delegate { wpf.Dispatcher.BeginInvoke(new Action(app.ShowWindow)); }, null, -1, false);
        RegisteredWaitHandle b = ThreadPool.RegisterWaitForSingleObject(quit,
            delegate { wpf.Dispatcher.BeginInvoke(new Action(app.Exit)); }, null, -1, true);

        int seconds;
        if (test && args.Length > 1 && int.TryParse(args[1], out seconds)) app.Start(TimeSpan.FromSeconds(seconds));
        if (!Has(args, "/tray")) app.ShowWindow();
        using (System.IO.MemoryMappedFiles.MemoryMappedFile handle = Command.Publish(Name + "Window" + (test ? "Test" : ""), app.Handle))
        {
            if (command != null)
            {
                int result = app.Do(command);
                if (result != Command.Done && !Has(args, "/quiet")) Say(Command.Explain(result));
            }
            wpf.Run();
        }
        a.Unregister(null);
        b.Unregister(null);
    }

    static int Uninstall(bool quiet)
    {
        if (!quiet && MessageBox.Show("Uninstall Hourglass Sleep Timer? This also removes autostart, your settings, history and any running countdown.",
            Installer.AppName, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return 2;
        CloseRunning();
        Installer.Uninstall();
        if (!quiet) Say("Uninstalled.");
        return 0;
    }

    static void CloseRunning()
    {
        using (Mutex mutex = new Mutex(false, Name + "Mutex"))
        using (EventWaitHandle quit = new EventWaitHandle(false, EventResetMode.AutoReset, Name + "Quit"))
        {
            if (!Take(mutex, 0))
            {
                quit.Set();
                if (!Take(mutex, 8000)) throw new InvalidOperationException("the timer is still open. Exit it and try again.");
            }
            mutex.ReleaseMutex();
        }
    }

    static bool Take(Mutex m, int ms)
    {
        try { return m.WaitOne(ms); }
        catch (AbandonedMutexException) { return true; }
    }

    static bool Has(string[] args, string flag)
    {
        return Array.Exists(args, delegate(string a) { return a.Equals(flag, StringComparison.OrdinalIgnoreCase); });
    }

    static void Say(string text) { MessageBox.Show(text, Installer.AppName); }
}
