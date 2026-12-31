using System.Drawing.Drawing2D;

namespace LiteRec.Controls;

/// <summary>The single primary action: a big red record button with an inline hotkey badge.</summary>
internal sealed class AccentButton : Control
{
    private bool _hover;
    private bool _pressed;

    public string HotkeyText { get; set; } = "F9";

    public AccentButton()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.Selectable, true);
        BackColor = Theme.Background;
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

        using (var bg = new SolidBrush(Parent?.BackColor ?? Theme.Background))
        {
            g.FillRectangle(bg, ClientRectangle);
        }

        var rect = new RectangleF(0, 0, Width, Height);
        using GraphicsPath path = Theme.RoundedRect(rect, 13f * s);

        if (!Enabled)
        {
            using var disabled = new SolidBrush(Color.FromArgb(203, 209, 219));
            g.FillPath(disabled, path);
        }
        else
        {
            Color top, bottom;
            if (_pressed)
            {
                top = Color.FromArgb(196, 47, 53);
                bottom = Color.FromArgb(184, 42, 48);
            }
            else if (_hover)
            {
                top = Color.FromArgb(234, 82, 87);
                bottom = Color.FromArgb(213, 55, 61);
            }
            else
            {
                top = Color.FromArgb(240, 91, 96);
                bottom = Color.FromArgb(220, 60, 66);
            }
            using var gradient = new LinearGradientBrush(
                new PointF(0, 0),
                new PointF(0, Height),
                top,
                bottom);
            g.FillPath(gradient, path);

            using var highlight = new Pen(Color.FromArgb(38, 255, 255, 255), s);
            var inner = new RectangleF(0.5f * s, 0.5f * s, Width - s, Height - s);
            using GraphicsPath innerPath = Theme.RoundedRect(inner, 12.5f * s);
            g.DrawPath(highlight, innerPath);
        }

        Color content = Enabled ? Color.White : Color.FromArgb(248, 249, 251);
        float dotSize = 9f * s;
        string label = string.IsNullOrEmpty(Text) ? "开始录制" : Text;
        Size textSize = TextRenderer.MeasureText(g, label, Font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        float gap = 9f * s;
        float groupWidth = dotSize + gap + textSize.Width;
        float groupLeft = (Width - groupWidth) / 2f;

        using (var dotBrush = new SolidBrush(content))
        {
            g.FillEllipse(dotBrush, groupLeft, (Height - dotSize) / 2f, dotSize, dotSize);
        }

        var textRect = Rectangle.Round(new RectangleF(groupLeft + dotSize + gap, 0, textSize.Width + 2, Height));
        TextRenderer.DrawText(
            g,
            label,
            Font,
            textRect,
            content,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        if (!string.IsNullOrEmpty(HotkeyText))
        {
            var badgeFont = new Font(Font.FontFamily, 8.5f, FontStyle.Bold);
            try
            {
                float bw = 38f * s;
                float bh = 24f * s;
                var badge = new RectangleF(Width - 16f * s - bw, (Height - bh) / 2f, bw, bh);
                using GraphicsPath badgePath = Theme.RoundedRect(badge, 7f * s);
                using var badgeFill = new SolidBrush(Enabled ? Color.FromArgb(46, 255, 255, 255) : Color.FromArgb(40, 255, 255, 255));
                using var badgeBorder = new Pen(Enabled ? Color.FromArgb(92, 255, 255, 255) : Color.FromArgb(70, 255, 255, 255), s);
                g.FillPath(badgeFill, badgePath);
                g.DrawPath(badgeBorder, badgePath);
                var badgeRect = Rectangle.Round(badge);
                TextRenderer.DrawText(
                    g,
                    HotkeyText,
                    badgeFont,
                    badgeRect,
                    content,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }
            finally
            {
                badgeFont.Dispose();
            }
        }

        if (Focused && Enabled)
        {
            var focusRect = new RectangleF(3f * s, 3f * s, Width - 6f * s, Height - 6f * s);
            using GraphicsPath focusPath = Theme.RoundedRect(focusRect, 10.5f * s);
            using var focusPen = new Pen(Color.FromArgb(180, 255, 255, 255), 1.5f * s)
            {
                DashStyle = DashStyle.Dot,
            };
            g.DrawPath(focusPen, focusPath);
        }
    }
}
