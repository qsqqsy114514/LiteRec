using System.Drawing.Drawing2D;

namespace LiteRec.Controls;

/// <summary>Minimal animated-free toggle switch (animation would be visual noise, not value).</summary>
internal sealed class ToggleSwitch : Control
{
    private bool _checked;
    private bool _hover;

    public event EventHandler? CheckedChanged;

    public ToggleSwitch()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.Selectable, true);
        BackColor = Color.White;
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked != value)
            {
                _checked = value;
                Invalidate();
            }
        }
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        _hover = false;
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
        Invalidate();
    }

    protected override void OnClick(EventArgs e)
    {
        if (!Enabled)
        {
            return;
        }
        Focus();
        _checked = !_checked;
        Invalidate();
        base.OnClick(e);
        CheckedChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Enabled && e.KeyCode == Keys.Space)
        {
            e.Handled = true;
            _checked = !_checked;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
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

        var track = new RectangleF(0.5f * s, 0.5f * s, Width - s, Height - s);
        Color trackColor;
        if (!Enabled)
        {
            trackColor = _checked ? Color.FromArgb(240, 185, 188) : Color.FromArgb(226, 231, 238);
        }
        else if (_checked)
        {
            trackColor = _hover ? Theme.AccentHover : Theme.Accent;
        }
        else
        {
            trackColor = _hover ? Color.FromArgb(184, 194, 207) : Color.FromArgb(198, 207, 220);
        }

        using (GraphicsPath path = Theme.RoundedRect(track, track.Height / 2f))
        using (var fill = new SolidBrush(trackColor))
        using (var border = new Pen(Color.FromArgb(26, 0, 0, 0), s))
        {
            g.FillPath(fill, path);
            if (Enabled && _checked)
            {
                g.DrawPath(border, path);
            }
        }

        float pad = 3f * s;
        float thumbSize = Height - 2f * pad;
        float thumbX = _checked ? Width - pad - thumbSize : pad;
        var shadowRect = new RectangleF(thumbX, pad + 1f * s, thumbSize, thumbSize);
        using (var shadow = new SolidBrush(Color.FromArgb(34, 16, 24, 40)))
        {
            g.FillEllipse(shadow, shadowRect);
        }
        var thumbRect = new RectangleF(thumbX, pad, thumbSize, thumbSize);
        using (var thumb = new SolidBrush(Enabled ? Color.White : Color.FromArgb(248, 249, 251)))
        {
            g.FillEllipse(thumb, thumbRect);
        }

        if (Focused)
        {
            var focus = new RectangleF(-0.5f * s, -0.5f * s, Width + s, Height + s);
            using GraphicsPath focusPath = Theme.RoundedRect(focus, focus.Height / 2f);
            using var focusPen = new Pen(Color.FromArgb(150, Theme.Accent), 1.5f * s);
            g.DrawPath(focusPen, focusPath);
        }
    }
}
