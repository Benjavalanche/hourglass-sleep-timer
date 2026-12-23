// The right-click menu, in the current theme's colors.
using System;
using System.Drawing;
using System.Windows.Forms;

public class MenuLook : ToolStripProfessionalRenderer
{
    class Colors : ProfessionalColorTable
    {
        public Color Back, Pick, Line;
        public override Color ToolStripDropDownBackground { get { return Back; } }
        public override Color ImageMarginGradientBegin { get { return Back; } }
        public override Color ImageMarginGradientMiddle { get { return Back; } }
        public override Color ImageMarginGradientEnd { get { return Back; } }
        public override Color MenuBorder { get { return Line; } }
        public override Color MenuItemBorder { get { return Pick; } }
        public override Color MenuItemSelected { get { return Pick; } }
        public override Color SeparatorDark { get { return Line; } }
        public override Color SeparatorLight { get { return Back; } }
    }

    readonly Color ink, pickInk, faint;

    public MenuLook(System.Windows.Media.Color back, System.Windows.Media.Color text, System.Windows.Media.Color pick, System.Windows.Media.Color pickText)
        : base(new Colors { Back = To(back), Pick = To(pick), Line = To(Art.Mix(back, text, 0.25)) })
    {
        ink = To(text);
        pickInk = To(pickText);
        faint = To(Art.Mix(back, text, 0.45));
        RoundedEdges = false;
    }

    static Color To(System.Windows.Media.Color c) { return Color.FromArgb(c.R, c.G, c.B); }
    Color InkFor(ToolStripItem i) { return !i.Enabled ? faint : i.Selected || i.Pressed ? pickInk : ink; }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        // Drawn here because the base class ignores the color for items that are turned off.
        TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, InkFor(e.Item), e.TextFormat);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = InkFor(e.Item);
        base.OnRenderArrow(e);
    }

    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
    {
        Rectangle r = e.ImageRectangle;
        using (Pen p = new Pen(InkFor(e.Item), Math.Max(1.6f, r.Width / 9f)))
            e.Graphics.DrawLines(p, new[] { new PointF(r.X + r.Width * 0.2f, r.Y + r.Height * 0.52f), new PointF(r.X + r.Width * 0.42f, r.Y + r.Height * 0.74f), new PointF(r.X + r.Width * 0.8f, r.Y + r.Height * 0.28f) });
    }
}
