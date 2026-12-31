using System.Drawing.Drawing2D;

namespace LiteRec.Controls;

internal enum PillButtonStyle
{
    Secondary,
    Quiet,
    AccentSoft,
}

/// <summary>Small rounded button used for secondary actions (change folder, select region, ...).</summary>
internal sealed class PillButton : Control
{
    private bool _hover;
    private bool _pressed;

    public PillButtonStyle Style { get; set; } = PillButtonStyle.Secondary;

    public PillButton()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.Selectable, true);
        BackColor = Color.White;
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        _hover = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnTextChanged(EventArgs e)
    {
        base.OnTextChanged(e);
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        _hover = true;
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hover = false;
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && Enabled)
        {
            Focus();
            _pressed = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _pressed = false;
        Invalidate();
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture)
        {
            _pressed = false;
            Invalidate();
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Enabled && (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space))
        {
            e.Handled = true;
            _pressed = true;
            Invalidate();
            OnClick(EventArgs.Empty);
            _pressed = false;
            Invalidate();
        }
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = Theme.S(this);

        using (var bg = new SolidBrush(Parent?.BackColor ?? Color.White))
        {
            g.FillRectangle(bg, ClientRectangle);
        }

        Color fill;
        Color border;
        Color text;
        bool drawBorder = true;

        if (!Enabled)
        {
            fill = Style == PillButtonStyle.AccentSoft ? Color.FromArgb(250, 244, 244) : Color.FromArgb(247, 248, 250);
            border = Color.FromArgb(232, 236, 242);
            text = Theme.TextFaint;
        }
        else
        {
            switch (Style)
            {
                case PillButtonStyle.AccentSoft:
                    fill = _pressed ? Color.FromArgb(255, 218, 219) : _hover ? Color.FromArgb(255, 230, 230) : Theme.AccentSoft;
                    border = _pressed ? Color.FromArgb(255, 172, 176) : _hover ? Theme.AccentSoftBorder : Color.FromArgb(255, 220, 222);
                    text = Theme.AccentSoftText;
                    break;
                case PillButtonStyle.Quiet:
                    fill = _pressed ? Color.FromArgb(226, 231, 239) : _hover ? Theme.HoverFill : Color.White;
                    border = _hover || _pressed ? Theme.HoverFill : Color.White;
                    text = _hover ? Theme.TextPrimary : Color.FromArgb(74, 86, 104);
                    break;
                default:
                    fill = _pressed ? Color.FromArgb(235, 239, 245) : _hover ? Color.FromArgb(248, 250, 252) : Color.White;
                    border = _pressed ? Theme.ControlBorderHover : _hover ? Theme.ControlBorderHover : Theme.ControlBorder;
                    text = Theme.TextPrimary;
                    break;
            }
        }

        var rect = new RectangleF(0.5f * s, 0.5f * s, Width - s, Height - s);
        using (GraphicsPath path = Theme.RoundedRect(rect, 9f * s))
        using (var fillBrush = new SolidBrush(fill))
        using (var borderPen = new Pen(border, s))
        {
            g.FillPath(fillBrush, path);
            if (drawBorder)
            {
                g.DrawPath(borderPen, path);
            }
        }

        var textRect = new Rectangle(0, 0, Width, Height);
        TextRenderer.DrawText(
            g,
            Text,
            Font,
            textRect,
            text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);

        if (Focused)
        {
            var focusRect = new RectangleF(1.5f * s, 1.5f * s, Width - 3f * s, Height - 3f * s);
            using GraphicsPath focusPath = Theme.RoundedRect(focusRect, 8f * s);
            using var focusPen = new Pen(Color.FromArgb(160, Theme.Accent), 1.5f * s);
            g.DrawPath(focusPen, focusPath);
        }
    }
}
