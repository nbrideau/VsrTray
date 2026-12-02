using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using RtxVideoTray.Ui;

namespace RtxVideoTray;

// Renders the README images in docs/images from the real SettingsForm / TrayApp drawing code, with mock states.
// Nothing here creates an NvCplApi, so no NVIDIA setting is read or written, and the images contain only the
// app's own windows (drawn with DrawToBitmap, not captured from the screen). From the repository root:
//     dotnet run -c Release --project research/tools/ReadmeShots -- docs/images
// The windows may flash briefly in a corner of the screen while it runs.
// The tray menu is rebuilt here, not taken from TrayApp (whose constructor starts polling NvCpl.dll):
// when TrayApp's menu items change, update Menu() below to match.
internal static class Shots
{
    [STAThread]
    private static void Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : Path.Combine("docs", "images");
        Directory.CreateDirectory(outDir);
        ApplicationConfiguration.Initialize();

        Task Nop<T>(T _) => Task.CompletedTask;
        var levels = new HdrLevels(PeakBrightness: 800, MiddleGray: 50, Contrast: 0, Saturation: 0);

        // 1. Settings flyout: VSR on (Auto) and processing, RTX HDR on.
        var vsr = new VsrState(Supported: true, Value: NvCplApi.VsrAuto, Status: 4, Indicator: true);
        var hdr = new HdrState(Supported: true, Enabled: true, ErrorCode: 0, Status: 0, levels,
            PeakMin: 400, PeakMax: 800, Indicator: true);
        Flyout(Path.Combine(outDir, "settings.png"), vsr, hdr, readOnly: false, notice: null);

        // 2. Settings flyout, read-only after an untested NVIDIA app update.
        Flyout(Path.Combine(outDir, "settings-readonly.png"), vsr, hdr with { Status = 0 }, readOnly: true,
            notice: "Changes are disabled: this NVIDIA version is untested. Right-click the tray icon to review and allow changes.");

        // 3. Tray menu.
        Menu(Path.Combine(outDir, "menu.png"));

        // 4. Tray icon states.
        Icons(Path.Combine(outDir, "icons.png"));

        void Flyout(string path, VsrState v, HdrState h, bool readOnly, string? notice)
        {
            using var form = new SettingsForm(Nop, Nop, Nop, Nop, Nop, Nop) { ShowInTaskbar = false };
            form.ShowState(v, h, null, NvCplApi.VsrAuto, readOnly, notice);
            form.Show();
            Application.DoEvents();
            form.ShowState(v, h, null, NvCplApi.VsrAuto, readOnly, notice);   // again, after layout
            Application.DoEvents();
            using var raw = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(raw, new Rectangle(Point.Empty, form.Size));
            form.Hide();
            SaveRounded(raw, path, radius: form.LogicalToDeviceUnits(8));
        }
    }

    // Windows 11 draws the flyout's rounded corners and border; add them to the render.
    private static void SaveRounded(Bitmap raw, string path, int radius)
    {
        using var result = new Bitmap(raw.Width, raw.Height, PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(result))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.Transparent);
            using GraphicsPath shape = RoundRect(new RectangleF(0, 0, raw.Width - 1, raw.Height - 1), radius);
            using (var brush = new TextureBrush(raw))
                g.FillPath(brush, shape);
            using var pen = new Pen(Theme.Border);
            g.DrawPath(pen, shape);
        }
        result.Save(path, ImageFormat.Png);
        Console.WriteLine($"{path} {raw.Width}x{raw.Height}");
    }

    private static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        float d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // Same items, order and texts as TrayApp builds (with TrayApp.UpdateUi's wording for the state above).
    private static void Menu(string path)
    {
        using var menu = new ContextMenuStrip();
        var header = new ToolStripMenuItem("RTX Video Enhancements") { Enabled = false };
        header.Font = new Font(header.Font, FontStyle.Bold);
        var settings = new ToolStripMenuItem("Settings…");
        settings.Font = new Font(settings.Font, FontStyle.Bold);
        menu.Items.AddRange(new ToolStripItem[]
        {
            header,
            new ToolStripMenuItem("Super Resolution: On (Auto) – active") { Checked = true },
            new ToolStripMenuItem("RTX HDR: On") { Checked = true },
            new ToolStripSeparator(),
            settings,
            new ToolStripSeparator(),
            new ToolStripMenuItem("Refresh"),
            new ToolStripMenuItem("Start with Windows") { Checked = true },
            new ToolStripSeparator(),
            new ToolStripMenuItem("Restore original settings…"),
            new ToolStripMenuItem("Copy diagnostics"),
            new ToolStripMenuItem("Check for updates"),
            new ToolStripSeparator(),
            new ToolStripMenuItem("Exit"),
        });
        menu.Show(new Point(200, 200));
        Application.DoEvents();
        using var bitmap = new Bitmap(menu.Width, menu.Height);
        menu.DrawToBitmap(bitmap, new Rectangle(Point.Empty, menu.Size));
        menu.Close();
        bitmap.Save(path, ImageFormat.Png);
        Console.WriteLine($"{path} {menu.Width}x{menu.Height}");
    }

    // TrayApp's own private DrawHalf, called through reflection, at 32x32 like the real icon.
    private static void Icons(string path)
    {
        MethodInfo drawHalf = typeof(TrayApp).GetMethod("DrawHalf", BindingFlags.NonPublic | BindingFlags.Static)!;
        Color on = Color.FromArgb(0x76, 0xB9, 0x00), off = Color.FromArgb(0x55, 0x55, 0x55), err = Color.FromArgb(0xB0, 0x30, 0x30);
        (string Label, Color V, Color H)[] states =
        [
            ("Both on", on, on), ("Super Resolution only", on, off), ("RTX HDR only", off, on),
            ("Both off", off, off), ("NVIDIA API unavailable", err, err),
        ];

        const int scale = 2, icon = 32 * scale, cell = 190, pad = 16, labelHeight = 64;
        using var result = new Bitmap(states.Length * cell, pad + icon + labelHeight, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(result);
        g.Clear(Theme.Window);
        using var font = new Font("Segoe UI", 9.5f);
        using var textBrush = new SolidBrush(Theme.Text);
        using var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near };
        for (int i = 0; i < states.Length; i++)
        {
            using var bmp = new Bitmap(32, 32);
            using (var ig = Graphics.FromImage(bmp))
            {
                ig.SmoothingMode = SmoothingMode.AntiAlias;
                ig.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                drawHalf.Invoke(null, [ig, new Rectangle(0, 0, 16, 32), "V", states[i].V]);
                drawHalf.Invoke(null, [ig, new Rectangle(16, 0, 16, 32), "H", states[i].H]);
            }
            g.InterpolationMode = InterpolationMode.NearestNeighbor;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            int x = i * cell + (cell - icon) / 2;
            g.DrawImage(bmp, new Rectangle(x, pad, icon, icon));
            g.DrawString(states[i].Label, font, textBrush, new RectangleF(i * cell, pad + icon + 6, cell, labelHeight), center);
        }
        result.Save(path, ImageFormat.Png);
        Console.WriteLine($"{path} {result.Width}x{result.Height}");
    }
}
