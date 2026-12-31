using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace LiteRec.Forms;

/// <summary>
/// Full-monitor overlay for drawing a capture region. A frozen screenshot is dimmed so the
/// selected area stands out; the result is reported in display-local physical pixels.
/// </summary>
internal sealed class RegionSelectorForm : Form
{
    public const int MinRegionSize = 64;

    private readonly Rectangle _monitorBounds;
    private readonly Bitmap? _screenshot;
    private Rectangle _selection = Rectangle.Empty;
    private Rectangle _dragRect = Rectangle.Empty;
    private Point _dragStart;
    private Point _hoverPoint = Point.Empty;
    private bool _dragging;
    private bool _hasHover;
    private bool _tooSmall;
    private readonly Font _hintFont;
    private readonly Font _tagFont;

    public Rectangle SelectedRegion { get; private set; }

    public RegionSelectorForm(Rectangle monitorBounds)
    {
        _monitorBounds = monitorBounds;

        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = monitorBounds;
        ShowInTaskbar = false;
        TopMost = true;
        KeyPreview = true;
        Text = "选择录制区域";
        BackColor = Color.FromArgb(18, 22, 30);
        Cursor = Cursors.Cross;
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);

        _hintFont = new Font(Theme.UiFont, 10.5f, FontStyle.Bold, GraphicsUnit.Point);
        _tagFont = new Font(Theme.UiFont, 9.5f, FontStyle.Bold, GraphicsUnit.Point);

        if (monitorBounds.Width > 0 && monitorBounds.Height > 0)
        {
            try
            {
                var bmp = new Bitmap(monitorBounds.Width, monitorBounds.Height, PixelFormat.Format32bppPArgb);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.CopyFromScreen(monitorBounds.Left, monitorBounds.Top, 0, 0, monitorBounds.Size, CopyPixelOperation.SourceCopy);
                }
                _screenshot = bmp;
            }
            catch
            {
                _screenshot = null;
            }
        }
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        Activate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Escape)
        {
            e.Handled = true;
            DialogResult = DialogResult.Cancel;
            Close();
        }
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button != MouseButtons.Left)
        {
            return;
        }
        _tooSmall = false;
        _dragging = true;
        _hasHover = true;
        _dragStart = ClampToClient(e.Location);
        _hoverPoint = _dragStart;
        _dragRect = new Rectangle(_dragStart, Size.Empty);
        Capture = true;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _hoverPoint = ClampToClient(e.Location);
        _hasHover = true;
        if (_dragging)
        {
            _dragRect = Normalize(_dragStart, _hoverPoint);
        }
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!_dragging || e.Button != MouseButtons.Left)
        {
            return;
        }

        _dragging = false;
        Capture = false;
        _dragRect = Normalize(_dragStart, ClampToClient(e.Location));

        Rectangle candidate = ClientRectToPixels(_dragRect);
        if (candidate.Width < MinRegionSize || candidate.Height < MinRegionSize)
        {
            _dragRect = Rectangle.Empty;
            _selection = Rectangle.Empty;
            _tooSmall = true;
            Invalidate();
            return;
        }

        _selection = _dragRect;
        SelectedRegion = candidate;
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (!_dragging)
        {
            _hasHover = false;
            Invalidate();
        }
    }

    private Point ClampToClient(Point p) =>
        new(Math.Clamp(p.X, 0, Math.Max(0, ClientSize.Width - 1)), Math.Clamp(p.Y, 0, Math.Max(0, ClientSize.Height - 1)));

    private static Rectangle Normalize(Point a, Point b)
    {
        int x = Math.Min(a.X, b.X);
        int y = Math.Min(a.Y, b.Y);
        return new Rectangle(x, y, Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
    }

    private Rectangle ClientRectToPixels(Rectangle clientRect)
    {
        if (ClientSize.Width <= 0 || ClientSize.Height <= 0)
        {
            return Rectangle.Empty;
        }
        double sx = _monitorBounds.Width / (double)ClientSize.Width;
        double sy = _monitorBounds.Height / (double)ClientSize.Height;
        int left = (int)Math.Round(clientRect.Left * sx);
        int top = (int)Math.Round(clientRect.Top * sy);
        int right = (int)Math.Round(clientRect.Right * sx);
        int bottom = (int)Math.Round(clientRect.Bottom * sy);

        left = Math.Clamp(left, 0, Math.Max(0, _monitorBounds.Width - 2));
        top = Math.Clamp(top, 0, Math.Max(0, _monitorBounds.Height - 2));
        right = Math.Clamp(right, left + 2, _monitorBounds.Width);
        bottom = Math.Clamp(bottom, top + 2, _monitorBounds.Height);

        // H.264 4:2:0 needs even dimensions; align the rectangle to even coordinates.
        left &= ~1;
        top &= ~1;
        int width = Math.Max(2, (right - left) & ~1);
        int height = Math.Max(2, (bottom - top) & ~1);
        return new Rectangle(left, top, width, height);
    }

    private Rectangle ClientSelection => _dragging ? _dragRect : _selection;

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        float s = DeviceDpi / 96f;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var full = new Rectangle(0, 0, ClientSize.Width, ClientSize.Height);
        if (_screenshot != null)
        {
            g.InterpolationMode = InterpolationMode.Bilinear;
            g.DrawImage(_screenshot, full);
        }
        else
        {
            using var fallback = new SolidBrush(Color.FromArgb(28, 34, 45));
            g.FillRectangle(fallback, full);
        }

        // Dim everything, then punch the selection back through from the original screenshot.
        using (var dim = new SolidBrush(Color.FromArgb(132, 8, 12, 20)))
        {
            g.FillRectangle(dim, full);
        }

        Rectangle sel = ClientSelection;
        if (sel.Width > 0 && sel.Height > 0)
        {
            if (_screenshot != null)
            {
                float imgScaleX = _screenshot.Width / (float)Math.Max(1, ClientSize.Width);
                float imgScaleY = _screenshot.Height / (float)Math.Max(1, ClientSize.Height);
                var src = new RectangleF(sel.X * imgScaleX, sel.Y * imgScaleY, sel.Width * imgScaleX, sel.Height * imgScaleY);
                g.DrawImage(_screenshot, sel, src, GraphicsUnit.Pixel);
            }
            else
            {
                using var lighter = new SolidBrush(Color.FromArgb(50, 255, 255, 255));
                g.FillRectangle(lighter, sel);
            }

            float border = 2.4f * s;
            var borderRect = new RectangleF(sel.X, sel.Y, sel.Width, sel.Height);
            using (var shadowPen = new Pen(Color.FromArgb(90, 0, 0, 0), border + 2f * s))
            {
                g.DrawRectangle(shadowPen, borderRect.X, borderRect.Y, borderRect.Width, borderRect.Height);
            }
            using (var accentPen = new Pen(Color.FromArgb(255, 78, 86), border))
            {
                g.DrawRectangle(accentPen, borderRect.X, borderRect.Y, borderRect.Width, borderRect.Height);
            }

            // Corner handles
            float handle = 8f * s;
            using var handleFill = new SolidBrush(Color.White);
            using var handleBorder = new Pen(Color.FromArgb(255, 78, 86), 1.6f * s);
            foreach (PointF corner in new[]
            {
                new PointF(sel.Left, sel.Top),
                new PointF(sel.Right, sel.Top),
                new PointF(sel.Left, sel.Bottom),
                new PointF(sel.Right, sel.Bottom),
            })
            {
                var hr = new RectangleF(corner.X - handle / 2f, corner.Y - handle / 2f, handle, handle);
                g.FillRectangle(handleFill, hr);
                g.DrawRectangle(handleBorder, hr.X, hr.Y, hr.Width, hr.Height);
            }

            // Live size tag in real pixels
            Rectangle px = ClientRectToPixels(sel);
            string sizeText = $"{px.Width} × {px.Height}";
            Size textSize = TextRenderer.MeasureText(g, sizeText, _tagFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
            float tagW = textSize.Width + 20f * s;
            float tagH = 28f * s;
            float tagX = Math.Clamp(sel.Left, 8f * s, Math.Max(8f * s, ClientSize.Width - tagW - 8f * s));
            float tagY = sel.Top - tagH - 8f * s;
            if (tagY < 8f * s)
            {
                tagY = Math.Min(sel.Bottom + 8f * s, ClientSize.Height - tagH - 8f * s);
            }
            var tagRect = new RectangleF(tagX, tagY, tagW, tagH);
            using (GraphicsPath tagPath = Theme.RoundedRect(tagRect, 8f * s))
            using (var tagFill = new SolidBrush(Color.FromArgb(236, 20, 25, 36)))
            using (var tagPen = new Pen(Color.FromArgb(90, 255, 255, 255), s))
            {
                g.FillPath(tagFill, tagPath);
                g.DrawPath(tagPen, tagPath);
            }
            var tagTextRect = Rectangle.Round(tagRect);
            TextRenderer.DrawText(g, sizeText, _tagFont, tagTextRect, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        else if (_dragging)
        {
            // tiny drag: live hint
        }
        else if (_hasHover)
        {
            // subtle crosshair before dragging starts
            using var cross = new Pen(Color.FromArgb(58, 255, 255, 255), s);
            g.DrawLine(cross, 0, _hoverPoint.Y, ClientSize.Width, _hoverPoint.Y);
            g.DrawLine(cross, _hoverPoint.X, 0, _hoverPoint.X, ClientSize.Height);
        }

        DrawHint(g, s, full);
    }

    private void DrawHint(Graphics g, float s, Rectangle full)
    {
        string hint = _tooSmall
            ? $"区域太小，请按住鼠标拖动，至少选择 {MinRegionSize} × {MinRegionSize} 像素"
            : "拖动鼠标框选录制区域，松开确认  ·  Esc 取消";
        Color textColor = _tooSmall ? Color.FromArgb(255, 205, 120) : Color.White;
        Size textSize = TextRenderer.MeasureText(g, hint, _hintFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
        float h = 42f * s;
        float w = Math.Min(ClientSize.Width - 32f * s, textSize.Width + 48f * s);
        float x = (ClientSize.Width - w) / 2f;
        float y = 28f * s;
        var rect = new RectangleF(x, y, w, h);
        using GraphicsPath path = Theme.RoundedRect(rect, h / 2f);
        using (var fill = new SolidBrush(Color.FromArgb(238, 18, 23, 33)))
        using (var border = new Pen(Color.FromArgb(52, 255, 255, 255), s))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        // mouse glyph
        float mx = x + 18f * s;
        var mouseRect = new RectangleF(mx, y + (h - 20f * s) / 2f, 13f * s, 20f * s);
        using (var mousePen = new Pen(textColor, 1.5f * s))
        {
            g.DrawRoundedRectangle(mousePen, mouseRect, 6.5f * s);
            g.DrawLine(mousePen, mx + 6.5f * s, mouseRect.Top + 2f * s, mx + 6.5f * s, mouseRect.Top + 8f * s);
        }

        var textRect = Rectangle.Round(new RectangleF(x + 40f * s, y, w - 48f * s, h));
        TextRenderer.DrawText(g, hint, _hintFont, textRect, textColor,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _screenshot?.Dispose();
            _hintFont.Dispose();
            _tagFont.Dispose();
        }
        base.Dispose(disposing);
    }
}

internal static class GraphicsExtensions
{
    public static void DrawRoundedRectangle(this Graphics g, Pen pen, RectangleF rect, float radius)
    {
        using GraphicsPath path = Theme.RoundedRect(rect, radius);
        g.DrawPath(pen, path);
    }
}
