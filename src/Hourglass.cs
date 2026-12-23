// The original hourglass, plus the app and notification-area icons.
using System;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

public static class HourglassArt
{
    const double Mid = 125, HalfH = 101, CX = 100;
    const double Fill = 0.80; // how much of a bulb the sand takes up
    static readonly double[] volume = BuildVolume();
    static readonly Geometry outer = BuildGlass(0);
    static readonly Geometry inner = BuildGlass(4);

    public static void Paint(DrawingContext dc, Scene s)
    {
        for (int i = 0; i < 12; i++) // drifting dust
        {
            double u = Art.Frac(Art.Noise(i) + s.Phase * (0.015 + 0.02 * Art.Noise(i + 40)));
            double x = -10 + 220 * Art.Noise(i + 80) + 8 * Math.Sin(s.Phase * 0.6 + i), r = 0.7 + 1.3 * Art.Noise(i + 120);
            dc.DrawEllipse(Art.Solid(Art.Alpha(s.Theme.Sand, 0.45 * Math.Sin(Math.PI * u))), null, new Point(x, 240 - 230 * u), r, r);
        }
        double progress = s.Active ? s.Progress : 1; // at rest, all the sand is at the bottom
        if (s.Intro < 0.7) // turning over
        {
            double t = s.Intro / 0.7;
            dc.PushTransform(new RotateTransform(180 * t * t * (3 - 2 * t), CX, Mid));
            Draw(dc, s.Theme, 1, s.Phase, false, 1);
            dc.Pop();
        }
        else if (s.Intro < 1) Draw(dc, s.Theme, 0, s.Phase, false, Math.Pow((s.Intro - 0.7) / 0.3, 2));
        else Draw(dc, s.Theme, progress, s.Phase, s.Flowing, 1);
    }

    // settle: 0 = sand still up against the cap after a flip, 1 = resting on the neck.
    public static void Draw(DrawingContext dc, Theme th, double progress, double phase, bool flowing, double settle)
    {
        LinearGradientBrush frame = new LinearGradientBrush();
        frame.StartPoint = new Point(0, 0);
        frame.EndPoint = new Point(1, 0);
        frame.GradientStops.Add(new GradientStop(th.FrameDark, 0));
        frame.GradientStops.Add(new GradientStop(th.Frame, 0.3));
        frame.GradientStops.Add(new GradientStop(Art.Mix(th.Frame, Colors.White, 0.45), 0.42));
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
            double hi = Art.Lerp(1, LevelFor(topLeft), settle);
            double lo = Art.Lerp(LevelFor(1 - topLeft), 0, settle);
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
            dc.DrawRectangle(Art.Solid(Art.Alpha(th.Sand, 0.75)), null, new Rect(CX - 0.9, Mid - 6, 1.8, Math.Max(0, len + 6)));
            for (int i = 0; i < 34; i++)
            {
                double u = Art.Frac(Art.Noise(i) + phase * 1.5);
                double spread = 1 + 3.5 * u;
                double x = CX + (Art.Noise(i + 200) - 0.5) * 2 * spread;
                dc.DrawEllipse(Art.Solid(i % 3 == 0 ? th.SandDark : th.Sand), null, new Point(x, Mid + len * u * u), 1.0, 1.4);
            }
            for (int i = 0; i < 12; i++) // grains bouncing off the pile
            {
                double u = Art.Frac(Art.Noise(i + 300) + phase * 1.9);
                double dir = i % 2 == 0 ? 1 : -1;
                double x = CX + dir * u * (8 + 16 * Art.Noise(i + 330));
                double y = pileTop - 9 * Math.Sin(Math.PI * u) + 5 * u;
                dc.DrawEllipse(Art.Solid(Art.Alpha(th.Sand, 1 - u)), null, new Point(x, y), 0.9, 0.9);
            }
        }
        dc.Pop();

        dc.DrawGeometry(null, new Pen(Art.Solid(Color.FromArgb(150, 255, 255, 255)), 1.6), outer);
        Pen shine = new Pen(Art.Solid(Color.FromArgb(120, 255, 255, 255)), 4);
        shine.StartLineCap = shine.EndLineCap = PenLineCap.Round;
        dc.DrawGeometry(null, shine, Curve(new Point(41, 48), new Point(37, 68), new Point(47, 86)));
        dc.DrawGeometry(null, shine, Curve(new Point(41, 202), new Point(37, 184), new Point(46, 168)));

        foreach (double y in new[] { 10.0, 224.0 })
        {
            dc.DrawRoundedRectangle(frame, null, new Rect(6, y, 188, 16), 7, 7);
            dc.DrawRoundedRectangle(Art.Solid(Color.FromArgb(60, 255, 255, 255)), null, new Rect(14, y + 2.5, 172, 2), 1, 1);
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
            Point p = new Point(26 + 148 * Art.Noise(i + 500), (baseY > Mid ? Mid : 24) + HalfH * Art.Noise(i + 700));
            Color col = i % 2 == 0 ? Art.Mix(th.Sand, Colors.White, 0.5) : Art.Mix(th.SandDark, Colors.Black, 0.25);
            dc.DrawEllipse(Art.Solid(Art.Alpha(col, 0.55)), null, p, 0.8, 0.8);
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
}

public static class IconArt
{
    static byte[] Render(int width, int height, Action<DrawingContext> paint)
    {
        DrawingVisual v = new DrawingVisual();
        using (DrawingContext dc = v.RenderOpen()) paint(dc);
        RenderTargetBitmap bmp = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(v);
        PngBitmapEncoder enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using (MemoryStream ms = new MemoryStream()) { enc.Save(ms); return ms.ToArray(); }
    }

    // A still picture of a theme's timepiece, for icons and the theme picker.
    public static byte[] PiecePng(int width, int height, Theme th, double progress, bool glow)
    {
        Scene s = new Scene();
        s.Theme = th;
        s.Progress = progress;
        s.Active = s.Flowing = true;
        s.Phase = 0.3;
        s.Left = TimeSpan.FromHours(8);
        return Render(width, height, delegate(DrawingContext dc) { Timepiece.Paint(dc, s, width, height, glow); });
    }

    // A small sketch of a window style, for the theme picker.
    public static byte[] WindowPng(int w, int h, Theme t)
    {
        return Render(w, h, delegate(DrawingContext dc)
        {
            double k = w / 80.0, tall = h / k;
            dc.PushTransform(new ScaleTransform(k, k));
            double r = Math.Min(9, t.Corner * 0.3), pill = Math.Min(4, t.Pill * 0.35), bar = t.Menu ? 9 : 12;
            Rect all = new Rect(1, 1, 78, tall - 2);
            RectangleGeometry shape = new RectangleGeometry(all, r, r);
            dc.PushClip(shape);
            dc.DrawRectangle(Art.Ramp(70, t.Top, t.Bottom), null, all);
            dc.DrawRectangle(t.Texture(), null, all);
            dc.DrawRectangle(t.Title, null, new Rect(1, 1, 78, bar));
            Pieces.Text(dc, "Timer", t.Font, 6, t.TitleInk, 13, 1 + bar / 2, false);
            for (int i = 0; i < 2; i++)
            {
                Rect b = new Rect(62 + i * 7.5, 1 + (bar - 5.5) / 2, 6, 5.5);
                bool red = i == 1 && t.RedClose;
                if (t.Menu || red) dc.DrawRectangle(red ? Art.Solid(Color.FromRgb(212, 67, 43)) : t.Bevel ? Art.Solid(t.Fill) : Art.Solid(t.Accent), new Pen(Brushes.White, 0.4), b);
                Pen ink = new Pen(t.Menu && t.Bevel ? Brushes.Black : red ? Brushes.White : Art.Solid(t.TitleInk), 0.7);
                if (i == 0) dc.DrawLine(ink, Art.P(b.X + 1.5, b.Y + 4), Art.P(b.X + 4.5, b.Y + 4));
                else { dc.DrawLine(ink, Art.P(b.X + 1.7, b.Y + 1.5), Art.P(b.X + 4.3, b.Y + 4)); dc.DrawLine(ink, Art.P(b.X + 4.3, b.Y + 1.5), Art.P(b.X + 1.7, b.Y + 4)); }
            }
            Pieces.Text(dc, "8:00", t.Font, 17, t.Ink, 40, 24, false);
            for (int i = 0; i < 4; i++)
            {
                bool main = i == 3;
                Rect b = main ? new Rect(7, 47, 66, 9) : new Rect(7 + i * 22.7, 35, 20.6, 9);
                Brush fill = main ? t.Primary ?? Art.Ramp(20, t.Accent, t.Accent2) : i == 0 && !(t.Bevel && t.Era) ? Art.Solid(t.Accent) : Art.Solid(t.Fill);
                dc.DrawRoundedRectangle(fill, new Pen(Art.Solid(t.Rule), 0.7), b, pill, pill);
                if (!t.Bevel) continue;
                dc.DrawLine(new Pen(Brushes.White, 1), b.TopLeft, b.TopRight);
                dc.DrawLine(new Pen(Brushes.White, 1), b.TopLeft, b.BottomLeft);
                dc.DrawLine(new Pen(Brushes.Black, 0.8), b.BottomLeft, b.BottomRight);
                dc.DrawLine(new Pen(Brushes.Black, 0.8), b.TopRight, b.BottomRight);
            }
            dc.Pop();
            dc.DrawRoundedRectangle(null, new Pen(Art.Solid(t.Rim ?? t.Frame), Math.Max(0.8, t.Edge * 0.6)), all, r, r);
        });
    }

    // Short label for the notification area: days, hours, minutes, then seconds.
    public static string Label(TimeSpan left)
    {
        double s = Math.Ceiling(left.TotalSeconds);
        if (s <= 60) return s.ToString("0", CultureInfo.InvariantCulture);
        double m = Math.Ceiling(s / 60);
        if (m < 100) return m.ToString("0", CultureInfo.InvariantCulture);
        if (m < 2880) return Math.Round(m / 60).ToString("0", CultureInfo.InvariantCulture) + "h";
        return Math.Round(m / 1440).ToString("0", CultureInfo.InvariantCulture) + "d";
    }

    public static byte[] TimerPng(int size, Theme th, string label, double progress, bool alarm, bool paused)
    {
        return Render(size, size, delegate(DrawingContext dc)
        {
            Rect box = new Rect(0, 0, size, size);
            double r = size * 0.2;
            dc.PushClip(new RectangleGeometry(box, r, r));
            dc.DrawRectangle(new SolidColorBrush(alarm ? Color.FromRgb(120, 15, 15) : Art.Brightness(th.Bottom) > 90 ? Art.Dark(th.SandDark, 0.72) : th.Bottom), null, box);
            double h = size * (1 - progress); // sand left
            Color fill = alarm ? Color.FromRgb(230, 60, 45) : paused ? Color.FromRgb(110, 110, 120) : Art.Mix(th.SandDark, Colors.Black, 0.3);
            dc.DrawRectangle(new SolidColorBrush(fill), null, new Rect(0, size - h, size, h));
            FormattedText ft = new FormattedText(label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Condensed), 40, Brushes.White, 1.0);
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
        for (int i = 0; i < sizes.Length; i++) images[i] = PiecePng(sizes[i], sizes[i], Theme.All[Theme.Default], 0.45, false);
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
