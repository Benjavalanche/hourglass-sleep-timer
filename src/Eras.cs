// Timepieces for the Windows styles: that era's own clock or progress window, drawn from scratch.
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

public static class Eras
{
    static Color C(string hex) { return (Color)ColorConverter.ConvertFromString("#" + hex); }
    static Brush B(string hex) { return Art.Solid(C(hex)); }
    static Pen L(string hex, double w) { return Art.Line(C(hex), w); }

    static readonly Rect box = new Rect(0, 0, 112, 88);                 // the progress window
    static readonly Transform place = Place(1.74, 112, 88), clockPlace = Place(1.95, 100, 118);

    static Transform Place(double k, double w, double h)
    {
        MatrixTransform m = new MatrixTransform(k, 0, 0, k, 100 - w * k / 2, 125 - h * k / 2);
        m.Freeze();
        return m;
    }

    public static string FontOf(Kind k) { return k <= Kind.Win95 || k == Kind.Toasters ? "Microsoft Sans Serif" : k == Kind.WinXP ? "Tahoma" : "Segoe UI"; }

    static void Bevel(DrawingContext dc, Rect r, string face, bool sunken)
    {
        dc.DrawRectangle(B(face), null, r);
        Pen hi = L(sunken ? "808080" : "FFFFFF", 0.8), lo = L(sunken ? "FFFFFF" : "404040", 0.8);
        dc.DrawLine(hi, r.TopLeft, r.TopRight);
        dc.DrawLine(hi, r.TopLeft, r.BottomLeft);
        dc.DrawLine(lo, r.BottomLeft, r.BottomRight);
        dc.DrawLine(lo, r.TopRight, r.BottomRight);
    }

    // ---------- What stays still ----------

    public static void Fixed(DrawingContext dc, Theme t)
    {
        Kind k = t.Kind;
        dc.PushTransform(k == Kind.Win31 || k == Kind.Toasters ? clockPlace : place);
        if (k == Kind.Win31) ClockWindow(dc);
        else if (k == Kind.Toasters) SmallWindow(dc, "Flying Toasters");
        else { Frame(dc, box, t); Scenery(dc, k); }
        dc.Pop();
    }

    static void SmallWindow(DrawingContext dc, string title)
    {
        dc.DrawRectangle(B("C0C0C0"), L("000000", 0.9), new Rect(0, 0, 100, 118));
        dc.DrawRectangle(B("000080"), null, new Rect(2, 2, 96, 9.5));
        Bevel(dc, new Rect(2, 2, 9.5, 9.5), "C0C0C0", false);
        dc.DrawRectangle(B("404040"), null, new Rect(4, 6, 5.5, 1.6));
        for (int i = 0; i < 2; i++)
        {
            double x = 79 + i * 9.5, y = 6.8, d = i == 0 ? 1 : -1;
            Bevel(dc, new Rect(x, 2, 9.5, 9.5), "C0C0C0", false);
            dc.DrawGeometry(B("000000"), null, Art.Shape(true, false, new[] { Art.P(x + 2.3, y - 1.4 * d), Art.P(x + 7.2, y - 1.4 * d), Art.P(x + 4.75, y + 1.7 * d) }));
        }
        Pieces.Text(dc, title, "Microsoft Sans Serif", 7, Colors.White, 45, 6.6, true);
        dc.DrawRectangle(B("FFFFFF"), L("000000", 0.6), new Rect(2, 12.5, 96, 103.5));
    }

    static void ClockWindow(DrawingContext dc)
    {
        SmallWindow(dc, "Clock");
        for (int i = 0; i < 60; i++)
        {
            double a = i * Math.PI / 30, x = 50 + 39 * Math.Sin(a), y = 56 - 39 * Math.Cos(a);
            if (i % 5 == 0) Bevel(dc, new Rect(x - 1.8, y - 1.8, 3.6, 3.6), "008080", false);
            else dc.DrawRectangle(B("808080"), null, new Rect(x - 0.5, y - 0.5, 1, 1));
        }
    }

    static void Frame(DrawingContext dc, Rect d, Theme t)
    {
        Kind k = t.Kind;
        Brush face = Art.Solid(t.Light ? Colors.White : C("2B2B2B")), foot = Art.Solid(t.Light ? C("F3F3F3") : C("242424")); // Windows 10 and 11
        string mark = t.Light ? "303030" : "E8E8E8";
        switch (k)
        {
            case Kind.Win95:
                Bevel(dc, d, "C0C0C0", false);
                dc.DrawRectangle(Art.Ramp(0, C("000080"), C("1084D0")), null, new Rect(2, 2, d.Width - 4, 9));
                Bevel(dc, new Rect(d.Right - 10.5, 3, 7.5, 7), "C0C0C0", false);
                Cross(dc, d.Right - 6.8, 6.5, 1.6, "000000", 1);
                break;
            case Kind.WinXP:
                dc.DrawRoundedRectangle(B("0B53E0"), null, d, 4, 4);
                dc.DrawRectangle(B("0B53E0"), null, new Rect(0, d.Bottom - 6, d.Width, 6));
                dc.DrawRoundedRectangle(Art.Ramp(90, C("5A9BFF"), C("0A5BE8"), C("0848C8")), null, new Rect(0, 0, d.Width, 12), 4, 4);
                dc.DrawRectangle(B("ECE9D8"), null, new Rect(1.6, 11.5, d.Width - 3.2, d.Height - 13));
                dc.DrawRoundedRectangle(Art.Ramp(70, C("F2A08A"), C("D8432B")), L("FFFFFF", 0.6), new Rect(d.Right - 11, 2, 8, 7.6), 1.4, 1.4);
                Cross(dc, d.Right - 7, 5.8, 1.7, "FFFFFF", 1);
                break;
            case Kind.WinVista:
            case Kind.Win7:
                bool seven = k == Kind.Win7;
                dc.DrawRoundedRectangle(seven ? Art.Ramp(70, Color.FromArgb(225, 205, 228, 248), Color.FromArgb(215, 130, 178, 220), Color.FromArgb(225, 190, 218, 242)) : Art.Ramp(70, Color.FromArgb(230, 96, 124, 130), Color.FromArgb(230, 15, 25, 28), Color.FromArgb(230, 60, 82, 88)),
                    Art.Line(Color.FromArgb(200, 255, 255, 255), 0.7), d, 3.5, 3.5);
                dc.DrawRectangle(B("FFFFFF"), L(seven ? "6E93B5" : "1A2A2E", 0.5), new Rect(3, 11.5, d.Width - 6, d.Height - 14.5));
                dc.DrawRectangle(B("F0F0F0"), null, new Rect(3.3, d.Bottom - 17, d.Width - 6.6, 13.7));
                dc.DrawRoundedRectangle(Art.Ramp(90, C("E9A08F"), C("C2331D"), C("E0654C")), Art.Line(Color.FromArgb(180, 255, 255, 255), 0.5), new Rect(d.Right - 17, 0, 13, 7), 1.2, 1.2);
                Cross(dc, d.Right - 10.5, 3.5, 1.5, "FFFFFF", 1);
                break;
            case Kind.Win10:
                dc.DrawRectangle(face, Art.Line(t.Accent, 0.7), d);
                Cross(dc, d.Right - 7, 6, 1.9, mark, 0.6);
                break;
            default:
                dc.DrawRoundedRectangle(Art.Solid(Color.FromArgb(36, 0, 20, 60)), null, new Rect(-1, 1.5, d.Width + 2, d.Height + 1.5), 5.5, 5.5);
                dc.DrawRoundedRectangle(face, Art.Line(t.Frame, 0.6), d, 4.5, 4.5);
                dc.DrawRoundedRectangle(foot, null, new Rect(0.6, d.Bottom - 17, d.Width - 1.2, 16.4), 4, 4);
                Cross(dc, d.Right - 7, 6, 1.9, mark, 0.6);
                break;
        }
        bool light = k <= Kind.WinVista;
        Pieces.Text(dc, "Going to sleep", FontOf(k), 6.6, light ? Colors.White : k >= Kind.Win10 ? t.Ink : C("1B1B1B"), 27, 6.2, k <= Kind.WinXP);
    }

    static void Cross(DrawingContext dc, double x, double y, double r, string color, double w)
    {
        dc.DrawLine(L(color, w), Art.P(x - r, y - r), Art.P(x + r, y + r));
        dc.DrawLine(L(color, w), Art.P(x + r, y - r), Art.P(x - r, y + r));
    }

    // Awake on the left, asleep on the right.
    static void Scenery(DrawingContext dc, Kind k)
    {
        bool plain = k == Kind.Win95, flat = k >= Kind.Win10;
        Pen edge = plain ? L("000000", 0.8) : flat ? null : L("B87A10", 0.6);
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4;
            dc.DrawLine(L(plain ? "808000" : "F2A81D", 1.4), Art.P(18 + 8.4 * Math.Cos(a), 28 + 8.4 * Math.Sin(a)), Art.P(18 + 10.6 * Math.Cos(a), 28 + 10.6 * Math.Sin(a)));
        }
        dc.DrawEllipse(plain ? B("FFFF00") : flat ? B("FFB900") : Art.Radial(0.35, 0.3, C("FFF6C8"), C("FFC83A"), C("F09A12")), edge, Art.P(18, 28), 6, 6);
        dc.DrawGeometry(plain ? B("000080") : flat ? B(k == Kind.Win10 ? "0078D7" : "0067C0") : Art.Ramp(60, C("9CC4F2"), C("3B6FC0")), plain ? L("000000", 0.8) : flat ? null : L("27508F", 0.6),
            Art.Path("M96,19 A9.5,9.5 0 1 0 103.5,32 A8,8 0 0 1 96,19 Z"));
    }

    // ---------- What changes ----------

    public static void Moving(DrawingContext dc, Scene s)
    {
        Kind k = s.Theme.Kind;
        double done = s.Active ? s.Progress : 0;
        Color ink = k >= Kind.Win10 ? s.Theme.Ink : C("1B1B1B");
        bool blink = s.Flowing && Art.Frac(s.Phase * 1.3) < 0.5;
        dc.PushTransform(k == Kind.Win31 || k == Kind.Toasters ? clockPlace : place);
        if (s.Boom >= 0) Finished(dc, s, k);
        else if (k == Kind.Toasters || s.Saver) Toasters.Fly(dc, s, Countdown.Format(s.Left), done);
        else if (k == Kind.Win31) Clock(dc, s, done, blink);
        else
        {
            string font = FontOf(k);
            for (int i = 0; i < 3 && s.Active; i++) // Zs drift across, like files being copied
            {
                double u = Art.Frac((s.Flowing ? s.Phase * 0.28 : 0.15) + i / 3.0), fade = Math.Min(1, Math.Min(u, 1 - u) * 6);
                dc.PushOpacity(fade);
                Pieces.Text(dc, "Z", font, 6 + 5 * u, k == Kind.Win95 ? Colors.Black : C("3B6FC0"), 30 + 56 * u, 30 - 11 * Math.Sin(Math.PI * u), true);
                dc.Pop();
            }
            Pieces.Text(dc, Countdown.Format(s.Left) + (s.Active ? " left" : ""), font, 9, s.Alarm ? k >= Kind.Win10 && !s.Theme.Light ? C("FF99A4") : C("C42B1C") : ink, 56, 47, k <= Kind.WinXP);
            Bar(dc, s, k, done, blink);
            Pieces.Text(dc, Math.Floor(done * 100) + "% asleep", font, 6, Art.Alpha(ink, 0.75), 56, 78.5, false);
        }
        dc.Pop();
    }

    static void Bar(DrawingContext dc, Scene s, Kind k, double done, bool blink)
    {
        Rect r = new Rect(8, 56, 96, k == Kind.Win10 ? 7 : k == Kind.Win11 ? 4 : 10);
        double w = (r.Width - 2) * done;
        int blocks = (int)Math.Ceiling(done * 15.5);
        switch (k)
        {
            case Kind.Win95:
                Bevel(dc, r, "C0C0C0", true);
                for (int i = 0; i < blocks; i++) dc.DrawRectangle(B(s.Alarm && blink ? "FF0000" : "000080"), null, new Rect(r.X + 1.4 + i * 6, r.Y + 1.6, 5, r.Height - 3));
                break;
            case Kind.WinXP:
                dc.DrawRoundedRectangle(B("FFFFFF"), L("686868", 0.8), r, 1.8, 1.8);
                for (int i = 0; i < blocks; i++)
                    dc.DrawRoundedRectangle(s.Alarm ? Art.Ramp(90, C("F6B3A6"), C("D8432B"), C("F6B3A6")) : Art.Ramp(90, C("C8F5C0"), C("2FC42F"), C("BDF0B4")), null, new Rect(r.X + 1.6 + i * 6, r.Y + 1.5, 4.9, r.Height - 3), 0.6, 0.6);
                break;
            case Kind.WinVista:
            case Kind.Win7:
                dc.DrawRoundedRectangle(Art.Ramp(90, C("F4F4F4"), C("D2D2D2"), C("EAEAEA")), L("9A9A9A", 0.6), r, 1.8, 1.8);
                if (w <= 1) break;
                Rect f = new Rect(r.X + 1, r.Y + 1, w, r.Height - 2);
                dc.DrawRoundedRectangle(s.Alarm ? Art.Ramp(90, C("FFB4A8"), C("E0321C"), C("FF6A50")) : Art.Ramp(90, C("B6F5B0"), C("10B32A"), C("4CE05C")), null, f, 1.2, 1.2);
                if (!s.Flowing) break;
                dc.PushClip(new RectangleGeometry(f));
                dc.DrawRectangle(Art.Ramp(0, Color.FromArgb(0, 255, 255, 255), Color.FromArgb(190, 255, 255, 255), Color.FromArgb(0, 255, 255, 255)), null, new Rect(r.X - 40 + (r.Width + 50) * Art.Frac(s.Phase * 0.45), r.Y, 34, r.Height));
                dc.Pop();
                break;
            default:
                double round = k == Kind.Win11 ? 2 : 0;
                dc.DrawRoundedRectangle(Art.Solid(Art.Alpha(s.Theme.Ink, 0.22)), null, r, round, round);
                if (w > 0.5) dc.DrawRoundedRectangle(s.Alarm ? B("C42B1C") : Art.Solid(s.Theme.Accent), null, new Rect(r.X, r.Y, Math.Max(round * 2, r.Width * done), r.Height), round, round);
                break;
        }
    }

    static void Clock(DrawingContext dc, Scene s, double done, bool blink)
    {
        Point c = Art.P(50, 56);
        double sec = Math.Ceiling(s.Left.TotalSeconds), tick = sec / 60 * Math.PI * 2;
        Hand(dc, c, sec / 43200, 22, 6);
        Hand(dc, c, sec / 3600, 34, 4.6);
        dc.DrawLine(L(s.Alarm ? "FF0000" : "808080", 1), c, Art.P(c.X + 35 * Math.Sin(tick), c.Y - 35 * Math.Cos(tick)));
        Rect bar = new Rect(8, 101, 84, 11);
        dc.DrawRectangle(B("FFFFFF"), L("000000", 0.8), bar);
        Rect fill = new Rect(bar.X + 0.5, bar.Y + 0.5, (bar.Width - 1) * done, bar.Height - 1);
        dc.DrawRectangle(B(s.Alarm && blink ? "FF0000" : "000080"), null, fill);
        string pct = Math.Floor(done * 100) + "%";
        Pieces.Text(dc, pct, "Microsoft Sans Serif", 7.5, Colors.Black, 50, bar.Y + 5.6, false);
        dc.PushClip(new RectangleGeometry(fill));
        Pieces.Text(dc, pct, "Microsoft Sans Serif", 7.5, Colors.White, 50, bar.Y + 5.6, false);
        dc.Pop();
    }

    static void Hand(DrawingContext dc, Point c, double turns, double length, double width)
    {
        double a = turns * Math.PI * 2;
        Vector f = new Vector(Math.Sin(a), -Math.Cos(a)), side = new Vector(-f.Y, f.X);
        dc.DrawGeometry(B("008080"), L("000000", 0.5), Art.Shape(true, false, new[] { c + f * length, c + side * width / 2, c - f * 6, c - side * width / 2 }));
    }

    static void Finished(DrawingContext dc, Scene s, Kind k)
    {
        bool old = k == Kind.Win31 || k == Kind.Toasters; // the toasters come out for these
        Rect r = old ? new Rect(2.5, 13, 95, 102.5) : new Rect(k == Kind.Win95 ? 2 : 3, 12, k == Kind.Win95 ? 108 : 106, k == Kind.Win95 ? 74 : 73);
        dc.PushOpacity(Art.Clamp(Math.Min(s.Boom * 8, (1 - s.Boom) * 6)));
        if (old) Toasters.Fly(dc, s, null, 0.6);
        else dc.DrawRectangle(k <= Kind.Win95 ? B("000000") : k == Kind.WinXP ? Art.Ramp(20, C("5A7EDC"), C("003399")) : B(k == Kind.Win11 ? "0A2A55" : "0B1A2C"), null, r);
        double x = r.X + r.Width / 2, y = r.Y + r.Height / 2;
        if (old || k == Kind.Win95)
        {
            if (old) dc.DrawRectangle(Art.Solid(Color.FromArgb(190, 0, 0, 0)), null, new Rect(r.X, y - 14, r.Width, 28));
            Pieces.Text(dc, "It's now safe to", "Consolas", 9, C("FF9A2E"), x, y - 6, true);
            Pieces.Text(dc, "go to bed.", "Consolas", 9, C("FF9A2E"), x, y + 6, true);
        }
        else Pieces.Text(dc, "Good night", k == Kind.WinXP ? "Tahoma" : "Segoe UI Light", 15, Colors.White, x, y, false);
        dc.Pop();
    }
}
