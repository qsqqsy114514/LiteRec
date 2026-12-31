using System.Drawing.Drawing2D;

namespace LiteRec.Controls;

/// <summary>Rounded white panel used as a settings card.</summary>
internal sealed class CardPanel : Panel
{
    public CardPanel()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Theme.Background;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = Theme.S(this);
        float inset = 0.5f * s;
        var rect = new RectangleF(inset, inset, Width - 2 * inset, Height - 2 * inset);
        using GraphicsPath path = Theme.RoundedRect(rect, 14f * s);
        using var fill = new SolidBrush(Theme.Card);
        using var border = new Pen(Theme.CardBorder, s);
        g.FillPath(fill, path);
        g.DrawPath(border, path);
    }
}
