using System.Drawing.Drawing2D;

namespace LiteRec.Controls;

/// <summary>Compact pill-style multi-choice selector.</summary>
internal sealed class SegmentedControl : Control
{
    private string[] _items = Array.Empty<string>();
    private int _selectedIndex;
    private int _hoverIndex = -1;
    private Font? _boldFont;

    public event EventHandler? SelectionChanged;

    public SegmentedControl()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.Selectable, true);
        BackColor = Color.White;
        Cursor = Cursors.Hand;
        TabStop = true;
    }

    public string[] Items
    {
        get => _items;
        set
        {
            _items = value ?? Array.Empty<string>();
            if (_selectedIndex >= _items.Length)
            {
                _selectedIndex = Math.Max(0, _items.Length - 1);
            }
            Invalidate();
        }
    }

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            int clamped = _items.Length == 0 ? -1 : Math.Clamp(value, 0, _items.Length - 1);
            if (clamped != _selectedIndex)
            {
                _selectedIndex = clamped;
                Invalidate();
            }
        }
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        _boldFont?.Dispose();
        _boldFont = null;
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        Invalidate();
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

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int index = IndexAt(e.X);
        if (index != _hoverIndex)
        {
            _hoverIndex = index;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_hoverIndex != -1)
        {
            _hoverIndex = -1;
            Invalidate();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left || !Enabled)
        {
            return;
        }
        Focus();
        int index = IndexAt(e.X);
        if (index >= 0)
        {
            Select(index, notify: true);
        }
    }

    protected override bool IsInputKey(Keys keyData)
    {
        Keys key = keyData & Keys.KeyCode;
        return key is Keys.Left or Keys.Right or Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!Enabled || _items.Length == 0)
        {
            return;
        }
        int next = _selectedIndex;
        switch (e.KeyCode)
        {
            case Keys.Left:
            case Keys.Up:
                next = Math.Max(0, _selectedIndex - 1);
                break;
            case Keys.Right:
            case Keys.Down:
                next = Math.Min(_items.Length - 1, _selectedIndex + 1);
                break;
            case Keys.Home:
                next = 0;
                break;
            case Keys.End:
                next = _items.Length - 1;
                break;
            default:
                return;
        }
        e.Handled = true;
        Select(next, notify: true);
    }

    private void Select(int index, bool notify)
    {
        if (index < 0 || index >= _items.Length || index == _selectedIndex)
        {
            return;
        }
        _selectedIndex = index;
        Invalidate();
        if (notify)
        {
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    private int IndexAt(int x)
    {
        if (_items.Length == 0)
        {
            return -1;
        }
        float s = Theme.S(this);
        float pad = 3f * s;
        float segWidth = (Width - 2f * pad) / _items.Length;
        if (x < pad || x > Width - pad)
        {
            return -1;
        }
        return Math.Clamp((int)((x - pad) / segWidth), 0, _items.Length - 1);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = Theme.S(this);
        if (BackColor.A > 0)
        {
            using var bg = new SolidBrush(BackColor);
            g.FillRectangle(bg, ClientRectangle);
        }

        var track = new RectangleF(0.5f * s, 0.5f * s, Width - s, Height - s);
        using (GraphicsPath trackPath = Theme.RoundedRect(track, 10f * s))
        using (var trackBrush = new SolidBrush(Enabled ? Theme.Track : Color.FromArgb(243, 245, 248)))
        {
            g.FillPath(trackBrush, trackPath);
        }

        if (_items.Length == 0)
        {
            return;
        }

        float pad = 3f * s;
        float segWidth = (Width - 2f * pad) / _items.Length;
        float segHeight = Height - 2f * pad;
        _boldFont ??= new Font(Font, FontStyle.Bold);

        for (int i = 0; i < _items.Length; i++)
        {
            var seg = new RectangleF(pad + i * segWidth, pad, segWidth, segHeight);

            if (i == _selectedIndex)
            {
                using GraphicsPath thumb = Theme.RoundedRect(seg, 8f * s);
                using var thumbFill = new SolidBrush(Enabled ? Color.White : Color.FromArgb(250, 251, 252));
                using var thumbBorder = new Pen(Enabled ? Color.FromArgb(214, 222, 232) : Color.FromArgb(230, 234, 240), s);
                g.FillPath(thumbFill, thumb);
                g.DrawPath(thumbBorder, thumb);
            }
            else if (i == _hoverIndex && Enabled)
            {
                using GraphicsPath hover = Theme.RoundedRect(seg, 8f * s);
                using var hoverFill = new SolidBrush(Color.FromArgb(229, 234, 242));
                g.FillPath(hoverFill, hover);
            }

            Color textColor;
            if (!Enabled)
            {
                textColor = Theme.TextFaint;
            }
            else if (i == _selectedIndex)
            {
                textColor = Theme.TextPrimary;
            }
            else
            {
                textColor = Theme.TextSecondary;
            }

            var textRect = Rectangle.Round(seg);
            TextRenderer.DrawText(
                g,
                _items[i],
                i == _selectedIndex ? _boldFont : Font,
                textRect,
                textColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        if (Focused)
        {
            var focusRect = new RectangleF(1.5f * s, 1.5f * s, Width - 3f * s, Height - 3f * s);
            using GraphicsPath focusPath = Theme.RoundedRect(focusRect, 9f * s);
            using var focusPen = new Pen(Color.FromArgb(150, Theme.Accent), 1.5f * s);
            g.DrawPath(focusPen, focusPath);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _boldFont?.Dispose();
            _boldFont = null;
        }
        base.Dispose(disposing);
    }
}
