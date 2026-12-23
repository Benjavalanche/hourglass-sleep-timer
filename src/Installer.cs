// Per-user install, autostart and uninstall. Never needs administrator rights.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using Microsoft.Win32;

public static class Installer
{
    public const string AppName = "Hourglass Sleep Timer";
    const string Id = "HourglassSleepTimer";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Id;

    public static readonly string InstallFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Id);
    public static readonly string InstalledExe = Path.Combine(InstallFolder, "SleepTimer.exe");
    static readonly string Shortcut = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk");

    public static string CurrentExe { get { return Assembly.GetExecutingAssembly().Location; } }
    public static bool IsInstalled { get { return File.Exists(InstalledExe); } }
    public static bool RunningInstalled
    {
        get { return string.Equals(CurrentExe, InstalledExe, StringComparison.OrdinalIgnoreCase); }
    }

    public static bool AutoStart
    {
        get
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue(Id) != null;
        }
        set { SetAutoStart(value, IsInstalled ? InstalledExe : CurrentExe); }
    }

    static void SetAutoStart(bool on, string exe)
    {
        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (on) k.SetValue(Id, "\"" + exe + "\" /tray");
            else k.DeleteValue(Id, false);
        }
    }

    public static void Install()
    {
        Directory.CreateDirectory(InstallFolder);
        if (!RunningInstalled) File.Copy(CurrentExe, InstalledExe, true);

        Type shellType = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(shellType);
        object link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { Shortcut });
        Type linkType = link.GetType();
        linkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { InstalledExe });
        linkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { InstallFolder });
        linkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);

        using (RegistryKey k = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            k.SetValue("DisplayName", AppName);
            k.SetValue("DisplayVersion", Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
            k.SetValue("DisplayIcon", InstalledExe);
            k.SetValue("Publisher", "Personal build");
            k.SetValue("InstallLocation", InstallFolder);
            k.SetValue("UninstallString", "\"" + InstalledExe + "\" /uninstall");
            k.SetValue("QuietUninstallString", "\"" + InstalledExe + "\" /uninstall /quiet");
            k.SetValue("EstimatedSize", (int)(new FileInfo(InstalledExe).Length / 1024), RegistryValueKind.DWord);
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        if (AutoStart) SetAutoStart(true, InstalledExe);
    }

    // Removes only what this app created. The caller should exit straight afterwards.
    public static void Uninstall()
    {
        SetAutoStart(false, null);
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        if (File.Exists(Shortcut)) File.Delete(Shortcut);
        if (File.Exists(Settings.FilePath)) File.Delete(Settings.FilePath);
        File.Delete(Settings.FilePath + ".new");
        History.Clear();
        RemoveIfEmpty(Settings.Folder);

        if (!File.Exists(InstalledExe)) return;
        if (!RunningInstalled)
        {
            File.Delete(InstalledExe);
            RemoveIfEmpty(InstallFolder);
            return;
        }
        // A running exe can't delete itself, so a hidden helper does it once we exit.
        string cmd = "/d /c \"for /l %i in (1,1,15) do if exist \"" + InstalledExe + "\" (ping -n 2 127.0.0.1 >nul & del /q \"" +
            InstalledExe + "\" 2>nul) & rmdir \"" + InstallFolder + "\"\"";
        ProcessStartInfo p = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), cmd);
        p.UseShellExecute = false;
        p.CreateNoWindow = true;
        p.WorkingDirectory = Path.GetTempPath();
        Process.Start(p).Dispose();
    }

    static void RemoveIfEmpty(string folder)
    {
        if (Directory.Exists(folder) && Directory.GetFileSystemEntries(folder).Length == 0) Directory.Delete(folder);
    }
}
