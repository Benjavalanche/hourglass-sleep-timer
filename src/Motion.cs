// Movement in the main window: settings sliding out, and pages easing in.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

public partial class TimerApp
{
    readonly TranslateTransform rootMove = new TranslateTransform(), paneMove = new TranslateTransform(), pageMove = new TranslateTransform();
    DispatcherTimer slide;
    bool closing; // settings are sliding shut

    // Off, smooth or springy. Windows' own "Animation effects" switch turns it off too.
    int Motion { get { return SystemParameters.ClientAreaAnimation ? Settings.GetInt("motion", 1, 0, 2) : 0; } }

    void BuildMotion()
    {
        Find<UIElement>("Root").RenderTransform = rootMove;
        Find<UIElement>("SettingsPane").RenderTransform = paneMove;
        page.RenderTransform = pageMove;
        slide = new DispatcherTimer();
        slide.Tick += delegate { if (closing) ShowSettings(false); else EndSlide(); };
    }

    void ToggleSettings() { SlideSettings(closing || !SettingsShown); }

    public void SlideSettings(bool on)
    {
        if (on && closing) { EndSlide(); return; } // changed their mind: just stay open
        if (on == SettingsShown || closing) return;
        if (Motion == 0 || !MainShown) { ShowSettings(on); return; }
        bool normal = Window.WindowState == WindowState.Normal;
        double left = Window.Left, width = Window.ActualWidth;
        if (on)
        {
            ShowSettings(true);
            Window.UpdateLayout(); // the slow part first, so none of the movement is skipped
            Slide(true, normal ? left - Window.Left : 0, normal ? Window.ActualWidth - width : 0);
            return;
        }
        double extra = !normal ? 0 : plainWidth > 0 ? width - plainWidth : PaneWidth * zoom;
        int dock = Settings.GetInt("dock", -1, -1, 8);
        closing = true;
        Slide(false, !normal ? 0 : dock >= 0 ? extra * (dock % 3) / 2 : shifted, extra);
    }

    // The window is already full size. The visible part grows into it from where the timer was, or shrinks back.
    void Slide(bool open, double shift, double extra)
    {
        TimeSpan time = TimeSpan.FromMilliseconds(open ? Motion == 2 ? 420 : 280 : 200);
        IEasingFunction ease;
        if (open && Motion == 2) { BackEase b = new BackEase(); b.Amplitude = 0.25; b.EasingMode = EasingMode.EaseOut; ease = b; }
        else { CubicEase c = new CubicEase(); c.EasingMode = open ? EasingMode.EaseOut : EasingMode.EaseInOut; ease = c; }
        FrameworkElement back = Find<FrameworkElement>("Backdrop"), header = Find<FrameworkElement>("Header");
        Thickness wide = header.Margin, narrow = new Thickness(wide.Left, wide.Top, wide.Right + extra / zoom, wide.Bottom);
        Animate(rootMove, TranslateTransform.XProperty, shift, 0, open, time, ease);
        Animate(back, FrameworkElement.MarginProperty, new Thickness(0, 0, extra, 0), new Thickness(), open, time, ease);
        Animate(header, FrameworkElement.MarginProperty, narrow, wide, open, time, ease);
        Animate(paneMove, TranslateTransform.XProperty, -36, 0, open, time, ease);
        Animate(Find<UIElement>("SettingsPane"), UIElement.OpacityProperty, 0, 1, open, time, open ? (IEasingFunction)new QuadraticEase { EasingMode = EasingMode.EaseIn } : new QuadraticEase { EasingMode = EasingMode.EaseOut });
        slide.Interval = time + TimeSpan.FromMilliseconds(10);
        slide.Start();
    }

    static void Animate(IAnimatable what, DependencyProperty p, object shut, object open, bool opening, TimeSpan time, IEasingFunction ease)
    {
        AnimationTimeline a;
        if (shut is Thickness)
        {
            ThicknessAnimation t = new ThicknessAnimation((Thickness)(opening ? shut : open), (Thickness)(opening ? open : shut), time);
            t.EasingFunction = ease;
            a = t;
        }
        else
        {
            DoubleAnimation d = new DoubleAnimation(Convert.ToDouble(opening ? shut : open), Convert.ToDouble(opening ? open : shut), time);
            d.EasingFunction = ease;
            a = d;
        }
        what.BeginAnimation(p, a);
    }

    // Drops every running animation, leaving the real values.
    void EndSlide()
    {
        slide.Stop();
        closing = false;
        rootMove.BeginAnimation(TranslateTransform.XProperty, null);
        paneMove.BeginAnimation(TranslateTransform.XProperty, null);
        Find<UIElement>("Backdrop").BeginAnimation(FrameworkElement.MarginProperty, null);
        Find<UIElement>("Header").BeginAnimation(FrameworkElement.MarginProperty, null);
        Find<UIElement>("SettingsPane").BeginAnimation(UIElement.OpacityProperty, null);
    }

    void EasePage()
    {
        if (Motion == 0 || !MainShown || slide.IsEnabled) return;
        CubicEase ease = new CubicEase();
        ease.EasingMode = EasingMode.EaseOut;
        DoubleAnimation fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(180), FillBehavior.Stop), rise = new DoubleAnimation(12, 0, TimeSpan.FromMilliseconds(220), FillBehavior.Stop);
        fade.EasingFunction = rise.EasingFunction = ease;
        page.BeginAnimation(UIElement.OpacityProperty, fade);
        pageMove.BeginAnimation(TranslateTransform.YProperty, rise);
    }
}
