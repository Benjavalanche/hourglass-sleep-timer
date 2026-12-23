// Every theme: its timepiece, colors, font, shapes, background texture, wording and sound.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

public enum Kind { Hourglass, Sundial, Candle, Alarm, Dynamite, Orbs, Liquid, Living, Win31, Win95, WinXP, WinVista, Win7, Win10, Win11, Picture, Toasters }

public partial class Theme
{
    public string Name, Font, StartText, Ready;
    public Kind Kind;
    public int Sound;                 // index into Sound.Names
    public double Corner, Pill, Edge; // window corners, button corners, border thickness
    public Color Top, Bottom, Accent, Accent2, Sand, SandDark, Frame, FrameDark;

    // Interface colors. The defaults suit a dark see-through window.
    public Color Ink = Colors.White, Fill = Color.FromArgb(30, 255, 255, 255), Rule = Color.FromArgb(48, 255, 255, 255);
    public Color Field = Color.FromArgb(56, 0, 0, 0), FieldInk = Colors.White, TitleInk = Colors.White, PrimaryInk = Colors.White;
    public Brush Title = Brushes.Transparent, Primary;
    public bool Bevel, Gloss, RedClose;
    public bool Light { get { return Ink.R < 128; } }
    public Color? Rim;                // border color, when it isn't the frame's
    public const int Default = 1; // Midnight
    public bool IsCustom, PieceOnly;  // PieceOnly: offered as a timepiece, not as a window style
    // A Windows style, which draws its own kind of controls. Custom themes only borrow the timepieces.
    public bool Era { get { return !IsCustom && Kind >= Kind.Win31; } }
    public bool Modern { get { return !IsCustom && (Kind == Kind.Win10 || Kind == Kind.Win11); } } // follows Windows' light or dark mode
    public bool Menu { get { return !IsCustom && Kind >= Kind.Win31 && Kind <= Kind.WinXP; } } // small title bar with a menu under it
    public bool ClassicChecks { get { return Bevel || !IsCustom && Kind >= Kind.Win31 && Kind <= Kind.Win7; } }

    static Color C(string hex) { return (Color)ColorConverter.ConvertFromString("#" + hex); }

    static Theme Make(Kind kind, string name, string colors, string font, double corner, double pill, double edge, int sound, string start, string ready)
    {
        string[] c = colors.Split(' ');
        Theme t = new Theme();
        t.Kind = kind; t.Name = name; t.Font = font; t.Corner = corner; t.Pill = pill; t.Edge = edge;
        t.Sound = sound; t.StartText = start; t.Ready = ready;
        t.Top = C(c[0]); t.Bottom = C(c[1]); t.Accent = C(c[2]); t.Accent2 = C(c[3]);
        t.Sand = C(c[4]); t.SandDark = C(c[5]); t.Frame = C(c[6]); t.FrameDark = C(c[7]);
        return t;
    }

    static Theme Glass(string name, string colors)
    {
        return Make(Kind.Hourglass, name, colors, "Segoe UI", 24, 11, 1, 1, "Turn the glass", "Pick a time to turn the glass");
    }

    // extra: ink, button fill, lines and text boxes. title: the title bar, top to bottom.
    static Theme Pc(Kind kind, string name, string colors, string font, double corner, double pill, double edge, int sound, string extra, string title)
    {
        Theme t = Make(kind, name, colors, font, corner, pill, edge, sound, "Start", "Pick a time, then press Start");
        string[] e = extra.Split(' '), b = title.Split(' ');
        t.Ink = C(e[0]); t.Fill = C(e[1]); t.Rule = C(e[2]); t.Field = C(e[3]);
        t.FieldInk = t.Light ? Colors.Black : Colors.White;
        t.TitleInk = kind == Kind.Win7 || kind == Kind.Win11 ? t.Ink : Colors.White;
        Color[] c = new Color[Math.Max(2, b.Length)];
        for (int i = 0; i < c.Length; i++) c[i] = C(b[Math.Min(i, b.Length - 1)]);
        t.Title = Art.Ramp(kind == Kind.Win95 ? 0 : 90, c);
        t.Bevel = kind == Kind.Win31 || kind == Kind.Win95;
        t.Gloss = kind == Kind.WinXP || kind == Kind.WinVista || kind == Kind.Win7;
        t.RedClose = t.Gloss;
        if (kind <= Kind.Win7) { t.Primary = Art.Solid(t.Fill); t.PrimaryInk = t.Ink; }
        return t;
    }

    static Theme Toaster()
    {
        Theme t = Make(Kind.Toasters, "Flying toasters", "2A2A30 000000 F2C14E D9822B FFF4D6 C98B3F A8B2C0 3A3F4A", "Microsoft Sans Serif", 0, 0, 1, 9, "Pop the toast", "Pick a time to start the toaster");
        t.PieceOnly = true;
        return t;
    }

    // Gives the Windows 10 and 11 styles this PC's own colors. mode: 0 follow Windows, 1 light, 2 dark.
    // Returns true if anything changed.
    static string windowsColors;
    public static bool MatchWindows(int mode)
    {
        bool dark = mode == 2;
        byte[] p = null;
        try
        {
            if (mode == 0) dark = Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1)) == 0;
            p = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Accent", "AccentPalette", null) as byte[];
        }
        catch (Exception) { } // unreadable: use Windows' defaults
        Color[] c = { C("99EBFF"), C("4CC2FF"), C("0091F8"), C("0078D4"), C("0067C0") }; // light to dark, 3 is the accent itself
        if (p != null && p.Length >= 20) for (int i = 0; i < 5; i++) c[i] = Color.FromRgb(p[i * 4], p[i * 4 + 1], p[i * 4 + 2]);
        string now = dark + string.Join(",", c);
        if (now == windowsColors) return false;
        windowsColors = now;
        Modernize(All[17], dark ? "202020 202020 FFFFFF 333333 30FFFFFF 0F0F0F" : "F2F2F2 F2F2F2 1A1A1A DCDCDC 30000000 FFFFFF", c[3], dark ? c[1] : c[4], c[3]);
        Modernize(All[18], dark ? "202020 202020 FFFFFF 2F2F2F 1EFFFFFF 1A1A1A" : "F3F3F3 F3F3F3 1A1A1A FDFDFD 22000000 FFFFFF", dark ? c[1] : c[4], dark ? c[1] : c[4], dark ? C("4A4A4A") : C("BEBEBE"));
        return true;
    }

    static void Modernize(Theme t, string colors, Color accent, Color text, Color rim)
    {
        string[] c = colors.Split(' ');
        t.Top = C(c[0]); t.Bottom = C(c[1]); t.Ink = t.TitleInk = C(c[2]); t.Fill = C(c[3]); t.Rule = C(c[4]); t.Field = C(c[5]);
        t.FieldInk = t.Ink;
        t.Title = Brushes.Transparent; // the title bar is part of the window
        t.Accent = accent;
        t.Accent2 = text; // for headings and marks
        t.Primary = Art.Solid(accent);
        t.PrimaryInk = Art.On(accent);
        t.Rim = rim;
        t.Frame = t.FrameDark = rim;
        t.SandDark = Art.Dark(accent, 0.3);
        Timepiece.Forget(t);
    }

    // The order matters: settings store the position.
    public static readonly Theme[] All =
    {
        Glass("Desert dusk", "4A2545 1B1230 F2A541 E4572E FFD58A D98A32 C98B4B 6B3F22"),
        Glass("Midnight",    "1B2A52 0A0F24 6EA8FF 7C5CFF CFE0FF 6C8FDB 8FA3CC 37456B"),
        Glass("Aurora",      "0F4C4A 0A1A2B 3DDCA3 2A9DD6 B9FFE0 38B58C 6FB7AE 235752"),
        Glass("Rose quartz", "5C2A4C 24122B FF8FB3 C86BFA FFD3E0 E07A9F D9A2B4 7A4259"),
        Glass("Obsidian",    "2B2B30 101013 E8C46A A8842C F4E3B0 B8954A 8A8A92 36363C"),
        Make(Kind.Sundial, "Sundial", "2F5D7C 4A3523 F0B64A C9702E E9D9B4 A98F62 C08A45 5E3F1E", "Palatino Linotype", 6, 4, 2, 2, "Raise the sun", "Pick a time and let the shadow move"),
        Make(Kind.Candle, "Candlelight", "3A1D12 120806 FFB347 C4471B FFF1CF D9B27A B98A3E 5B3D16", "Georgia", 16, 14, 1.5, 3, "Light the candle", "Pick a time to light the candle"),
        Make(Kind.Alarm, "1980s alarm", "2B1055 0B0620 FF2E88 7A2BFF FF3B30 5A0A0A 8A5A34 3B2314", "Consolas", 8, 3, 2, 4, "Set the alarm", "Pick a time to set the alarm"),
        Make(Kind.Dynamite, "Cartoon TNT", "D9822B 7A2E12 FFD23F D62718 FF5A45 A3140C E8D3A2 3A1A0C", "Comic Sans MS", 20, 16, 3, 5, "Light the fuse!", "Pick a time, then stand well back"),
        Make(Kind.Orbs, "Glowing orbs", "14204A 05060F 5CF2FF A05CFF D8FBFF 3A7BFF 7FA8FF 1A2A5C", "Segoe UI Light", 34, 16, 1, 6, "Charge the orbs", "Pick a time to charge the orbs"),
        Make(Kind.Liquid, "Liquid metal", "3A424D 0D1014 9FD8F0 5C7E99 F4F8FC 5B6B7A C5D0DA 3C4650", "Bahnschrift", 30, 16, 1.5, 7, "Pour the metal", "Pick a time to melt the metal"),
        Make(Kind.Living, "Living ship", "3B2418 0C1214 F5A742 2FA79A FFD88A A65A22 A9743F 3A1F12", "Candara", 40, 14, 2.5, 8, "Wake the ship", "Pick a time to wake the ship"),
        Pc(Kind.Win31, "Windows 3.1", "C0C0C0 C0C0C0 000080 008080 FFFFFF 808080 E0E0E0 606060", "Microsoft Sans Serif", 0, 0, 3, 9, "000000 C0C0C0 60000000 FFFFFF", "000080"),
        Pc(Kind.Win95, "Windows 95", "C0C0C0 C0C0C0 000080 1084D0 FFFFFF 808080 E8E8E8 505050", "Microsoft Sans Serif", 0, 0, 2, 9, "000000 C0C0C0 60000000 FFFFFF", "000080 1084D0"),
        Pc(Kind.WinXP, "Windows XP", "ECE9D8 ECE9D8 1C5FE0 0B45B8 FFFFFF 7A96DF 2B71F0 0A3FB8", "Tahoma", 9, 3, 3, 13, "14213D F4F3EE 90003C74 FFFFFF", "4F93FF 0A5BE8 0848C8"),
        Pc(Kind.WinVista, "Windows Vista", "1D4A4C 04090C 3FB8C8 2A9455 D8FBFF 1E6E74 9FC7CC 1A2E31", "Segoe UI", 9, 4, 1.5, 13, "FFFFFF 38FFFFFF 60FFFFFF 70000000", "66808A8C 66101618 66303A3C"),
        Pc(Kind.Win7, "Windows 7", "E4F0FB A6C6E4 1E7FCB 2C9ED8 FFFFFF 7FB2DD FFFFFF 5C86AE", "Segoe UI", 8, 3, 1.5, 13, "14304F F6FAFE 805C86AE FFFFFF", "80FFFFFF 30FFFFFF 58FFFFFF"),
        Pc(Kind.Win10, "Windows 10", "262626 1B1B1B 0078D7 0063B1 FFFFFF 4CC2FF 0078D7 0078D7", "Segoe UI", 0, 0, 1, 13, "FFFFFF 383838 00FFFFFF 101010", "1B1B1B"),
        Pc(Kind.Win11, "Windows 11", "F8FAFD E3EBF6 0067C0 2C84D6 FFFFFF 9CC5EE FFFFFF BCCADC", "Segoe UI Variable Text, Segoe UI", 10, 5, 1, 13, "1A1A1A FCFFFFFF 24000000 FFFFFF", "00FFFFFF"),
        Parse(Example, null),
        Toaster(),
    };

    // A faint texture tiled over the window background.
    public Brush Texture()
    {
        GeometryGroup g = new GeometryGroup();
        double w = 40, h = 40;
        Action<string> path = delegate(string d) { g.Children.Add(Geometry.Parse(d)); };
        Color ink = Colors.White;
        double alpha = 0.06, pen = 1;
        if (IsCustom) return Brushes.Transparent;
        switch (Kind)
        {
            case Kind.Hourglass: w = 60; h = 24; path("M0,12 C15,2 25,2 30,12 S50,22 60,12"); alpha = 0.045; break;
            case Kind.Sundial: path("M0,0 H40 M0,20 H40 M20,0 V20 M0,20 V40 M40,20 V40"); ink = Sand; alpha = 0.10; break;
            case Kind.Candle: path("M20,4 L36,20 L20,36 L4,20 Z M20,14 L26,20 L20,26 L14,20 Z"); ink = Accent; alpha = 0.06; break;
            case Kind.Alarm: w = 4; h = 4; path("M0,2 H4"); ink = Accent; alpha = 0.10; break;
            case Kind.Dynamite: path("M-10,30 L30,-10 M10,50 L50,10"); ink = Colors.Black; alpha = 0.13; pen = 12; break;
            case Kind.Orbs: w = 42; h = 72; path("M21,0 L42,12 V36 L21,48 L0,36 V12 Z M21,48 V72"); ink = Accent; alpha = 0.07; break;
            case Kind.Liquid: w = 50; h = 6; path("M0,1 H32 M14,4 H50"); alpha = 0.055; break;
            case Kind.Living: w = 40; h = 24; path("M0,12 Q20,30 40,12 M-20,0 Q0,18 20,0 Q40,18 60,0 M-20,24 Q0,42 20,24 Q40,42 60,24"); ink = Accent; alpha = 0.09; break;
            default: return Brushes.Transparent;
        }
        GeometryDrawing d2 = new GeometryDrawing(null, new Pen(new SolidColorBrush(Art.Alpha(ink, alpha)), pen), g);
        DrawingBrush b = new DrawingBrush(d2);
        b.TileMode = TileMode.Tile;
        b.ViewportUnits = b.ViewboxUnits = BrushMappingMode.Absolute;
        b.Viewport = b.Viewbox = new Rect(0, 0, w, h);
        b.Freeze();
        return b;
    }
}

// Small drawing helpers shared by all the timepieces.
public static class Art
{
    public static double Noise(int i) { return Frac(Math.Sin(i * 12.9898 + 4.1) * 43758.5453); }
    public static double Frac(double v) { return v - Math.Floor(v); }
    public static double Lerp(double a, double b, double t) { return a + (b - a) * t; }
    public static double Clamp(double v) { return Math.Max(0, Math.Min(1, v)); }
    public static Point P(double x, double y) { return new Point(x, y); }
    public static Color Alpha(Color c, double a) { return Color.FromArgb((byte)(255 * Clamp(a)), c.R, c.G, c.B); }

    public static Color Mix(Color a, Color b, double t)
    {
        return Color.FromRgb((byte)Lerp(a.R, b.R, t), (byte)Lerp(a.G, b.G, t), (byte)Lerp(a.B, b.B, t));
    }

    public static double Brightness(Color c) { return 0.299 * c.R + 0.587 * c.G + 0.114 * c.B; }
    public static Color On(Color back) { return Brightness(back) > 140 ? Colors.Black : Colors.White; } // readable text on a color
    public static Color Light(Color c, double t) { return Mix(c, Colors.White, t); }
    public static Color Dark(Color c, double t) { return Mix(c, Colors.Black, t); }

    public static Brush Solid(Color c) { return Freeze(new SolidColorBrush(c)); }

    public static Pen Line(Color c, double width)
    {
        Pen p = new Pen(Solid(c), width);
        p.StartLineCap = p.EndLineCap = PenLineCap.Round;
        p.LineJoin = PenLineJoin.Round;
        p.Freeze();
        return p;
    }

    static Brush Freeze(Brush b) { b.Freeze(); return b; }

    // Evenly spaced color stops, left to right (angle 0) or top to bottom (angle 90).
    public static Brush Ramp(double angle, params Color[] colors)
    {
        GradientStopCollection stops = new GradientStopCollection();
        for (int i = 0; i < colors.Length; i++) stops.Add(new GradientStop(colors[i], i / (double)(colors.Length - 1)));
        return Freeze(new LinearGradientBrush(stops, angle));
    }

    public static Brush Radial(double ox, double oy, params Color[] colors)
    {
        RadialGradientBrush b = new RadialGradientBrush();
        b.GradientOrigin = new Point(ox, oy);
        for (int i = 0; i < colors.Length; i++) b.GradientStops.Add(new GradientStop(colors[i], i / (double)(colors.Length - 1)));
        return Freeze(b);
    }

    public static void Glow(DrawingContext dc, double x, double y, double r, Color c, double a)
    {
        dc.DrawEllipse(Radial(0.5, 0.5, Alpha(c, a), Alpha(c, a * 0.35), Alpha(c, 0)), null, P(x, y), r, r);
    }

    public static Geometry Shape(bool closed, bool smooth, IList<Point> pts)
    {
        StreamGeometry g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open())
        {
            c.BeginFigure(pts[0], closed, closed);
            if (!smooth) c.PolyLineTo(new ArraySegment<Point>(new List<Point>(pts).ToArray(), 1, pts.Count - 1), true, true);
            else
            {
                int n = pts.Count;
                for (int i = 0; i < (closed ? n : n - 1); i++) // Catmull-Rom as Beziers
                {
                    Point a = At(pts, i - 1, closed), b = At(pts, i, closed), d = At(pts, i + 1, closed), e = At(pts, i + 2, closed);
                    c.BezierTo(new Point(b.X + (d.X - a.X) / 6, b.Y + (d.Y - a.Y) / 6), new Point(d.X - (e.X - b.X) / 6, d.Y - (e.Y - b.Y) / 6), d, true, true);
                }
            }
        }
        g.Freeze();
        return g;
    }

    static Point At(IList<Point> p, int i, bool wrap)
    {
        int n = p.Count;
        return wrap ? p[(i + n) % n] : p[Math.Max(0, Math.Min(n - 1, i))];
    }

    public static Geometry Path(string data)
    {
        Geometry g = Geometry.Parse(data);
        g.Freeze();
        return g;
    }
}
