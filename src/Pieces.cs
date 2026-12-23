// The artwork. Everything is drawn in a 200 x 250 box. DrawFixed holds the parts that never move.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

public static class Pieces
{
    static readonly Point[] fuse = BuildFuse();

    public static void DrawFixed(DrawingContext dc, Theme t)
    {
        switch (t.Kind)
        {
            case Kind.Sundial: SundialFixed(dc, t); break;
            case Kind.Candle: CandleFixed(dc, t); break;
            case Kind.Alarm: AlarmFixed(dc, t); break;
            case Kind.Dynamite: DynamiteFixed(dc, t); break;
            case Kind.Liquid: LiquidFixed(dc, t); break;
            case Kind.Living: LivingFixed(dc, t); break;
            case Kind.Bone: BoneFixed(dc, t); break;
        }
    }

    public static void DrawMoving(DrawingContext dc, Scene s, Drawing body)
    {
        switch (s.Theme.Kind)
        {
            case Kind.Hourglass: HourglassArt.Paint(dc, s); break;
            case Kind.Sundial: Sundial(dc, s); break;
            case Kind.Candle: Candle(dc, s); break;
            case Kind.Alarm: Alarm(dc, s); break;
            case Kind.Dynamite: Dynamite(dc, s, body); break;
            case Kind.Orbs: Orbs(dc, s); break;
            case Kind.Liquid: Liquid(dc, s); break;
            case Kind.Living: Living(dc, s); break;
            case Kind.Bone: Bone(dc, s); break;
        }
    }

    // ---------- Sundial: the sun crosses the sky and the shadow sweeps the dial ----------

    static void SundialFixed(DrawingContext dc, Theme t)
    {
        Brush stone = Art.Ramp(0, t.SandDark, t.Sand, Art.Light(t.Sand, 0.3), t.Sand, Art.Dark(t.SandDark, 0.25));
        dc.DrawGeometry(stone, null, Art.Path("M76,196 L124,196 L118,214 L132,240 L68,240 L82,214 Z"));
        dc.DrawRoundedRectangle(stone, Art.Line(Art.Dark(t.SandDark, 0.4), 0.8), new Rect(56, 236, 88, 11), 2, 2);
        dc.DrawEllipse(Art.Ramp(0, Art.Dark(t.SandDark, 0.35), t.SandDark, Art.Dark(t.SandDark, 0.5)), null, Art.P(100, 178), 92, 44);
        dc.DrawEllipse(stone, null, Art.P(100, 167), 92, 44);
        dc.DrawEllipse(Art.Radial(0.4, 0.3, Art.Light(t.Sand, 0.35), t.Sand, Art.Dark(t.Sand, 0.12)), Art.Line(Art.Dark(t.SandDark, 0.25), 1.2), Art.P(100, 167), 84, 39);
        dc.DrawEllipse(null, Art.Line(Art.Alpha(t.FrameDark, 0.6), 0.8), Art.P(100, 167), 58, 27);
        string[] numerals = { "VI", "VII", "VIII", "IX", "X", "XI", "XII", "I", "II", "III", "IV", "V", "VI" };
        for (int i = 0; i <= 12; i++)
        {
            double a = Math.PI * i / 12;
            double c = Math.Cos(a), n = Math.Sin(a);
            dc.DrawLine(Art.Line(t.FrameDark, i % 3 == 0 ? 1.6 : 0.9), Art.P(100 - c * 53, 167 + n * 24.5), Art.P(100 - c * 60, 167 + n * 28));
            Text(dc, numerals[i], t.Font, 8.5, t.FrameDark, 100 - c * 71, 167 + n * 33, true);
        }
    }

    static void Sundial(DrawingContext dc, Scene s)
    {
        Theme t = s.Theme;
        double p = 0.03 + 0.94 * s.Progress;
        double c = Math.Cos(Math.PI * p), h = Math.Sin(Math.PI * p) * (0.4 + 0.6 * s.Intro);
        double x = 100 - 84 * c, y = 112 - 84 * h;
        Color sun = Art.Mix(Color.FromRgb(255, 106, 44), Color.FromRgb(255, 226, 120), Math.Min(1, h * 1.4));
        if (s.Alarm) sun = Color.FromRgb(255, 80, 50);
        Art.Glow(dc, x, y, 52, sun, 0.75);
        for (int i = 0; i < 12; i++)
        {
            double a = i * Math.PI / 6 + s.Phase * 0.12;
            double r = 21 + 2.5 * Math.Sin(s.Phase * 1.6 + i * 2);
            dc.DrawLine(Art.Line(Art.Alpha(sun, 0.85), 2), Art.P(x + 16 * Math.Cos(a), y + 16 * Math.Sin(a)), Art.P(x + r * Math.Cos(a), y + r * Math.Sin(a)));
        }
        dc.DrawEllipse(Art.Radial(0.4, 0.35, Art.Light(sun, 0.7), sun), null, Art.P(x, y), 12.5, 12.5);

        Point tip = Art.P(100 + 80 * c, 167 + 34 * Math.Max(0.1, h));
        Vector side = new Vector(-(tip.Y - 163), tip.X - 100);
        side.Normalize();
        Color shade = Art.Alpha(Color.FromRgb(40, 24, 14), 0.30 + 0.35 * h);
        dc.DrawGeometry(Art.Solid(shade), null, Art.Shape(true, false, new[] { Art.P(100, 163) + side * 5, tip + side * 1.2, tip - side * 1.2, Art.P(100, 163) - side * 5 }));

        dc.DrawGeometry(Art.Ramp(0, t.FrameDark, t.Frame, Art.Light(t.Frame, 0.5), t.FrameDark), Art.Line(t.FrameDark, 0.8), Art.Path("M92,167 L99,104 L102,104 L111,160 Q101,170 92,167 Z"));
        dc.DrawEllipse(Art.Solid(Art.Light(t.Frame, 0.4)), null, Art.P(100.5, 104), 3, 3);
    }

    // ---------- Candle: burns down past its hour rings ----------

    static void CandleFixed(DrawingContext dc, Theme t)
    {
        Brush brass = Art.Ramp(0, t.FrameDark, t.Frame, Art.Light(t.Frame, 0.55), t.Frame, t.FrameDark);
        dc.DrawEllipse(null, new Pen(brass, 6), Art.P(166, 222), 14, 13);
        dc.DrawEllipse(Art.Solid(t.FrameDark), null, Art.P(100, 233), 68, 13);
        dc.DrawEllipse(brass, null, Art.P(100, 228), 68, 13);
        dc.DrawEllipse(Art.Radial(0.5, 0.2, t.FrameDark, t.Frame), null, Art.P(100, 226), 57, 9);
    }

    static void Candle(DrawingContext dc, Scene s)
    {
        Theme t = s.Theme;
        double top = Art.Lerp(82, 201, s.Progress);
        Brush wax = Art.Ramp(0, t.SandDark, t.Sand, Art.Light(t.Sand, 0.6), t.Sand, Art.Dark(t.SandDark, 0.2));
        dc.DrawEllipse(Art.Solid(Art.Dark(t.SandDark, 0.2)), null, Art.P(100, 226), 32 + 14 * s.Progress, 6 + 2 * s.Progress); // melted wax
        dc.DrawGeometry(wax, null, Art.Path(string.Format(CultureInfo.InvariantCulture, "M72,{0:0.##} V220 A28,7 0 0 0 128,220 V{0:0.##} Z", top)));
        for (int i = 1; i <= 8; i++)
        {
            double y = Art.Lerp(82, 201, i / 9.0) + 6;
            if (y > top + 10) dc.DrawGeometry(null, Art.Line(Art.Alpha(t.FrameDark, 0.35), 1), Art.Path(string.Format(CultureInfo.InvariantCulture, "M72.5,{0:0.##} A28,7 0 0 0 127.5,{0:0.##}", y)));
        }
        for (int i = 0; i < 5; i++) // drips
        {
            double x = 76 + 11.5 * i, len = Math.Min((14 + 34 * Art.Noise(i + 9)) * Math.Min(1, 0.35 + s.Progress * 5), 218 - top);
            if (len > 3) dc.DrawRoundedRectangle(Art.Ramp(0, t.Sand, Art.Light(t.Sand, 0.8), t.SandDark), null, new Rect(x - 3, top, 6.5, len), 3.2, 3.2);
        }
        dc.DrawEllipse(Art.Solid(Art.Light(t.Sand, s.Active ? 0.75 : 0.35)), null, Art.P(100, top), 28, 7);
        dc.DrawEllipse(Art.Solid(Art.Mix(t.Sand, t.Accent, s.Active ? 0.45 : 0.1)), null, Art.P(100, top + 0.8), 19, 4.4);
        dc.DrawLine(Art.Line(Color.FromRgb(50, 32, 24), 2.4), Art.P(100, top + 1), Art.P(101, top - 11));
        if (!s.Active && s.Boom < 0) return;
        if (s.Boom >= 0) // blown out: a curl of smoke
        {
            for (int i = 0; i < 14; i++)
            {
                double u = i / 14.0, rise = u * 80 * Math.Min(1, s.Boom * 2);
                dc.DrawEllipse(Art.Solid(Art.Alpha(Colors.White, 0.22 * (1 - u) * (1 - s.Boom))), null, Art.P(101 + 9 * u * Math.Sin(u * 7 + s.Phase * 2), top - 12 - rise), 3 + 6 * u, 3 + 6 * u);
            }
            return;
        }
        double wind = s.Flowing ? Math.Sin(s.Phase * 7.3) * 1.6 + Math.Sin(s.Phase * 12.7) * 1.1 : 0;
        double tall = (s.Alarm ? 30 + 9 * Math.Sin(s.Phase * 19) : 46 + (s.Flowing ? 3 * Math.Sin(s.Phase * 9.1) : 0)) * s.Intro;
        double fy = top - 6;
        Art.Glow(dc, 100, fy - 20, 88, Color.FromRgb(255, 170, 70), 0.55 + 0.05 * Math.Sin(s.Phase * 11));
        Flame(dc, 101, fy, 11 * s.Intro, tall, wind * 2.4, Color.FromRgb(255, 120, 30), Color.FromRgb(255, 214, 90));
        Flame(dc, 101, fy, 6.5 * s.Intro, tall * 0.62, wind, Color.FromRgb(255, 220, 120), Colors.White);
        Art.Glow(dc, 101, fy - 1, 8, Color.FromRgb(80, 130, 255), 0.7);
    }

    static void Flame(DrawingContext dc, double x, double y, double w, double h, double sway, Color low, Color high)
    {
        if (h < 1) return;
        StreamGeometry g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open())
        {
            c.BeginFigure(Art.P(x, y), true, true);
            c.BezierTo(Art.P(x - w * 1.5, y - h * 0.12), Art.P(x - w * 0.8, y - h * 0.55), Art.P(x + sway, y - h), true, true);
            c.BezierTo(Art.P(x + w * 0.8, y - h * 0.55), Art.P(x + w * 1.5, y - h * 0.12), Art.P(x, y), true, true);
        }
        g.Freeze();
        dc.DrawGeometry(Art.Ramp(90, Art.Alpha(low, 0.7), high, low), null, g);
    }

    // ---------- 1980s alarm clock: real digits, synthwave sunset ----------

    static void AlarmFixed(DrawingContext dc, Theme t)
    {
        GeometryGroup bands = new GeometryGroup(); // the sunset, sliced by gaps that widen downwards
        double y = 14;
        for (int i = 0; y < 128; i++)
        {
            double h = i < 1 ? 52 : 11 - i * 0.8;
            bands.Children.Add(new RectangleGeometry(new Rect(20, y, 160, h)));
            y += h + 1.5 + i * 0.6;
        }
        dc.PushClip(bands);
        dc.DrawEllipse(Art.Ramp(90, Color.FromRgb(255, 225, 90), Color.FromRgb(255, 120, 80), t.Accent, t.Accent2), null, Art.P(100, 76), 62, 62);
        dc.Pop();
        dc.DrawRectangle(Art.Ramp(90, Art.Alpha(t.Accent2, 0.5), Art.Alpha(t.Bottom, 0.0)), null, new Rect(4, 186, 192, 62));
        for (int i = -8; i <= 8; i++) dc.DrawLine(Art.Line(Art.Alpha(t.Accent, 0.6), 0.9), Art.P(100 + i * 11, 186), Art.P(Math.Max(4, Math.Min(196, 100 + i * 30)), i == 0 || Math.Abs(i * 30) <= 96 ? 248 : 186 + 62 * (96 - Math.Abs(i) * 11) / (Math.Abs(i) * 19.0)));

        dc.DrawRoundedRectangle(Art.Ramp(90, Color.FromRgb(120, 120, 125), Color.FromRgb(50, 50, 55)), null, new Rect(62, 94, 76, 12), 4, 4);
        foreach (double bx in new[] { 24.0, 40, 148, 164 }) dc.DrawRoundedRectangle(Art.Solid(Color.FromRgb(70, 70, 76)), null, new Rect(bx, 97, 12, 9), 2, 2);
        dc.DrawRoundedRectangle(Art.Ramp(90, Art.Light(t.Frame, 0.15), t.Frame, t.FrameDark), Art.Line(Art.Dark(t.FrameDark, 0.4), 1), new Rect(5, 102, 190, 90), 7, 7);
        for (int i = 0; i < 9; i++) // wood grain
            dc.DrawGeometry(null, Art.Line(Art.Alpha(t.FrameDark, 0.55), 0.8), Art.Path(string.Format(CultureInfo.InvariantCulture, "M8,{0} C50,{1} 120,{2} 192,{0}", 107 + i * 10, 104 + i * 10, 112 + i * 10)));
        dc.DrawRoundedRectangle(Art.Solid(Color.FromRgb(18, 14, 16)), Art.Line(Color.FromRgb(90, 86, 90), 1), new Rect(13, 110, 174, 66), 4, 4);
        dc.DrawRoundedRectangle(Art.Ramp(90, Color.FromRgb(52, 6, 8), Color.FromRgb(28, 2, 4)), null, new Rect(17, 114, 166, 50), 3, 3);
        Text(dc, "S L E E P - O - M A T I C", "Consolas", 6.5, Color.FromRgb(190, 180, 170), 100, 183.5, true);
    }

    static void Alarm(DrawingContext dc, Scene s)
    {
        for (int i = 0; i < 6; i++) // the floor scrolls toward you
        {
            double u = Art.Frac(i / 6.0 + s.Phase * 0.12), y = 192 + 56 * u * u;
            dc.DrawLine(Art.Line(Art.Alpha(s.Theme.Accent, 0.65 * u), 0.9), Art.P(4, y), Art.P(196, y));
        }
        int left = (int)Math.Ceiling(s.Left.TotalSeconds);
        string text = left >= 86400
            ? (left / 86400) + "d" + (left / 3600 % 24).ToString("00")
            : (left / 3600) + ":" + (left / 60 % 60).ToString("00");
        bool on = !s.Alarm || Art.Frac(s.Phase * 1.6) < 0.6;
        if (s.Boom >= 0) { text = "0:00"; on = Art.Frac(s.Phase * 4) < 0.5; }
        bool small = left < 86400 && s.Boom < 0;
        double width = 0;
        foreach (char c in text) width += c == ':' ? 9 : 25;
        double x = small ? 151 - width : 178 - width;
        if (text.Length > 5) x = Math.Max(20, x);
        foreach (char c in text)
        {
            bool lit = on && (c != ':' || !s.Flowing || Art.Frac(s.Phase) < 0.6);
            Digit(dc, s.Theme, c, x, 121, 17, 36, lit);
            x += c == ':' ? 9 : 25;
        }
        if (small)
        {
            string secs = (left % 60).ToString("00");
            Digit(dc, s.Theme, secs[0], 153, 137, 9.5, 20, on);
            Digit(dc, s.Theme, secs[1], 167, 137, 9.5, 20, on);
        }
        int bright = (int)Math.Ceiling(24 * (1 - s.Progress));
        for (int i = 0; i < 24; i++)
            dc.DrawRectangle(Art.Solid(i < bright && on ? Color.FromRgb(255, 176, 46) : Color.FromRgb(60, 40, 16)), null, new Rect(19 + i * 6.8, 168.5, 5, 3.2));
    }

    static void Digit(DrawingContext dc, Theme t, char c, double x, double y, double w, double h, bool lit)
    {
        Color red = t.Sand;
        if (c == ':')
        {
            Brush dot = Art.Solid(lit ? red : Art.Alpha(red, 0.12));
            dc.DrawEllipse(dot, null, Art.P(x + 2, y + h * 0.3), 2.2, 2.2);
            dc.DrawEllipse(dot, null, Art.P(x + 2, y + h * 0.7), 2.2, 2.2);
            return;
        }
        // Segments: top, upper right, lower right, bottom, lower left, upper left, middle
        int[] map = { 63, 6, 91, 79, 102, 109, 125, 7, 127, 111 };
        int bits = c == 'd' ? 94 : map[c - '0'];
        double g = w * 0.10, m = y + h / 2, sx = 0.06 * w;
        Point[] from = { Art.P(x + g, y), Art.P(x + w, y + g), Art.P(x + w, m + g), Art.P(x + g, y + h), Art.P(x, m + g), Art.P(x, y + g), Art.P(x + g, m) };
        Point[] to = { Art.P(x + w - g, y), Art.P(x + w, m - g), Art.P(x + w, y + h - g), Art.P(x + w - g, y + h), Art.P(x, y + h - g), Art.P(x, m - g), Art.P(x + w - g, m) };
        double thick = w * 0.19;
        Pen off = Art.Line(Art.Alpha(red, 0.10), thick), core = Art.Line(red, thick), halo = Art.Line(Art.Alpha(red, 0.22), thick * 2.4), hot = Art.Line(Art.Light(red, 0.5), thick * 0.35);
        dc.PushTransform(new SkewTransform(-5, 0, x, y + h));
        for (int i = 0; i < 7; i++)
        {
            if (!lit || (bits >> i & 1) == 0) { dc.DrawLine(off, from[i], to[i]); continue; }
            dc.DrawLine(halo, from[i], to[i]);
            dc.DrawLine(core, from[i], to[i]);
            dc.DrawLine(hot, from[i], to[i]);
        }
        dc.Pop();
    }

    // ---------- Cartoon TNT: the spark follows the wire ----------

    static Point[] BuildFuse()
    {
        Point[] k = { Art.P(182, 44), Art.P(150, 16), Art.P(104, 34), Art.P(62, 12), Art.P(18, 34), Art.P(30, 74), Art.P(78, 62), Art.P(126, 60), Art.P(180, 76), Art.P(178, 116), Art.P(132, 110), Art.P(100, 116), Art.P(100, 150) };
        PathGeometry flat = PathGeometry.CreateFromGeometry(Art.Shape(false, true, k));
        Point[] pts = new Point[241];
        for (int i = 0; i <= 240; i++) // evenly spaced along the length
        {
            Point tangent;
            flat.GetPointAtFractionLength(i / 240.0, out pts[i], out tangent);
        }
        return pts;
    }

    static void DynamiteFixed(DrawingContext dc, Theme t)
    {
        Color ink = Color.FromRgb(38, 16, 8);
        Pen outline = Art.Line(ink, 2.6);
        dc.DrawEllipse(Art.Solid(Art.Alpha(Colors.Black, 0.3)), null, Art.P(100, 240), 66, 8);
        Brush red = Art.Ramp(0, t.SandDark, t.Sand, Art.Light(t.Sand, 0.45), t.Sand, t.SandDark);
        foreach (double x in new[] { 46.0, 118, 82 })
        {
            double y = x == 82 ? 150 : 156;
            dc.DrawRoundedRectangle(red, outline, new Rect(x, y, 36, 86), 5, 5);
            dc.DrawEllipse(Art.Solid(t.Frame), outline, Art.P(x + 18, y + 3), 18, 6.5);
        }
        foreach (double y in new[] { 172.0, 218 }) dc.DrawRoundedRectangle(Art.Ramp(90, Color.FromRgb(80, 80, 84), Color.FromRgb(24, 24, 26)), outline, new Rect(42, y, 116, 9), 3, 3);
        dc.PushTransform(new RotateTransform(-4, 100, 200));
        dc.DrawRoundedRectangle(Art.Solid(Color.FromRgb(255, 244, 214)), outline, new Rect(60, 184, 80, 31), 3, 3);
        Text(dc, "TNT", "Impact", 29, ink, 100, 199.5, false);
        dc.Pop();
    }

    static void Dynamite(DrawingContext dc, Scene s, Drawing body)
    {
        Theme t = s.Theme;
        if (s.Boom >= 0) { Explosion(dc, s, body); return; }
        double shake = s.Alarm && s.Flowing ? 1.8 : 0;
        dc.PushTransform(new TranslateTransform(shake * Math.Sin(s.Phase * 47), shake * Math.Sin(s.Phase * 61)));
        dc.DrawDrawing(body);
        int at = (int)Math.Round(240 * s.Progress);
        if (at > 2)
        {
            Pen ash = new Pen(Art.Solid(Art.Alpha(Color.FromRgb(40, 24, 16), 0.45)), 2);
            ash.DashStyle = new DashStyle(new[] { 0.5, 2.5 }, 0);
            ash.DashCap = PenLineCap.Round;
            dc.DrawGeometry(null, ash, Art.Shape(false, false, new ArraySegment<Point>(fuse, 0, at)));
        }
        if (at < 239)
        {
            Geometry cord = Art.Shape(false, false, new ArraySegment<Point>(fuse, at, 241 - at));
            dc.DrawGeometry(null, Art.Line(Color.FromRgb(38, 16, 8), 6.4), cord);
            dc.DrawGeometry(null, Art.Line(t.Frame, 3.8), cord);
            Pen twist = new Pen(Art.Solid(Art.Alpha(Color.FromRgb(110, 70, 34), 0.8)), 3.8);
            twist.DashStyle = new DashStyle(new[] { 0.35, 1.2 }, 0);
            dc.DrawGeometry(null, twist, cord);
        }
        if (s.Active)
        {
            Point p = fuse[Math.Min(240, at)];
            double grow = s.Intro * (s.Alarm ? 1.35 : 1);
            Art.Glow(dc, p.X, p.Y, 30 * grow, Color.FromRgb(255, 190, 60), 0.9);
            int tick = (int)(s.Phase * 14);
            for (int i = 0; i < 11; i++)
            {
                double a = i * 0.571 + Art.Noise(tick + i) * 0.5, r = (9 + 13 * Art.Noise(tick * 3 + i)) * grow;
                dc.DrawLine(Art.Line(i % 2 == 0 ? Color.FromRgb(255, 240, 150) : Color.FromRgb(255, 140, 30), 1.9), Art.P(p.X + 4 * Math.Cos(a), p.Y + 4 * Math.Sin(a)), Art.P(p.X + r * Math.Cos(a), p.Y + r * Math.Sin(a)));
            }
            dc.DrawEllipse(Art.Solid(Colors.White), null, p, 4.2 * grow, 4.2 * grow);
        }
        dc.Pop();
    }

    static void Explosion(DrawingContext dc, Scene s, Drawing body)
    {
        double b = s.Boom, size = Math.Min(1, b * 7) * (1 + 0.05 * Math.Sin(s.Phase * 30));
        double fade = Art.Clamp((1 - b) * 3);
        if (b > 0.7) { dc.PushOpacity(1 - fade); dc.DrawDrawing(body); dc.Pop(); }
        dc.PushOpacity(fade);
        Color[] c = { Color.FromRgb(214, 39, 24), Color.FromRgb(255, 140, 30), Color.FromRgb(255, 224, 70), Color.FromRgb(255, 252, 226) };
        for (int k = 0; k < 4; k++)
        {
            List<Point> star = new List<Point>();
            for (int i = 0; i < 32; i++)
            {
                double a = i * Math.PI / 16 + k * 0.1, r = size * (i % 2 == 0 ? 108 : 70 + 12 * Art.Noise(i)) * (1 - k * 0.2);
                star.Add(Art.P(100 + r * Math.Cos(a), 125 + r * Math.Sin(a)));
            }
            dc.DrawGeometry(Art.Solid(c[k]), k == 0 ? Art.Line(Color.FromRgb(38, 16, 8), 3) : null, Art.Shape(true, false, star));
        }
        dc.PushTransform(new RotateTransform(-9, 100, 125));
        Text(dc, "BOOM!", "Impact", Math.Max(1, 40 * size), Color.FromRgb(190, 24, 14), 100, 125, false);
        dc.Pop();
        dc.Pop();
    }

    // ---------- Glowing orbs: twelve lights around a core, going out one at a time ----------

    static void Orbs(DrawingContext dc, Scene s)
    {
        Theme t = s.Theme;
        double lit = 12 * (1 - s.Progress) * s.Intro, beat = 0.5 + 0.5 * Math.Sin(s.Phase * (s.Alarm ? 9 : 2));
        Color core = s.Alarm ? Color.FromRgb(255, 90, 90) : t.Accent2;
        dc.DrawEllipse(null, Art.Line(Art.Alpha(t.Frame, 0.25), 1), Art.P(100, 125), 76, 76);
        for (int i = 0; i < 3; i++)
        {
            dc.PushTransform(new RotateTransform(i * 60 + s.Phase * (14 + 6 * i), 100, 125));
            dc.DrawEllipse(null, Art.Line(Art.Alpha(t.Accent, 0.45), 1.2), Art.P(100, 125), 44, 15 + 4 * Math.Sin(s.Phase * 0.7 + i));
            dc.Pop();
        }
        for (int i = 0; i < 12; i++)
        {
            double a = -Math.PI / 2 + i * Math.PI / 6 + s.Phase * 0.10, power = Art.Clamp(lit - i);
            double x = 100 + 76 * Math.Cos(a), y = 125 + 76 * Math.Sin(a);
            dc.DrawEllipse(Art.Solid(Art.Alpha(t.FrameDark, 0.8)), Art.Line(Art.Alpha(t.Frame, 0.6), 1), Art.P(x, y), 7, 7);
            if (power <= 0) continue;
            double mid = 0.5 + 0.12 * Math.Sin(s.Phase * 2.3 + i * 1.7);
            Point bend = Art.P(100 + 76 * mid * Math.Cos(a + 0.35), 125 + 76 * mid * Math.Sin(a + 0.35));
            dc.DrawGeometry(null, Art.Line(Art.Alpha(t.Accent, 0.35 * power), 1), Art.Shape(false, true, new[] { Art.P(100, 125), bend, Art.P(x, y) }));
            Color c = Art.Mix(t.Accent, t.Accent2, i / 11.0);
            Art.Glow(dc, x, y, 24, c, power * (0.75 + 0.15 * Math.Sin(s.Phase * 3 + i)));
            dc.DrawEllipse(Art.Radial(0.35, 0.3, Colors.White, Art.Light(c, 0.35), c), null, Art.P(x, y), 4 + 5 * power, 4 + 5 * power);
        }
        double r = 21 + 2.5 * beat + (s.Boom >= 0 ? 60 * s.Boom : 0), fade = s.Boom >= 0 ? 1 - s.Boom : 1;
        Art.Glow(dc, 100, 125, r * 2.3, core, (0.6 + 0.3 * beat) * fade);
        dc.DrawEllipse(Art.Radial(0.35, 0.3, Art.Alpha(Colors.White, fade), Art.Alpha(t.Accent, 0.95 * fade), Art.Alpha(core, 0.9 * fade), Art.Alpha(t.SandDark, 0.55 * fade)), null, Art.P(100, 125), r, r);
    }

    // ---------- Liquid metal: a floating blob drains into the pool below ----------

    static void LiquidFixed(DrawingContext dc, Theme t)
    {
        Brush steel = Art.Ramp(0, t.FrameDark, t.Frame, Colors.White, t.Frame, t.FrameDark);
        dc.DrawGeometry(null, new Pen(steel, 3.5), Art.Path("M26,36 A92,106 0 0 0 26,214"));
        dc.DrawGeometry(null, new Pen(steel, 3.5), Art.Path("M174,36 A92,106 0 0 1 174,214"));
        dc.DrawEllipse(Art.Solid(t.FrameDark), null, Art.P(100, 238), 76, 10);
        dc.DrawEllipse(steel, null, Art.P(100, 234), 76, 10);
        dc.DrawEllipse(Art.Solid(Color.FromRgb(20, 26, 32)), null, Art.P(100, 233), 66, 7);
    }

    static Brush Chrome()
    {
        return Art.Ramp(78, Color.FromRgb(250, 253, 255), Color.FromRgb(196, 212, 226), Color.FromRgb(98, 118, 138), Color.FromRgb(22, 28, 36),
            Color.FromRgb(206, 222, 234), Color.FromRgb(255, 255, 255), Color.FromRgb(120, 140, 158), Color.FromRgb(34, 42, 52), Color.FromRgb(168, 188, 204));
    }

    static void Blob(DrawingContext dc, double x, double y, double rx, double ry, double phase, double drip)
    {
        if (rx < 0.6) return;
        List<Point> pts = new List<Point>();
        for (int i = 0; i < 40; i++)
        {
            double a = i * Math.PI / 20, d = a - Math.PI / 2;
            double r = 1 + Math.Min(1, ry / rx) * (0.035 * Math.Sin(3 * a + phase * 2) + 0.025 * Math.Sin(5 * a - phase * 1.6)) + drip * Math.Exp(-d * d / 0.035);
            pts.Add(Art.P(x + rx * r * Math.Cos(a), y + ry * r * Math.Sin(a)));
        }
        dc.DrawGeometry(Chrome(), Art.Line(Art.Alpha(Colors.White, 0.35), 0.8), Art.Shape(true, true, pts));
        dc.PushTransform(new RotateTransform(-28, x - rx * 0.38, y - ry * 0.48));
        dc.DrawEllipse(Art.Radial(0.5, 0.5, Art.Alpha(Colors.White, 0.95), Art.Alpha(Colors.White, 0)), null, Art.P(x - rx * 0.38, y - ry * 0.48), rx * 0.34, ry * 0.18);
        dc.Pop();
    }

    static void Liquid(DrawingContext dc, Scene s)
    {
        double p = s.Progress, up = 50 * Math.Pow(1 - p, 1 / 3.0), low = Math.Pow(p, 1 / 3.0);
        double cy = 82 + 3 * Math.Sin(s.Phase * 1.1), pool = 232 - 22 * low;
        if (s.Alarm) up *= 1 + 0.08 * Math.Sin(s.Phase * 14);
        Blob(dc, 100, pool, 62 * low, 22 * low, s.Phase * 0.7, 0);
        if (s.Flowing && up > 1)
        {
            for (int i = 0; i < 2; i++) // falling drops
            {
                double u = Art.Frac(s.Phase * 0.55 + i * 0.5), y = Art.Lerp(cy + up + 8, pool - 18 * low, u * u);
                Blob(dc, 100, y, 4.2, 4.2 + 3 * u, s.Phase + i, 0);
                double ring = Art.Frac(u + 0.02);
                dc.DrawEllipse(null, Art.Line(Art.Alpha(Colors.White, 0.4 * (1 - ring)), 0.9), Art.P(100, pool - 14 * low), 8 + 34 * ring, 2 + 5 * ring);
            }
        }
        double cycle = s.Flowing ? Art.Frac(s.Phase * 1.1) : 0.2;
        Blob(dc, 100, cy, up * (0.6 + 0.4 * s.Intro), up * (1.4 - 0.4 * s.Intro), s.Phase, s.Flowing ? 0.10 + 0.22 * cycle : 0.05);
        for (int i = 0; i < 5; i++) // little satellites
        {
            double a = s.Phase * (0.35 + 0.06 * i) + i * 1.3, r = up + 14 + 4 * Math.Sin(s.Phase + i);
            if (up > 6) Blob(dc, 100 + r * Math.Cos(a), cy + r * 0.75 * Math.Sin(a), 2 + 2.6 * Art.Noise(i + 3), 2 + 2.6 * Art.Noise(i + 3), s.Phase + i, 0);
        }
        if (s.Boom >= 0) dc.DrawEllipse(null, Art.Line(Art.Alpha(s.Theme.Accent, 1 - s.Boom), 4), Art.P(100, 125), 120 * s.Boom, 120 * s.Boom);
    }

    // ---------- Living ship: ribs, veins and a heart that closes as its lights go out ----------

    const string hull = "M100,4 C150,22 182,84 168,150 C158,200 128,236 100,248 C72,236 42,200 32,150 C18,84 50,22 100,4 Z";

    static double HullHalf(double y) { double u = (y - 4) / 244; return 72 * Math.Pow(Math.Sin(Math.PI * Math.Pow(u, 0.92)), 0.62); }

    static void LivingFixed(DrawingContext dc, Theme t)
    {
        Geometry shell = Art.Path(hull);
        dc.DrawGeometry(Art.Radial(0.4, 0.3, Art.Dark(t.Frame, 0.25), t.FrameDark, Color.FromRgb(20, 12, 10)), new Pen(Art.Ramp(60, Art.Light(t.Frame, 0.35), t.Frame, t.FrameDark, t.Frame), 4), shell);
        dc.PushClip(shell);
        for (int i = 0; i < 60; i++) // hide
        {
            Point p = Art.P(20 + 160 * Art.Noise(i + 11), 10 + 235 * Art.Noise(i + 77));
            double r = 5 + 11 * Art.Noise(i + 140);
            dc.DrawEllipse(null, Art.Line(Art.Alpha(t.Frame, 0.16), 1.1), p, r, r * 0.7);
        }
        foreach (int side in new[] { -1, 1 })
            for (int i = 0; i < 9; i++)
            {
                double y = 34 + i * 23, w = HullHalf(y) - 5;
                Point a = Art.P(100 + side * 8, y + 12), b = Art.P(100 + side * w * 0.62, y - 14), c = Art.P(100 + side * w, y + 4);
                StreamGeometry g = new StreamGeometry();
                using (StreamGeometryContext x = g.Open())
                {
                    x.BeginFigure(a, true, true);
                    x.QuadraticBezierTo(b, c, true, true);
                    x.QuadraticBezierTo(Art.P(b.X, b.Y + 11), Art.P(a.X, a.Y + 9), true, true);
                }
                dc.DrawGeometry(Art.Ramp(90, Art.Light(t.Frame, 0.4), t.Frame, t.FrameDark), Art.Line(Art.Dark(t.FrameDark, 0.5), 0.8), g);
            }
        dc.Pop();
        for (int i = 0; i < 17; i++) // spine
            dc.DrawRoundedRectangle(Art.Ramp(0, t.FrameDark, Art.Light(t.Frame, 0.35), t.FrameDark), Art.Line(Art.Dark(t.FrameDark, 0.5), 0.7), new Rect(93 - 2 * Math.Sin(i * 0.2), 20 + i * 12.6, 14 + 4 * Math.Sin(i * 0.2), 10.5), 4, 4);
        dc.DrawEllipse(Art.Radial(0.4, 0.3, Art.Light(t.Frame, 0.4), t.Frame, t.FrameDark), Art.Line(Art.Dark(t.FrameDark, 0.4), 1.5), Art.P(100, 118), 40, 40);
    }

    static void Living(DrawingContext dc, Scene s)
    {
        Theme t = s.Theme;
        double left = 1 - s.Progress, rate = s.Alarm ? 2.2 : 1.05;
        double beatAt = Art.Frac(s.Phase * rate), beat = Math.Exp(-beatAt * 7) + 0.6 * Math.Exp(-Math.Pow((beatAt - 0.28) * 11, 2));
        for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < 9; i++)
            {
                double y = 34 + i * 23, w = HullHalf(y) - 11, power = Art.Clamp((left * 9 - i) * 1.0) * s.Intro;
                double x = 100 + side * w;
                dc.DrawEllipse(Art.Solid(Color.FromRgb(24, 14, 10)), Art.Line(t.FrameDark, 1), Art.P(x, y + 4), 4.6, 4.6);
                if (power <= 0) continue;
                double wave = 0.65 + 0.35 * Math.Sin(s.Phase * 2.4 - i * 0.7);
                Art.Glow(dc, x, y + 4, 17, t.Accent, power * wave);
                dc.DrawEllipse(Art.Radial(0.4, 0.35, Colors.White, t.Sand, t.Accent), null, Art.P(x, y + 4), 3.8, 3.8);
            }
        for (int v = 0; v < 6; v++) // nerves carrying light out from the heart
        {
            double a = v * Math.PI / 3 + 0.5;
            List<Point> pts = new List<Point>();
            for (int k = 0; k < 7; k++)
            {
                double r = 38 + k * 9, bend = a + 0.16 * Math.Sin(k * 1.3 + v + s.Phase * 0.8);
                pts.Add(Art.P(100 + r * 0.62 * Math.Cos(bend), 118 + r * 1.05 * Math.Sin(bend)));
            }
            dc.DrawGeometry(null, Art.Line(Art.Alpha(t.Accent2, 0.55), 1.6), Art.Shape(false, true, pts));
            if (!s.Flowing) continue;
            Point spark = pts[(int)(Art.Frac(s.Phase * 0.9 + v * 0.37) * 6.99)];
            Art.Glow(dc, spark.X, spark.Y, 8, Art.Light(t.Accent2, 0.5), 0.95);
        }
        Color inside = s.Alarm ? Color.FromRgb(255, 84, 60) : t.Accent2;
        double open = 6 + 23 * left * s.Intro + 2 * beat;
        dc.DrawEllipse(Art.Solid(Color.FromRgb(16, 10, 10)), null, Art.P(100, 118), 32, 32);
        Art.Glow(dc, 100, 118, open * 1.7, inside, 0.7 + 0.3 * beat);
        dc.DrawEllipse(Art.Radial(0.45, 0.4, Colors.White, Art.Light(inside, 0.45), inside, Art.Dark(inside, 0.6)), null, Art.P(100, 118), open, open);
        for (int i = 0; i < 9; i++) // iris petals
        {
            double a = i * Math.PI * 2 / 9 + 0.5 * left, tw = 0.55;
            Point o1 = Art.P(100 + 32 * Math.Cos(a - 0.36), 118 + 32 * Math.Sin(a - 0.36)), o2 = Art.P(100 + 32 * Math.Cos(a + 0.36), 118 + 32 * Math.Sin(a + 0.36));
            Point tip = Art.P(100 + open * 0.86 * Math.Cos(a + tw), 118 + open * 0.86 * Math.Sin(a + tw));
            dc.DrawGeometry(Art.Ramp(i * 40, Art.Light(t.Frame, 0.2), t.FrameDark), Art.Line(Art.Dark(t.FrameDark, 0.5), 0.8), Art.Shape(true, false, new[] { o1, Art.P(100 + 34 * Math.Cos(a), 118 + 34 * Math.Sin(a)), o2, tip }));
        }
        if (s.Boom >= 0) Art.Glow(dc, 100, 118, 40 + 90 * s.Boom, inside, 1 - s.Boom);
    }

    // ---------- Bone and sinew: a breathing pod in a jaw that loses its teeth ----------

    const int Teeth = 24;

    static void BoneFixed(DrawingContext dc, Theme t)
    {
        Color flesh = Color.FromRgb(168, 84, 76), deep = Color.FromRgb(84, 30, 32);
        dc.DrawEllipse(null, Art.Line(Art.Dark(deep, 0.3), 25), Art.P(100, 120), 80, 100);
        dc.DrawEllipse(null, new Pen(Art.Ramp(65, Art.Light(flesh, 0.3), flesh, deep, flesh), 20), Art.P(100, 120), 80, 100);
        for (int i = 0; i < 70; i++) // sinew over the gum
        {
            double a = i * Math.PI * 2 / 70, j = 0.05 * Math.Sin(i * 5.1);
            dc.DrawLine(Art.Line(Art.Alpha(i % 3 == 0 ? Art.Light(flesh, 0.55) : deep, 0.4), 1), Art.P(100 + 72 * Math.Cos(a), 120 + 92 * Math.Sin(a)), Art.P(100 + 89 * Math.Cos(a + j), 120 + 109 * Math.Sin(a + j)));
        }
        Brush bone = Art.Ramp(30, Art.Light(t.Sand, 0.5), t.Sand, t.SandDark);
        Pen edge = Art.Line(t.FrameDark, 1);
        foreach (int side in new[] { -1, 1 })
            foreach (double y in new[] { 78.0, 164 }) // struts holding the pod
            {
                double x1 = 100 + side * 30, x2 = 100 + side * 60, y2 = y + (y < 120 ? -12 : 12);
                dc.DrawLine(Art.Line(t.FrameDark, 8), Art.P(x1, y), Art.P(x2, y2));
                dc.DrawLine(Art.Line(t.Sand, 6), Art.P(x1, y), Art.P(x2, y2));
                foreach (double k in new[] { -3.4, 3.4 })
                {
                    dc.DrawEllipse(bone, edge, Art.P(x1, y + k), 4.6, 4.6);
                    dc.DrawEllipse(bone, edge, Art.P(x2, y2 + k), 4.6, 4.6);
                }
            }
    }

    static void Tooth(DrawingContext dc, Theme t, double angle, double inward, double tilt, double alpha)
    {
        double x = 100 + 72 * Math.Cos(angle), y = 120 + 92 * Math.Sin(angle);
        double facing = Math.Atan2(120 - y, 100 - x) * 180 / Math.PI - 90 + tilt;
        dc.PushOpacity(alpha);
        dc.PushTransform(new TranslateTransform(x + (100 - x) * inward, y + (120 - y) * inward));
        dc.PushTransform(new RotateTransform(facing));
        dc.DrawGeometry(Art.Ramp(90, t.SandDark, t.Sand, Art.Light(t.Sand, 0.7)), Art.Line(Art.Dark(t.SandDark, 0.45), 0.9), toothShape);
        dc.DrawLine(Art.Line(Art.Alpha(Colors.White, 0.7), 1.3), Art.P(-2.6, 4), Art.P(-2.2, 12));
        dc.Pop();
        dc.Pop();
        dc.Pop();
    }

    static readonly Geometry toothShape = Art.Path("M-6,-4 C-8,4 -7,14 -4,17 C-2,19 -1,16 0,16.5 C1,16 2,19 4,17 C7,14 8,4 6,-4 C3,-7 -3,-7 -6,-4 Z");

    static void Bone(DrawingContext dc, Scene s)
    {
        Theme t = s.Theme;
        Color flesh = s.Alarm ? Color.FromRgb(214, 82, 70) : Color.FromRgb(206, 132, 112), deep = Color.FromRgb(118, 46, 46);
        double left = Teeth * (1 - s.Progress);
        for (int i = 0; i < Teeth; i++)
        {
            double angle = -Math.PI / 2 - i * Math.PI * 2 / Teeth, share = left - (Teeth - 1 - i);
            if (share <= 0) // empty socket
            {
                dc.DrawEllipse(Art.Solid(Color.FromRgb(58, 14, 18)), null, Art.P(100 + 73 * Math.Cos(angle), 120 + 93 * Math.Sin(angle)), 4, 4);
                continue;
            }
            bool loose = share < 1 && s.Active;
            double slide = loose && share < 0.15 ? (0.15 - share) / 0.15 : 0;
            Tooth(dc, t, angle, 0.45 * slide, loose && s.Flowing ? 7 * Math.Sin(s.Phase * 6) : 0, 1 - slide);
        }
        // The cord
        List<Point> cord = new List<Point>();
        for (int i = 0; i <= 8; i++) cord.Add(Art.P(100 + 11 * Math.Sin(i * 0.9 + s.Phase * 0.9) * Math.Min(1, i / 3.0), 158 + i * 11));
        Geometry line = Art.Shape(false, true, cord);
        dc.DrawGeometry(null, Art.Line(deep, 11), line);
        dc.DrawGeometry(null, Art.Line(flesh, 8), line);
        Pen rings = new Pen(Art.Solid(Art.Alpha(deep, 0.65)), 8);
        rings.DashStyle = new DashStyle(new[] { 0.18, 0.55 }, s.Flowing ? -s.Phase * 1.2 : 0);
        dc.DrawGeometry(null, rings, line);

        // The breathing pod
        double breath = 1 + (s.Alarm ? 0.06 * Math.Sin(s.Phase * 9) : 0.03 * Math.Sin(s.Phase * 1.7));
        if (s.Boom >= 0) breath *= 1 + 0.25 * Math.Sin(Math.PI * s.Boom);
        breath *= 0.8 + 0.2 * s.Intro;
        List<Point> pod = new List<Point>();
        for (int i = 0; i < 24; i++)
        {
            double a = i * Math.PI / 12, r = breath * (1 + 0.07 * Math.Sin(2 * a + 0.8) + 0.05 * Math.Sin(3 * a - 0.5) + 0.012 * Math.Sin(5 * a + s.Phase * 2));
            pod.Add(Art.P(100 + 38 * r * Math.Cos(a), 120 + 46 * r * Math.Sin(a)));
        }
        Geometry skin = Art.Shape(true, true, pod);
        dc.DrawGeometry(Art.Radial(0.36, 0.26, Art.Light(flesh, 0.55), flesh, Art.Mix(flesh, deep, 0.55), deep), Art.Line(Art.Dark(deep, 0.35), 1.6), skin);
        dc.PushClip(skin);
        for (int v = 0; v < 7; v++)
        {
            List<Point> vein = new List<Point>();
            for (int k = 0; k < 6; k++) vein.Add(Art.P(66 + v * 11 + 9 * Art.Noise(v * 7 + k), 74 + k * 19));
            dc.DrawGeometry(null, Art.Line(Art.Alpha(v % 2 == 0 ? Color.FromRgb(120, 40, 60) : Color.FromRgb(90, 60, 100), 0.32), 1.1 + Art.Noise(v)), Art.Shape(false, true, vein));
        }
        dc.Pop();
        for (int i = 0; i < 6; i++) // vertebrae pushing up under the skin
        {
            double y = 92 + i * 11, w = 7 + 2.6 * Math.Sin(i * 0.63), lift = 0.7 * Math.Sin(s.Phase * 1.7 - i * 0.5);
            dc.DrawGeometry(Art.Ramp(90, Art.Light(t.Sand, 0.6), t.Sand, t.SandDark), Art.Line(Art.Alpha(deep, 0.9), 1),
                Art.Shape(true, true, new[] { Art.P(100, y - 4 + lift), Art.P(100 + w, y - 5 + lift), Art.P(100 + w + 4, y + lift), Art.P(100 + w - 2, y + 4 + lift), Art.P(100, y + 3 + lift), Art.P(100 - w + 2, y + 4 + lift), Art.P(100 - w - 4, y + lift), Art.P(100 - w, y - 5 + lift) }));
        }
        dc.DrawEllipse(Art.Radial(0.5, 0.5, Art.Alpha(Colors.White, 0.5), Art.Alpha(Colors.White, 0)), null, Art.P(82, 92), 9, 13);
    }

    public static void Text(DrawingContext dc, string text, string font, double size, Color color, double cx, double cy, bool bold)
    {
        FormattedText f = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
            new Typeface(new FontFamily(font), FontStyles.Normal, bold ? FontWeights.Bold : FontWeights.Normal, FontStretches.Normal), size, Art.Solid(color), 1.0);
        dc.DrawText(f, new Point(cx - f.Width / 2, cy - f.Height / 2));
    }
}
