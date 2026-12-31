using System.Drawing.Drawing2D;

namespace LiteRec.Forms;

internal enum RecordingBarState
{
    Preparing,
    Recording,
    Saving,
}

/// <summary>
/// Small always-on-top control pill shown while recording. It is excluded from the capture
/// through SetExcludeFromCapture, so it never shows up in the saved video.
/// </summary>
internal sealed class RecordingBarForm : Form
{
    public const int BarWidth = 220;
    public const int BarHeight = 44;

    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;

    private readonly System.Windows.Forms.Timer _pulseTimer;
    private readonly Font _timeFont;
    private readonly Font _statusFont;
    private readonly Font _buttonFont;

    private RecordingBarState _state = RecordingBarState.Preparing;
    private TimeSpan _elapsed;
    private bool _hoverStop;
    private bool _pressedStop;

    public event Action? StopRequested;

    /// <summary>True when Windows accepted WDA_EXCLUDEFROMCAPTURE for this window.</summary>
    public bool ExclusionApplied { get; private set; }

    public RecordingBarForm()
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        TopMost = true;
        Text = "LiteRec 录制控制";
        BackColor = Color.FromArgb(21, 26, 34);
        DoubleBuffered = true;
        SetStyle(
            ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        _timeFont = new Font(Theme.MonoFont, 12.5f, FontStyle.Bold, GraphicsUnit.Point);
        _statusFont = new Font(Theme.UiFont, 9.5f, FontStyle.Bold, GraphicsUnit.Point);
        _buttonFont = new Font(Theme.UiFont, 9.2f, FontStyle.Bold, GraphicsUnit.Point);

        _pulseTimer = new System.Windows.Forms.Timer { Interval = 80 };
        _pulseTimer.Tick += (_, _) =>
        {
            if (_state is RecordingBarState.Recording or RecordingBarState.Preparing)
            {
                Invalidate();
            }
        };
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= WsExToolWindow | WsExNoActivate;
            return cp;
        }
    }

    public RecordingBarState State
    {
        get => _state;
        set
        {
            if (_state != value)
            {
                _state = value;
                _hoverStop = false;
                _pressedStop = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }
    }

    public void SetElapsed(TimeSpan elapsed)
    {
        _elapsed = elapsed < TimeSpan.Zero ? TimeSpan.Zero : elapsed;
        Invalidate();
    }

    /// <summary>Shows the bar at the top-center of the given monitor. Call on the UI thread.</summary>
    public void ShowOn(Screen monitor)
    {
        _ = Handle; // create handle first so DeviceDpi matches the target monitor
        float s = DeviceDpi / 96f;
        Size = new Size((int)Math.Round(BarWidth * s), (int)Math.Round(BarHeight * s));
        Rectangle area = monitor.WorkingArea;
        Location = new Point(
            area.Left + (area.Width - Width) / 2,
            area.Top + (int)Math.Round(16f * s));
        ApplyRoundedRegion();
        Show();
        TopMost = true;
        // Must be called on the UI thread that owns the window, after it has been created.
        // LITEREC_DEBUG_SHOW_BAR is a development-only escape hatch for visual inspection.
        bool debugShowBar = string.Equals(Environment.GetEnvironmentVariable("LITEREC_DEBUG_SHOW_BAR"), "1", StringComparison.Ordinal);
        ExclusionApplied = debugShowBar || NativeMethods.SetWindowDisplayAffinity(Handle, NativeMethods.WdaExcludeFromCapture);
        _pulseTimer.Start();
        Invalidate();
    }

    public void HideBar()
    {
        _pulseTimer.Stop();
        Hide();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ApplyRoundedRegion();
    }

    private void ApplyRoundedRegion()
    {
        if (Width <= 0 || Height <= 0)
        {
            return;
        }
        using GraphicsPath path = Theme.RoundedRect(new RectangleF(0, 0, Width, Height), Height / 2f);
        Region? old = Region;
        Region = new Region(path);
        old?.Dispose();
    }

    private RectangleF StopButtonRect(float s)
    {
        float bw = 68f * s;
        float bh = 30f * s;
        return new RectangleF(Width - 8f * s - bw, (Height - bh) / 2f, bw, bh);
    }

    private bool HitStop(Point p, float s)
    {
        RectangleF r = StopButtonRect(s);
        // Slightly generous vertical hit area for mouse users.
        return p.X >= r.Left && p.X <= r.Right && p.Y >= 0 && p.Y <= Height;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        float s = DeviceDpi / 96f;
        bool hit = _state == RecordingBarState.Recording && HitStop(e.Location, s);
        if (hit != _hoverStop)
        {
            _hoverStop = hit;
            Cursor = hit ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        _hoverStop = false;
        _pressedStop = false;
        Cursor = Cursors.Default;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        float s = DeviceDpi / 96f;
        if (e.Button == MouseButtons.Left && _state == RecordingBarState.Recording && HitStop(e.Location, s))
        {
            _pressedStop = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left)
        {
            return;
        }
        float s = DeviceDpi / 96f;
        bool fire = _pressedStop && _state == RecordingBarState.Recording && HitStop(e.Location, s);
        _pressedStop = false;
        Invalidate();
        if (fire)
        {
            StopRequested?.Invoke();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = DeviceDpi / 96f;

        using (var bg = new SolidBrush(BackColor))
        {
            g.FillRectangle(bg, ClientRectangle);
        }

        // subtle inner edge highlight
        var edge = new RectangleF(0.5f * s, 0.5f * s, Width - s, Height - s);
        using (GraphicsPath edgePath = Theme.RoundedRect(edge, edge.Height / 2f))
        using (var edgePen = new Pen(Color.FromArgb(42, 255, 255, 255), s))
        {
            g.DrawPath(edgePen, edgePath);
        }

        // Indicator dot with a soft pulse while preparing / recording.
        Color dotColor = _state == RecordingBarState.Recording
            ? Color.FromArgb(255, 77, 79)
            : Color.FromArgb(245, 166, 35);
        float pulse = _state == RecordingBarState.Saving
            ? 1f
            : 0.5f + 0.5f * MathF.Sin(Environment.TickCount64 / 1000f * MathF.PI * 2f / 1.2f);
        float cx = 17f * s;
        float cy = Height / 2f;
        float r = 4.5f * s;

        if (_state != RecordingBarState.Saving)
        {
            int ringAlpha = (int)(70 * (1f - pulse));
            using var ring = new SolidBrush(Color.FromArgb(ringAlpha, dotColor));
            float rr = r * (1.35f + 0.55f * (1f - pulse));
            g.FillEllipse(ring, cx - rr, cy - rr, rr * 2f, rr * 2f);
        }
        int dotAlpha = _state == RecordingBarState.Saving ? 210 : (int)(120 + 135 * pulse);
        using (var dot = new SolidBrush(Color.FromArgb(dotAlpha, dotColor)))
        {
            g.FillEllipse(dot, cx - r, cy - r, r * 2f, r * 2f);
        }

        RectangleF buttonRect = StopButtonRect(s);
        float textLeft = 32f * s;
        float textWidth = Math.Max(10f, buttonRect.Left - 6f * s - textLeft);
        var textRect = Rectangle.Round(new RectangleF(textLeft, 0, textWidth, Height));

        if (_state == RecordingBarState.Recording)
        {
            string time = _elapsed.TotalHours >= 1
                ? $"{(int)_elapsed.TotalHours}:{_elapsed.Minutes:00}:{_elapsed.Seconds:00}"
                : $"{_elapsed.Minutes:00}:{_elapsed.Seconds:00}";
            TextRenderer.DrawText(g, time, _timeFont, textRect, Color.White,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            Color fill = _pressedStop
                ? Color.FromArgb(180, 42, 48)
                : _hoverStop
                    ? Color.FromArgb(240, 90, 95)
                    : Theme.Accent;
            using GraphicsPath path = Theme.RoundedRect(buttonRect, buttonRect.Height / 2f);
            using var fillBrush = new SolidBrush(fill);
            g.FillPath(fillBrush, path);
            using var highlight = new Pen(Color.FromArgb(55, 255, 255, 255), s);
            g.DrawPath(highlight, path);

            float square = 6.5f * s;
            float labelWidth = TextRenderer.MeasureText(g, "停止", _buttonFont, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding).Width;
            float gap = 6f * s;
            float groupW = square + gap + labelWidth;
            float gx = buttonRect.X + (buttonRect.Width - groupW) / 2f;
            using (var squareBrush = new SolidBrush(Color.White))
            {
                g.FillRectangle(squareBrush, gx, (Height - square) / 2f, square, square);
            }
            var btnText = Rectangle.Round(new RectangleF(gx + square + gap, 0, labelWidth + 2f * s, Height));
            TextRenderer.DrawText(g, "停止", _buttonFont, btnText, Color.White,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
        else
        {
            string status = _state == RecordingBarState.Preparing ? "准备中…" : "保存中…";
            TextRenderer.DrawText(g, status, _statusFont, textRect, Color.FromArgb(213, 219, 229),
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);

            using GraphicsPath path = Theme.RoundedRect(buttonRect, buttonRect.Height / 2f);
            using var fillBrush = new SolidBrush(Color.FromArgb(43, 50, 62));
            g.FillPath(fillBrush, path);
            var waitRect = Rectangle.Round(buttonRect);
            TextRenderer.DrawText(g, "请稍候", _buttonFont, waitRect, Color.FromArgb(150, 161, 178),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _pulseTimer.Dispose();
            _timeFont.Dispose();
            _statusFont.Dispose();
            _buttonFont.Dispose();
            Region?.Dispose();
        }
        base.Dispose(disposing);
    }
}
