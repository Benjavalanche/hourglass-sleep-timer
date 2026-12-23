// Startup, single instance and command line:
//   /tray                 start hidden in the notification area
//   /install [/quiet]     install for this user        /uninstall [/quiet]   remove everything
//   /test [seconds]       dry run: never sleeps, saves or installs anything
using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("Hourglass Sleep Timer")]
[assembly: AssemblyProduct("Hourglass Sleep Timer")]
[assembly: AssemblyVersion("5.0.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

public static class Program
{
    const string Name = @"Local\HourglassSleepTimer.";
    public static string Relaunch;

    [STAThread]
    public static int Main(string[] args)
    {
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

        bool test = Has(args, "/test");
        string suffix = test ? "Test" : "";
        using (Mutex mutex = new Mutex(false, Name + "Mutex" + suffix))
        using (EventWaitHandle show = new EventWaitHandle(false, EventResetMode.AutoReset, Name + "Show" + suffix))
        using (EventWaitHandle quit = new EventWaitHandle(false, EventResetMode.AutoReset, Name + "Quit" + suffix))
        {
            if (!Take(mutex, Has(args, "/relaunched") ? 8000 : 0))
            {
                if (!Has(args, "/tray")) show.Set();
                return 0;
            }
            quit.Reset();
            Run(args, test, show, quit);
            mutex.ReleaseMutex();
        }
        if (Relaunch != null) Process.Start(Relaunch, "/relaunched").Dispose();
        return 0;
    }

    static void Run(string[] args, bool test, EventWaitHandle show, EventWaitHandle quit)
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
        wpf.Run();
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
