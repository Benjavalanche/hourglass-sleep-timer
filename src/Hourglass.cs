// Themes, the animated hourglass, and icons drawn from the same shapes.
using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public class Theme
{
    public string Name;
    public Color Top, Bottom, Accent, Accent2, Sand, SandDark, Frame, FrameDark;

    static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }

    static Theme Make(string name, string top, string bottom, string accent, string accent2,
        string sand, string sandDark, string frame, string frameDark)
    {
        Theme t = new Theme();
        t.Name = name;
        t.Top = C(top); t.Bottom = C(bottom); t.Accent = C(accent); t.Accent2 = C(accent2);
        t.Sand = C(sand); t.SandDark = C(sandDark); t.Frame = C(frame); t.FrameDark = C(frameDark);
        return t;
    }

    public static readonly Theme[] All =
    {
        Make("Desert dusk", "#4A2545", "#1B1230", "#F2A541", "#E4572E", "#FFD58A", "#D98A32", "#C98B4B", "#6B3F22"),
        Make("Midnight",    "#1B2A52", "#0A0F24", "#6EA8FF", "#7C5CFF", "#CFE0FF", "#6C8FDB", "#8FA3CC", "#37456B"),
        Make("Aurora",      "#0F4C4A", "#0A1A2B", "#3DDCA3", "#2A9DD6", "#B9FFE0", "#38B58C", "#6FB7AE", "#235752"),
        Make("Rose quartz", "#5C2A4C", "#24122B", "#FF8FB3", "#C86BFA", "#FFD3E0", "#E07A9F", "#D9A2B4", "#7A4259"),
        Make("Obsidian",    "#2B2B30", "#101013", "#E8C46A", "#A8842C", "#F4E3B0", "#B8954A", "#8A8A92", "#36363C"),
    };
}

public class Hourglass : FrameworkElement
{
    // Drawn in a 200 x 250 box, then scaled.
    const double BoxW = 200, BoxH = 250, Mid = 125, HalfH = 101, CX = 100;
    const double Fill = 0.80; // how much of a bulb the sand takes up
    static readonly double[] volume = BuildVolume();
    static readonly Geometry outer = BuildGlass(0);
    static readonly Geometry inner = BuildGlass(4);

    public Theme Theme = Theme.All[0];
    public double Progress = 1;
    public bool Flowing, Alarm;
    double phase, flip = -1;

    public bool Animating { get { return Flowing || Alarm || flip >= 0; } }

    public void Flip() { flip = 0; }

    public void Advance(double seconds)
    {
        phase += seconds;
        if (flip >= 0)
        {
            flip += seconds / 1.1;
            if (flip >= 1) flip = -1;
        }
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        double s = Math.Min(ActualWidth / BoxW, ActualHeight / BoxH);
        if (s <= 0) return;
        // Transparent rectangle so the mouse wheel and dragging work across the whole area.
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        dc.PushTransform(new TranslateTransform((ActualWidth - BoxW * s) / 2, (ActualHeight - BoxH * s) / 2));
        dc.PushTransform(new ScaleTransform(s, s));
        DrawGlow(dc);

        if (flip >= 0 && flip < 0.7)
        {
            double t = flip / 0.7;
            double ease = t * t * (3 - 2 * t);
            dc.PushTransform(new RotateTransform(180 * ease, CX, Mid));
            Draw(dc, Theme, 1, phase, false, 1);
            dc.Pop();
        }
        else if (flip >= 0)
        {
            double t = (flip - 0.7) / 0.3;
            Draw(dc, Theme, 0, phase, false, t * t);
        }
        else Draw(dc, Theme, Progress, phase, Flowing, 1);
        dc.Pop();
        dc.Pop();
    }

    void DrawGlow(DrawingContext dc)
    {
        double pulse = Alarm ? 0.55 + 0.35 * Math.Sin(phase * 5) : 0.30 + 0.05 * Math.Sin(phase * 1.2);
        Color c = Alarm ? Color.FromRgb(255, 80, 60) : Theme.Accent;
        RadialGradientBrush b = new RadialGradientBrush(WithAlpha(c, pulse), WithAlpha(c, 0));
        dc.DrawEllipse(b, null, new Point(CX, Mid), 130, 125);
        for (int i = 0; i < 16; i++) // drifting dust
        {
            double u = Frac(Noise(i) + phase * (0.015 + 0.02 * Noise(i + 40)));
            double x = -10 + 220 * Noise(i + 80) + 8 * Math.Sin(phase * 0.6 + i);
            double a = 0.45 * Math.Sin(Math.PI * u);
            double r = 0.7 + 1.3 * Noise(i + 120);
            dc.DrawEllipse(Solid(WithAlpha(Theme.Sand, a)), null, new Point(x, 240 - 230 * u), r, r);
        }
    }

    // settle: 0 = sand still up against the cap after a flip, 1 = resting on the neck.
    public static void Draw(DrawingContext dc, Theme th, double progress, double phase, bool flowing, double settle)
    {
        LinearGradientBrush frame = new LinearGradientBrush();
        frame.StartPoint = new Point(0, 0);
        frame.EndPoint = new Point(1, 0);
        frame.GradientStops.Add(new GradientStop(th.FrameDark, 0));
        frame.GradientStops.Add(new GradientStop(th.Frame, 0.3));
        frame.GradientStops.Add(new GradientStop(Mix(th.Frame, Colors.White, 0.45), 0.42));
        frame.GradientStops.Add(new GradientStop(th.Frame, 0.6));
        frame.GradientStops.Add(new GradientStop(th.FrameDark, 1));

        foreach (double x in new[] { 15.0, 179.0 })
        {
            dc.DrawRoundedRectangle(frame, null, new Rect(x, 18, 6, 214), 3, 3);
            dc.DrawEllipse(frame, null, new Point(x + 3, Mid), 6, 9);
        }

        LinearGradientBrush glass = new LinearGradientBrush();
        glass.StartPoint = new Point(0, 0);
        glass.EndPoint = new Point(1, 0);
        glass.GradientStops.Add(new GradientStop(Color.FromArgb(70, 255, 255, 255), 0));
        glass.GradientStops.Add(new GradientStop(Color.FromArgb(18, 255, 255, 255), 0.35));
        glass.GradientStops.Add(new GradientStop(Color.FromArgb(12, 255, 255, 255), 0.7));
        glass.GradientStops.Add(new GradientStop(Color.FromArgb(55, 255, 255, 255), 1));
        dc.DrawGeometry(glass, null, outer);

        dc.PushClip(inner);
        double topLeft = Fill * (1 - progress);
        if (topLeft > 0.0005)
        {
            double hi = Lerp(1, LevelFor(topLeft), settle);
            double lo = Lerp(LevelFor(1 - topLeft), 0, settle);
            double y = Mid - hi * HalfH;
            double dip = settle < 1 ? 0 : (flowing ? 11 : 4) * Math.Min(1, hi * 2);
            DrawSand(dc, th, y, y + dip, Mid - lo * HalfH);
        }
        double pileTop = Mid + HalfH;
        double fallen = Fill * progress;
        if (fallen > 0.0005)
        {
            double y = Mid + LevelFor(1 - fallen) * HalfH;
            double mound = 13 * Math.Min(1, progress * 12);
            pileTop = y - mound * 0.5;
            DrawSand(dc, th, y + mound * 0.5, pileTop - mound * 0.5, Mid + HalfH);
        }
        if (flowing && progress < 1)
        {
            double len = pileTop - Mid;
            dc.DrawRectangle(Solid(WithAlpha(th.Sand, 0.75)), null, new Rect(CX - 0.9, Mid - 6, 1.8, Math.Max(0, len + 6)));
            for (int i = 0; i < 34; i++)
            {
                double u = Frac(Noise(i) + phase * 1.5);
                double spread = 1 + 3.5 * u;
                double x = CX + (Noise(i + 200) - 0.5) * 2 * spread;
                dc.DrawEllipse(Solid(i % 3 == 0 ? th.SandDark : th.Sand), null, new Point(x, Mid + len * u * u), 1.0, 1.4);
            }
            for (int i = 0; i < 12; i++) // grains bouncing off the pile
            {
                double u = Frac(Noise(i + 300) + phase * 1.9);
                double dir = i % 2 == 0 ? 1 : -1;
                double x = CX + dir * u * (8 + 16 * Noise(i + 330));
                double y = pileTop - 9 * Math.Sin(Math.PI * u) + 5 * u;
                dc.DrawEllipse(Solid(WithAlpha(th.Sand, 1 - u)), null, new Point(x, y), 0.9, 0.9);
            }
        }
        dc.Pop();

        dc.DrawGeometry(null, new Pen(Solid(Color.FromArgb(150, 255, 255, 255)), 1.6), outer);
        Pen shine = new Pen(Solid(Color.FromArgb(120, 255, 255, 255)), 4);
        shine.StartLineCap = shine.EndLineCap = PenLineCap.Round;
        dc.DrawGeometry(null, shine, Curve(new Point(41, 48), new Point(37, 68), new Point(47, 86)));
        dc.DrawGeometry(null, shine, Curve(new Point(41, 202), new Point(37, 184), new Point(46, 168)));

        foreach (double y in new[] { 10.0, 224.0 })
        {
            dc.DrawRoundedRectangle(frame, null, new Rect(6, y, 188, 16), 7, 7);
            dc.DrawRoundedRectangle(Solid(Color.FromArgb(60, 255, 255, 255)), null, new Rect(14, y + 2.5, 172, 2), 1, 1);
        }
    }

    static void DrawSand(DrawingContext dc, Theme th, double edgeY, double middleY, double baseY)
    {
        StreamGeometry g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open())
        {
            c.BeginFigure(new Point(20, edgeY), true, true);
            c.QuadraticBezierTo(new Point(CX, 2 * middleY - edgeY), new Point(180, edgeY), true, false);
            c.LineTo(new Point(180, baseY), true, false);
            c.LineTo(new Point(20, baseY), true, false);
        }
        g.Freeze();
        dc.DrawGeometry(new LinearGradientBrush(th.Sand, th.SandDark, 60), null, g);
        dc.PushClip(g);
        for (int i = 0; i < 130; i++) // grain texture
        {
            Point p = new Point(26 + 148 * Noise(i + 500), (baseY > Mid ? Mid : 24) + HalfH * Noise(i + 700));
            Color col = i % 2 == 0 ? Mix(th.Sand, Colors.White, 0.5) : Mix(th.SandDark, Colors.Black, 0.25);
            dc.DrawEllipse(Solid(WithAlpha(col, 0.55)), null, p, 0.8, 0.8);
        }
        dc.Pop();
    }

    // Half-width of the glass at distance t (0 = neck, 1 = cap).
    static double HalfWidth(double t)
    {
        double s = Math.Min(1, t / 0.72);
        double f = s * s * (3 - 2 * s);
        if (t > 0.78) f *= 1 - 0.13 * Math.Pow((t - 0.78) / 0.22, 2);
        return 5.5 + 66 * f;
    }

    static Geometry BuildGlass(double inset)
    {
        StreamGeometry g = new StreamGeometry();
        using (StreamGeometryContext c = g.Open())
        {
            const int n = 48;
            for (int side = 1; side >= -1; side -= 2)
                for (int i = -n; i <= n; i++)
                {
                    double t = side * i / (double)n;
                    double w = Math.Max(1.8, HalfWidth(Math.Abs(t)) - inset);
                    Point p = new Point(CX + side * w, Mid + t * HalfH);
                    if (side == 1 && i == -n) c.BeginFigure(p, true, true);
                    else c.LineTo(p, true, true);
                }
        }
        g.Freeze();
        return g;
    }

    static double[] BuildVolume()
    {
        double[] v = new double[201];
        for (int i = 1; i <= 200; i++) v[i] = v[i - 1] + Math.Pow(HalfWidth((i - 0.5) / 200), 2);
        double total = v[200];
        for (int i = 0; i <= 200; i++) v[i] /= total;
        return v;
    }

    // Height at which a bulb, measured from the neck, holds this share of its volume.
    static double LevelFor(double share)
    {
        for (int i = 1; i <= 200; i++)
            if (volume[i] >= share)
                return (i - 1 + (share - volume[i - 1]) / (volume[i] - volume[i - 1])) / 200;
        return 1;
    }

    static Geometry Curve(Point a, Point b, Point c)
    {
        StreamGeometry g = new StreamGeometry();
        using (StreamGeometryContext x = g.Open())
        {
            x.BeginFigure(a, false, false);
            x.QuadraticBezierTo(b, c, true, true);
        }
        return g;
    }

    static double Noise(int i) { return Frac(Math.Sin(i * 12.9898 + 4.1) * 43758.5453); }
    static double Frac(double v) { return v - Math.Floor(v); }
    static double Lerp(double a, double b, double t) { return a + (b - a) * t; }
    public static Color WithAlpha(Color c, double a) { return Color.FromArgb((byte)(255 * Math.Max(0, Math.Min(1, a))), c.R, c.G, c.B); }
    public static Color Mix(Color a, Color b, double t)
    {
        return Color.FromRgb((byte)Lerp(a.R, b.R, t), (byte)Lerp(a.G, b.G, t), (byte)Lerp(a.B, b.B, t));
    }
    static SolidColorBrush Solid(Color c)
    {
        SolidColorBrush b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}

public static class IconArt
{
    static byte[] Render(int size, Action<DrawingContext> paint)
    {
        DrawingVisual v = new DrawingVisual();
        using (DrawingContext dc = v.RenderOpen()) paint(dc);
        RenderTargetBitmap bmp = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(v);
        PngBitmapEncoder enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using (MemoryStream ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
    }

    public static byte[] GlassPng(int size, Theme th)
    {
        return Render(size, delegate(DrawingContext dc)
        {
            double s = size / 250.0;
            dc.PushTransform(new ScaleTransform(s, s));
            dc.PushTransform(new TranslateTransform(25, 0));
            Hourglass.Draw(dc, th, 0.45, 0.3, true, 1);
        });
    }

    // Short label for the notification area: hours, then minutes, then seconds.
    public static string Label(TimeSpan left)
    {
        double s = Math.Ceiling(left.TotalSeconds);
        if (s <= 60) return s.ToString("0", CultureInfo.InvariantCulture);
        double m = Math.Ceiling(s / 60);
        return m < 100 ? m.ToString("0", CultureInfo.InvariantCulture)
                       : Math.Round(m / 60).ToString("0", CultureInfo.InvariantCulture) + "h";
    }

    public static byte[] TimerPng(int size, Theme th, string label, double progress, bool alarm, bool paused)
    {
        return Render(size, delegate(DrawingContext dc)
        {
            Rect box = new Rect(0, 0, size, size);
            double r = size * 0.2;
            dc.PushClip(new RectangleGeometry(box, r, r));
            dc.DrawRectangle(new SolidColorBrush(alarm ? Color.FromRgb(120, 15, 15) : th.Bottom), null, box);
            double h = size * (1 - progress); // sand left
            Color fill = alarm ? Color.FromRgb(230, 60, 45) : paused ? Color.FromRgb(110, 110, 120) : Hourglass.Mix(th.SandDark, Colors.Black, 0.3);
            dc.DrawRectangle(new SolidColorBrush(fill), null, new Rect(0, size - h, size, h));
            FormattedText ft = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Condensed), 40, Brushes.White);
            Geometry g = ft.BuildGeometry(new Point());
            Rect b = g.Bounds;
            double k = Math.Min(size * 0.9 / b.Width, size * 0.72 / b.Height);
            dc.PushTransform(new TranslateTransform(size / 2.0, size / 2.0));
            dc.PushTransform(new ScaleTransform(k, k));
            dc.PushTransform(new TranslateTransform(-b.X - b.Width / 2, -b.Y - b.Height / 2));
            dc.DrawGeometry(Brushes.White, null, g);
        });
    }

    public static void WriteIco(string path)
    {
        int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
        byte[][] images = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++) images[i] = GlassPng(sizes[i], Theme.All[0]);
        using (BinaryWriter w = new BinaryWriter(File.Create(path)))
        {
            w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
            int offset = 6 + 16 * sizes.Length;
            for (int i = 0; i < sizes.Length; i++)
            {
                w.Write((byte)(sizes[i] % 256)); w.Write((byte)(sizes[i] % 256));
                w.Write((short)0); w.Write((short)1); w.Write((short)32);
                w.Write(images[i].Length); w.Write(offset);
                offset += images[i].Length;
            }
            foreach (byte[] img in images) w.Write(img);
        }
    }
}
