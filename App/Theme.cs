using System.Drawing.Drawing2D;

namespace LiteRec;

/// <summary>Shared palette, fonts and drawing helpers for the whole UI.</summary>
internal static class Theme
{
    public static readonly Color Background = Color.FromArgb(243, 245, 249);
    public static readonly Color Card = Color.White;
    public static readonly Color CardBorder = Color.FromArgb(228, 232, 239);
    public static readonly Color TextPrimary = Color.FromArgb(22, 27, 38);
    public static readonly Color TextSecondary = Color.FromArgb(100, 111, 128);
    public static readonly Color TextFaint = Color.FromArgb(148, 158, 173);
    public static readonly Color Accent = Color.FromArgb(229, 72, 77);
    public static readonly Color AccentHover = Color.FromArgb(216, 58, 64);
    public static readonly Color AccentPressed = Color.FromArgb(196, 47, 53);
    public static readonly Color AccentSoft = Color.FromArgb(255, 240, 240);
    public static readonly Color AccentSoftBorder = Color.FromArgb(255, 209, 211);
    public static readonly Color AccentSoftText = Color.FromArgb(190, 46, 52);
    public static readonly Color ControlBorder = Color.FromArgb(216, 223, 233);
    public static readonly Color ControlBorderHover = Color.FromArgb(190, 199, 212);
    public static readonly Color Track = Color.FromArgb(237, 240, 246);
    public static readonly Color HoverFill = Color.FromArgb(235, 239, 245);
    public static readonly Color Success = Color.FromArgb(30, 155, 97);
    public static readonly Color SuccessBg = Color.FromArgb(234, 248, 240);
    public static readonly Color SuccessBorder = Color.FromArgb(203, 234, 217);
    public static readonly Color Warn = Color.FromArgb(180, 110, 20);

    public const string UiFont = "Microsoft YaHei UI";
    public const string MonoFont = "Consolas";

    /// <summary>Physical-pixel scale factor of a control at its current monitor DPI.</summary>
    public static float S(Control c) => c.DeviceDpi / 96f;

    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
        var path = new GraphicsPath();
        if (d <= 0.5f)
        {
            path.AddRectangle(r);
            return path;
        }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static Color Blend(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return Color.FromArgb(
            (int)(a.A + (b.A - a.A) * t),
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }
}
