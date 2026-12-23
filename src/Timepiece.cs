// The animated control that shows the current theme's timepiece.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

// What a timepiece needs to know to draw one frame.
public class Scene
{
    public Theme Theme;
    public double Progress;     // 0 = just started, 1 = out of time
    public double Phase;        // seconds, for movement
    public double Intro = 1;    // 0 to 1 while the start animation plays
    public double Boom = -1;    // 0 to 1 while the finish animation plays
    public bool Active, Flowing, Alarm;
    public bool Saver;          // nobody is at the PC, so Windows 3.1 shows its screen saver
    public TimeSpan Left;
}

public class Timepiece : FrameworkElement
{
    public const double BoxW = 200, BoxH = 250;
    public readonly Scene Scene = new Scene();
    double intro = -1, boom = -1;

    // Drawings that never change are recorded once per theme and reused.
    static readonly Dictionary<Theme, Drawing> fixedParts = new Dictionary<Theme, Drawing>();

    public static void Forget(Theme t) { fixedParts.Remove(t); }

    public Timepiece() { Scene.Theme = Theme.All[Theme.Default]; }

    public bool Transition { get { return intro >= 0 || boom >= 0; } }
    public void PlayIntro() { intro = 0; boom = -1; }
    public void PlayBoom() { boom = 0; intro = -1; }

    public void Advance(double seconds)
    {
        Scene.Phase += seconds;
        if (intro >= 0) { intro += seconds / 1.1; if (intro >= 1) intro = -1; }
        if (boom >= 0) { boom += seconds / 2.2; if (boom >= 1) boom = -1; }
        Scene.Intro = intro < 0 ? 1 : intro;
        Scene.Boom = boom;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        // Transparent rectangle so the mouse wheel and dragging work across the whole area.
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
        Paint(dc, Scene, ActualWidth, ActualHeight, true);
    }

    public static void Paint(DrawingContext dc, Scene s, double width, double height, bool glow)
    {
        double k = Math.Min(width / BoxW, height / BoxH);
        if (k <= 0) return;
        dc.PushTransform(new MatrixTransform(k, 0, 0, k, (width - BoxW * k) / 2, (height - BoxH * k) / 2));
        if (glow)
        {
            Color c = s.Alarm ? Color.FromRgb(255, 80, 60) : s.Theme.Accent;
            double a = s.Alarm ? 0.45 + 0.3 * Math.Sin(s.Phase * 5) : 0.24;
            if (s.Boom >= 0) a = 0.9 * (1 - s.Boom);
            if (s.Theme.Kind >= Kind.Win31) a *= s.Alarm ? 0.7 : 0;
            Art.Glow(dc, 100, 125, 128, c, a);
        }
        Drawing back;
        if (!fixedParts.TryGetValue(s.Theme, out back))
        {
            DrawingGroup g = new DrawingGroup();
            using (DrawingContext x = g.Open()) Pieces.DrawFixed(x, s.Theme);
            g.Freeze();
            fixedParts[s.Theme] = back = g;
        }
        if (s.Theme.Kind == Kind.Dynamite) Pieces.DrawMoving(dc, s, back);
        else
        {
            dc.DrawDrawing(back);
            Pieces.DrawMoving(dc, s, null);
        }
        dc.Pop();
    }
}
