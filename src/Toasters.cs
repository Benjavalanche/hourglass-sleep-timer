// Flying toasters: a nod to the screen savers of the Windows 3.1 days, drawn from scratch.
using System;
using System.Windows;
using System.Windows.Media;

public static class Toasters
{
    static readonly Rect screen = new Rect(2.5, 13, 95, 102.5); // inside the little window
    static readonly Geometry wing = Art.Path("M0,0 C-3,-6 -1,-12 5,-14 C4,-11 6,-10 9,-11 C8,-8 9,-7 12,-7 C10,-3 6,0 0,0 Z");

    // One pixel-era toaster, flying down and to the left. flap runs from 0 (wings up) to 1 (wings down).
    static void Toaster(DrawingContext dc, double x, double y, double k, double flap)
    {
        dc.PushTransform(new MatrixTransform(k, 0, 0, k, x, y));
        Pen line = Art.Line(Color.FromRgb(40, 40, 48), 0.7);
        Wing(dc, 3, -5, 0.8, flap, Color.FromRgb(176, 186, 200), line); // the far wing
        dc.DrawRoundedRectangle(Art.Ramp(90, Color.FromRgb(250, 252, 255), Color.FromRgb(168, 178, 192), Color.FromRgb(98, 106, 122)), line, new Rect(-9, -6, 18, 12), 3, 3);
        dc.DrawRectangle(Art.Solid(Color.FromRgb(30, 30, 36)), null, new Rect(-6, -5, 11, 1.5));
        dc.DrawRectangle(Art.Solid(Color.FromRgb(30, 30, 36)), null, new Rect(-9.5, 5.2, 19, 1.4));
        dc.DrawRectangle(Art.Solid(Color.FromRgb(200, 40, 40)), null, new Rect(-10.6, -1, 2.2, 2.4));
        Wing(dc, 1, -1, 1, flap, Colors.White, line);
        dc.Pop();
    }

    static void Wing(DrawingContext dc, double x, double y, double k, double flap, Color color, Pen line)
    {
        double up = 1 - 1.75 * flap; // folds down past level
        dc.PushTransform(new MatrixTransform(k, 0, 0, k * up, x, y));
        dc.DrawGeometry(Art.Solid(color), line, wing);
        dc.Pop();
    }

    // The bread gets darker as the time runs out.
    static void Toast(DrawingContext dc, double x, double y, double k, double brown)
    {
        Color crumb = brown < 0.75 ? Art.Mix(Color.FromRgb(255, 244, 214), Color.FromRgb(214, 150, 74), brown / 0.75) : Art.Mix(Color.FromRgb(214, 150, 74), Color.FromRgb(70, 42, 26), (brown - 0.75) * 4);
        dc.PushTransform(new MatrixTransform(k, -0.2 * k, 0.15 * k, k, x, y));
        dc.DrawGeometry(Art.Solid(crumb), Art.Line(Art.Dark(crumb, 0.45), 1.1), slice);
        dc.Pop();
    }
    static readonly Geometry slice = Art.Path("M-5,5 V-2 C-8,-4 -6,-7 -3,-7 H4 C8,-7 8,-3 6,-2 V5 Z");

    // Fills the little window. words is shown along the bottom, and may be null.
    public static void Fly(DrawingContext dc, Scene s, string words, double brown)
    {
        dc.PushClip(new RectangleGeometry(screen));
        dc.DrawRectangle(Brushes.Black, null, screen);
        double t = s.Phase + 3;
        for (int i = 0; i < 7; i++)
        {
            bool bread = i % 3 == 2;
            double u = Art.Frac(t * (0.075 + 0.02 * Art.Noise(i + 3)) + i * 0.29), lane = (i * 47 + 10) % 120;
            double x = 125 - 150 * u, y = lane - 42 + 84 * u;
            if (bread) Toast(dc, x, y, 1, brown);
            else
            {
                double beat = Math.Floor(Art.Frac(t * 1.3 + i * 0.37) * 4); // four drawings, like the originals of the time
                Toaster(dc, x, y, 0.95 + 0.25 * Art.Noise(i), beat == 0 ? 0 : beat == 2 ? 1 : 0.4);
            }
        }
        if (words != null)
        {
            dc.DrawRectangle(Art.Solid(Color.FromArgb(200, 0, 0, 0)), null, new Rect(screen.X, screen.Bottom - 15, screen.Width, 15));
            Pieces.Text(dc, words, "Microsoft Sans Serif", 9, s.Alarm ? Color.FromRgb(255, 110, 90) : Colors.White, 50, screen.Bottom - 7.5, true);
        }
        dc.Pop();
    }
}
