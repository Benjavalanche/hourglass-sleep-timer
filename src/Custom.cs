// Themes people make themselves: plain text files, with an optional picture for the timepiece.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public partial class Theme
{
    public string File;                       // where a custom theme came from, or null
    public string Problems = "";              // lines that couldn't be understood
    public ImageSource Picture;               // a custom theme's own timepiece picture
    // The Windows timepieces keep their own colors, so a custom theme borrows the whole thing.
    public Theme Piece { get { return !IsCustom ? null : Kind == Kind.Toasters ? All[20] : Kind >= Kind.Win31 && Kind <= Kind.Win11 ? All[(int)Kind + 4] : null; } }
    public static List<Theme> Mine = new List<Theme>();

    public static string Folder { get { return Path.Combine(Settings.Folder, "Themes"); } }

    // The built-in example is also the starting point for new themes, so the instructions are always right.
    public const string Example =
@"# A theme for Hourglass Sleep Timer
#
# How to use this file
#   1. Change anything after an equals sign, and save.
#   2. Click the timer window. It picks up the changes straight away.
#   3. To share a theme, send this file. To add one, put it in this folder.
#
# Colors are written as #RRGGBB, or #AARRGGBB to make them see-through
# (AA is 00 for invisible up to FF for solid). Names like navy also work.
# Lines starting with # are notes. Delete any line to use a sensible default.

name            = Custom

# ----- The window -----
top             = #1F4037
bottom          = #0B1512
text            = #F4EBD9
accent          = #FF9F45
accent 2        = #D9482B
buttons         = #26FFE9C4
lines           = #4DE8C48A
boxes           = #59000000
box text        = #FFF3DC
title bar       = #00000000
title text      = #FFD9A0

# Any font on this PC
font            = Trebuchet MS

# Roundness from 0 (square) to 40, and border thickness from 0 to 6
corners         = 26
button corners  = 13
border          = 1.5
border color    = #B98A55

# flat, glossy, or raised (the chunky 1990s look)
style           = flat

# ----- The timepiece -----
# hourglass, sundial, candle, alarm clock, tnt, orbs, liquid metal, living ship,
# windows 3.1, windows 95, windows xp, windows vista, windows 7, windows 10, windows 11,
# flying toasters, or a picture in this folder, such as moon.png. Pictures dim from the top as time runs out.
timepiece       = candle

# Colors for the hourglass and other timepieces
sand            = #FFF1CF
sand shade      = #D9B27A
frame           = #B98A3E
frame shade     = #5B3D16

# ----- Words and sound -----
start button    = Light the campfire
ready message   = Pick a time to light the campfire

# glass bell, gong, church bell, alarm beeps, fuse and boom, space chord,
# metal drops, heartbeat, pc speaker, windows sound, startup chime, silent
sound           = church bell
";

    // In the same order as Kind. A constant, because the example is read while the theme list is being made.
    const string PieceNames = "hourglass,sundial,candle,alarm clock,tnt,orbs,liquid metal,living ship,windows 3.1,windows 95,windows xp,windows vista,windows 7,windows 10,windows 11,flying toasters";

    public static Theme Parse(string text, string file)
    {
        Theme t = Glass("Custom", "2B2B30 101013 E8C46A A8842C F4E3B0 B8954A 8A8A92 36363C");
        t.File = file;
        if (file != null) t.Name = Path.GetFileNameWithoutExtension(file);
        int piece = -1;
        List<string> bad = new List<string>();
        Dictionary<string, bool> given = new Dictionary<string, bool>();
        string[] lines = text.Replace("\r", "").Split('\n');
        for (int i = 0; i < lines.Length && i < 500; i++)
        {
            string line = lines[i].Trim();
            if (line == "" || line[0] == '#') continue;
            int eq = line.IndexOf('=');
            string key = eq < 0 ? line : line.Substring(0, eq).Trim().ToLowerInvariant(), v = eq < 0 ? "" : line.Substring(eq + 1).Trim();
            given[key] = true;
            Color c = Colors.Transparent;
            double n = 0;
            bool isColor = ReadColor(v, out c), isNumber = double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out n) && n >= 0 && n <= 40, ok = true;
            switch (key)
            {
                case "name": if (ok = v != "") t.Name = Cut(v, 24); break;
                case "top": if (ok = isColor) t.Top = c; break;
                case "bottom": if (ok = isColor) t.Bottom = c; break;
                case "text": if (ok = isColor) t.Ink = c; break;
                case "accent": if (ok = isColor) t.Accent = c; break;
                case "accent 2": if (ok = isColor) t.Accent2 = c; break;
                case "buttons": if (ok = isColor) t.Fill = c; break;
                case "lines": if (ok = isColor) t.Rule = c; break;
                case "boxes": if (ok = isColor) t.Field = c; break;
                case "box text": if (ok = isColor) t.FieldInk = c; break;
                case "title bar": if (ok = isColor) t.Title = Art.Solid(c); break;
                case "title text": if (ok = isColor) t.TitleInk = c; break;
                case "border color": if (ok = isColor) { t.Rim = c; } break;
                case "sand": if (ok = isColor) t.Sand = c; break;
                case "sand shade": if (ok = isColor) t.SandDark = c; break;
                case "frame": if (ok = isColor) t.Frame = c; break;
                case "frame shade": if (ok = isColor) t.FrameDark = c; break;
                case "font": if (ok = v != "" && v.IndexOfAny(new[] { '/', '\\', ':', '#' }) < 0) t.Font = Cut(v, 60); break; // a name only, never a web address
                case "corners": if (ok = isNumber) t.Corner = n; break;
                case "button corners": if (ok = isNumber) t.Pill = Math.Min(n, 16); break;
                case "border": if (ok = isNumber && n <= 6) t.Edge = n; break;
                case "style":
                    v = v.ToLowerInvariant();
                    t.Bevel = v == "raised"; t.Gloss = v == "glossy";
                    ok = v == "flat" || t.Bevel || t.Gloss;
                    break;
                case "timepiece":
                    int p = Array.IndexOf(PieceNames.Split(','), v.ToLowerInvariant());
                    if (p >= 0) piece = p == 15 ? (int)Kind.Toasters : p;
                    else ok = LoadPicture(t, v);
                    break;
                case "start button": if (ok = v != "") t.StartText = Cut(v, 28); break;
                case "ready message": if (ok = v != "") t.Ready = Cut(v, 70); break;
                case "sound":
                    int snd = Array.FindIndex(global::Sound.Names, delegate(string s) { return s.Equals(v, StringComparison.OrdinalIgnoreCase); });
                    if (ok = snd > 0 && snd != 11) t.Sound = snd;
                    break;
                default: ok = false; break;
            }
            if (!ok && bad.Count < 6) bad.Add("Line " + (i + 1) + ": " + Cut(line, 50));
        }
        if (!given.ContainsKey("title text")) t.TitleInk = t.Ink;
        if (!given.ContainsKey("box text")) t.FieldInk = t.Ink;
        if (t.Picture != null) t.Kind = Kind.Picture;
        else if (piece >= 0) t.Kind = (Kind)piece;
        t.IsCustom = true;
        t.Problems = string.Join("\n", bad.ToArray());
        return t;
    }

    static string Cut(string s, int max) { return s.Length > max ? s.Substring(0, max) : s; }

    static bool ReadColor(string v, out Color c)
    {
        c = Colors.Black;
        if (v == "" || v.IndexOf(' ') >= 0) return false; // no profile-based colors, which name files
        try { c = (Color)ColorConverter.ConvertFromString(v); return true; }
        catch (FormatException) { return false; }
        catch (NotSupportedException) { return false; }
    }

    static bool LoadPicture(Theme t, string name)
    {
        if (t.File == null || name == "" || name != Path.GetFileName(name)) return false; // only from the themes folder
        string path = Path.Combine(Path.GetDirectoryName(t.File), name);
        if (!System.IO.File.Exists(path) || new FileInfo(path).Length > 20 * 1024 * 1024) return false;
        try
        {
            BitmapImage b = new BitmapImage();
            b.BeginInit();
            b.CacheOption = BitmapCacheOption.OnLoad;
            b.DecodePixelHeight = 700;
            b.StreamSource = new MemoryStream(System.IO.File.ReadAllBytes(path));
            b.EndInit();
            b.StreamSource = null;
            b.Freeze();
            t.Picture = b;
            return true;
        }
        catch (Exception) { return false; } // not a picture Windows can read
    }

    // Reads the themes folder. Returns false when nothing has changed since last time.
    static string stamp = "";
    public static bool Refresh(bool force)
    {
        List<string> files = new List<string>();
        string now = "";
        try
        {
            if (Directory.Exists(Folder))
                foreach (string f in Directory.GetFiles(Folder))
                {
                    now += f + System.IO.File.GetLastWriteTimeUtc(f).Ticks;
                    if (f.EndsWith(".theme", StringComparison.OrdinalIgnoreCase)) files.Add(f);
                }
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        if (now == stamp && !force) return false;
        stamp = now;
        List<Theme> list = new List<Theme>();
        files.Sort(StringComparer.OrdinalIgnoreCase);
        foreach (string f in files)
        {
            if (list.Count >= 40 || new FileInfo(f).Length > 100000) continue;
            try { list.Add(Parse(System.IO.File.ReadAllText(f), f)); }
            catch (IOException) { stamp = ""; } // still being saved: try again next time
            catch (UnauthorizedAccessException) { }
        }
        foreach (Theme t in Mine) Timepiece.Forget(t);
        Mine = list;
        return true;
    }

    // Settings hold a number for a built-in theme, or a file name for a custom one.
    public string Id { get { return File != null ? Path.GetFileName(File) : Array.IndexOf(All, this).ToString(CultureInfo.InvariantCulture); } }

    public static Theme Find(string id)
    {
        int n;
        if (int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out n)) return n >= 0 && n < All.Length ? All[n] : null;
        foreach (Theme t in Mine) if (t.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) return t;
        return null;
    }

    public static string CreateFile()
    {
        Directory.CreateDirectory(Folder);
        string path;
        int n = 1;
        do { path = Path.Combine(Folder, "My theme" + (n == 1 ? "" : " " + n) + ".theme"); n++; } while (System.IO.File.Exists(path));
        System.IO.File.WriteAllText(path, Example.Replace("\r", "").Replace("\n", "\r\n").Replace("= Custom\r\n", "= " + Path.GetFileNameWithoutExtension(path) + "\r\n"));
        return path;
    }
}
