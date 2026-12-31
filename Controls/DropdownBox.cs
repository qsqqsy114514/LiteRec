using System.Drawing.Drawing2D;

namespace LiteRec.Controls;

/// <summary>A flat, owner-drawn select box with a consistent white dropdown menu.</summary>
internal sealed class DropdownBox : Control
{
    private readonly List<string> _items = new();
    private readonly ContextMenuStrip _menu;
    private int _selectedIndex = -1;
    private bool _hover;
    private bool _menuOpen;

    public event EventHandler? SelectionChanged;

    public DropdownBox()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.Selectable, true);
        BackColor = Color.White;
        Cursor = Cursors.Hand;
        TabStop = true;

        _menu = new ContextMenuStrip
        {
            ShowImageMargin = false,
            ShowCheckMargin = true,
            BackColor = Color.White,
            ForeColor = Theme.TextPrimary,
            Padding = new Padding(4, 4, 4, 4),
            Renderer = new ToolStripProfessionalRenderer(new MenuColors()),
        };
        _menu.Closed += (_, _) =>
        {
            _menuOpen = false;
            Invalidate();
        };
    }

    public int SelectedIndex
    {
        get => _selectedIndex;
        set
        {
            int clamped = _items.Count == 0 ? -1 : Math.Clamp(value, 0, _items.Count - 1);
            if (clamped != _selectedIndex)
            {
                _selectedIndex = clamped;
                Invalidate();
            }
        }
    }

    public string SelectedText => _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : "";

    public void SetItems(IEnumerable<string> items, int selectedIndex)
    {
        _items.Clear();
        _items.AddRange(items);
        _selectedIndex = _items.Count == 0 ? -1 : Math.Clamp(selectedIndex, 0, _items.Count - 1);
        Invalidate();
    }

    private void Select(int index, bool notify)
    {
        if (index < 0 || index >= _items.Count || index == _selectedIndex)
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

    private void OpenMenu()
    {
        if (!Enabled || _items.Count == 0 || _menuOpen)
        {
            return;
        }

        _menu.Font = Font;
        _menu.Items.Clear();
        for (int i = 0; i < _items.Count; i++)
        {
            int index = i;
            var item = new ToolStripMenuItem(_items[i])
            {
                Checked = i == _selectedIndex,
                ForeColor = Theme.TextPrimary,
                Padding = new Padding(4, 7, 10, 7),
            };
            item.Click += (_, _) =>
            {
                Select(index, notify: true);
                Focus();
            };
            _menu.Items.Add(item);
        }

        _menu.MinimumSize = new Size(Width, 0);
        _menuOpen = true;
        Invalidate();
        _menu.Show(this, new Point(0, Height + (int)Math.Round(2f * Theme.S(this))));
    }

    protected override void OnFontChanged(EventArgs e)
    {
        base.OnFontChanged(e);
        _menu.Font = Font;
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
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

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left && Enabled)
        {
            Focus();
            OpenMenu();
        }
    }

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (!Enabled || _items.Count == 0)
        {
            return;
        }
        int step = e.Delta > 0 ? -1 : 1;
        Select(Math.Clamp(_selectedIndex + step, 0, _items.Count - 1), notify: true);
    }

    protected override bool IsInputKey(Keys keyData)
    {
        Keys key = keyData & Keys.KeyCode;
        return key is Keys.Up or Keys.Down or Keys.Home or Keys.End || base.IsInputKey(keyData);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!Enabled || _items.Count == 0)
        {
            return;
        }
        switch (e.KeyCode)
        {
            case Keys.Space:
            case Keys.Enter:
            case Keys.F4:
                e.Handled = true;
                OpenMenu();
                break;
            case Keys.Up:
                e.Handled = true;
                Select(Math.Max(0, _selectedIndex - 1), notify: true);
                break;
            case Keys.Down:
                e.Handled = true;
                Select(Math.Min(_items.Count - 1, _selectedIndex + 1), notify: true);
                break;
            case Keys.Home:
                e.Handled = true;
                Select(0, notify: true);
                break;
            case Keys.End:
                e.Handled = true;
                Select(_items.Count - 1, notify: true);
                break;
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

        var rect = new RectangleF(0.5f * s, 0.5f * s, Width - s, Height - s);
        bool highlight = Enabled && (_hover || _menuOpen || Focused);
        Color fillColor = Enabled ? Color.White : Color.FromArgb(247, 248, 250);
        Color borderColor = !Enabled
            ? Color.FromArgb(232, 236, 242)
            : Focused || _menuOpen
                ? Color.FromArgb(150, Theme.Accent)
                : _hover
                    ? Theme.ControlBorderHover
                    : Theme.ControlBorder;

        using (GraphicsPath path = Theme.RoundedRect(rect, 9f * s))
        using (var fill = new SolidBrush(fillColor))
        using (var border = new Pen(borderColor, (Focused || _menuOpen ? 1.5f : 1f) * s))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        float textLeft = 12f * s;
        float chevronArea = 30f * s;
        var textRect = Rectangle.Round(new RectangleF(textLeft, 0, Math.Max(0, Width - textLeft - chevronArea), Height));
        TextRenderer.DrawText(
            g,
            SelectedText,
            Font,
            textRect,
            Enabled ? Theme.TextPrimary : Theme.TextFaint,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        float cx = Width - 17f * s;
        float cy = Height / 2f + 1f * s;
        float w = 4.5f * s;
        float h = 2.6f * s;
        using var chevron = new Pen(Enabled ? Theme.TextSecondary : Theme.TextFaint, 1.7f * s)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        };
        g.DrawLines(chevron, new[]
        {
            new PointF(cx - w, cy - h),
            new PointF(cx, cy + h),
            new PointF(cx + w, cy - h),
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _menu.Dispose();
        }
        base.Dispose(disposing);
    }

    private sealed class MenuColors : ProfessionalColorTable
    {
        public override Color MenuBorder => Theme.CardBorder;
        public override Color MenuItemBorder => Theme.HoverFill;
        public override Color MenuItemSelected => Theme.HoverFill;
        public override Color MenuItemSelectedGradientBegin => Theme.HoverFill;
        public override Color MenuItemSelectedGradientEnd => Theme.HoverFill;
        public override Color ToolStripDropDownBackground => Color.White;
        public override Color ImageMarginGradientBegin => Color.White;
        public override Color ImageMarginGradientMiddle => Color.White;
        public override Color ImageMarginGradientEnd => Color.White;
        public override Color CheckBackground => Color.White;
        public override Color CheckSelectedBackground => Theme.HoverFill;
        public override Color CheckPressedBackground => Theme.HoverFill;
    }
}
