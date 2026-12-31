using System.Drawing.Drawing2D;

namespace LiteRec.Controls;

/// <summary>Success banner shown after a recording finishes. Clicking it opens the video.</summary>
internal sealed class LastFileBanner : Control
{
    private string _filePath = "";
    private string _fileName = "";
    private string _sizeText = "";
    private bool _hover;
    private readonly Font _titleFont;
    private readonly Font _subFont;

    public event Action<string>? OpenRequested;

    public LastFileBanner()
    {
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw |
            ControlStyles.Selectable, true);
        BackColor = Theme.Background;
        Cursor = Cursors.Hand;
        TabStop = true;
        _titleFont = new Font(Theme.UiFont, 9.5f, FontStyle.Bold, GraphicsUnit.Point);
        _subFont = new Font(Theme.UiFont, 8.3f, FontStyle.Regular, GraphicsUnit.Point);
    }

    public string FilePath
    {
        get => _filePath;
        set
        {
            _filePath = value ?? "";
            _fileName = string.IsNullOrEmpty(_filePath) ? "" : Path.GetFileName(_filePath);
            _sizeText = FormatSize(_filePath);
            Invalidate();
        }
    }

    private static string FormatSize(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                long bytes = new FileInfo(path).Length;
                double mb = bytes / (1024.0 * 1024.0);
                if (mb >= 1024)
                {
                    return $"{mb / 1024.0:0.00} GB · 点击打开";
                }
                if (mb >= 10)
                {
                    return $"{mb:0.0} MB · 点击打开";
                }
                return $"{mb:0.00} MB · 点击打开";
            }
        }
        catch
        {
            // Fall through to the generic caption.
        }
        return "点击打开";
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
        base.OnClick(e);
        if (!string.IsNullOrEmpty(_filePath))
        {
            OpenRequested?.Invoke(_filePath);
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space)
        {
            e.Handled = true;
            if (!string.IsNullOrEmpty(_filePath))
            {
                OpenRequested?.Invoke(_filePath);
            }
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

        var rect = new RectangleF(0.5f * s, 0.5f * s, Width - s, Height - s);
        using GraphicsPath path = Theme.RoundedRect(rect, 11f * s);
        using (var fill = new SolidBrush(_hover ? Color.FromArgb(223, 244, 232) : Theme.SuccessBg))
        using (var border = new Pen(Focused ? Color.FromArgb(110, Theme.Success) : Theme.SuccessBorder, (Focused ? 1.5f : 1f) * s))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        // Check badge
        float d = 24f * s;
        var badge = new RectangleF(13f * s, (Height - d) / 2f, d, d);
        using (var badgeFill = new SolidBrush(Theme.Success))
        {
            g.FillEllipse(badgeFill, badge);
        }
        using (var check = new Pen(Color.White, 2.1f * s)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
            LineJoin = LineJoin.Round,
        })
        {
            g.DrawLines(check, new[]
            {
                new PointF(badge.X + 6.4f * s, badge.Y + 12.4f * s),
                new PointF(badge.X + 10.6f * s, badge.Y + 16.5f * s),
                new PointF(badge.X + 17.6f * s, badge.Y + 8.6f * s),
            });
        }

        float textLeft = 46f * s;
        float rightPad = 46f * s;
        float textWidth = Math.Max(10f, Width - textLeft - rightPad);
        var titleRect = Rectangle.Round(new RectangleF(textLeft, 3f * s, textWidth, 20f * s));
        var subRect = Rectangle.Round(new RectangleF(textLeft, 21f * s, textWidth, 18f * s));
        TextRenderer.DrawText(
            g,
            string.IsNullOrEmpty(_fileName) ? "录制完成" : _fileName,
            _titleFont,
            titleRect,
            Theme.TextPrimary,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(
            g,
            string.IsNullOrEmpty(_sizeText) ? "点击打开" : _sizeText,
            _subFont,
            subRect,
            Color.FromArgb(64, 122, 92),
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);

        var openRect = Rectangle.Round(new RectangleF(Width - 52f * s, 0, 40f * s, Height));
        TextRenderer.DrawText(
            g,
            "打开 ›",
            _subFont,
            openRect,
            Theme.Success,
            TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
            _subFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
