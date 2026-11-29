using System.Drawing.Drawing2D;

namespace RtxVideoTray.Ui;

/// <summary>Dark palette close to the NVIDIA app's.</summary>
internal static class Theme
{
    public static readonly Color Window = Color.FromArgb(0x1A, 0x1A, 0x1A);
    public static readonly Color Panel = Color.FromArgb(0x24, 0x24, 0x24);
    public static readonly Color Border = Color.FromArgb(0x3A, 0x3A, 0x3A);
    public static readonly Color Control = Color.FromArgb(0x4A, 0x4A, 0x4A);
    public static readonly Color Disabled = Color.FromArgb(0x38, 0x38, 0x38);
    public static readonly Color Text = Color.FromArgb(0xEE, 0xEE, 0xEE);
    public static readonly Color TextMuted = Color.FromArgb(0x9A, 0x9A, 0x9A);
    public static readonly Color Accent = Color.FromArgb(0x76, 0xB9, 0x00);
    public static readonly Color Warning = Color.FromArgb(0xF0, 0xB0, 0x40);
    public static readonly Color Error = Color.FromArgb(0xE0, 0x60, 0x60);

    public static GraphicsPath Pill(RectangleF r)
    {
        var path = new GraphicsPath();
        float d = Math.Min(r.Height, r.Width);
        if (d <= 0)
            return path;
        path.AddArc(r.Left, r.Top, d, d, 90, 180);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 180);
        path.CloseFigure();
        return path;
    }
}
