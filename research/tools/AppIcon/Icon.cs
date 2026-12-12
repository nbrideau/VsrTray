// Draws the application icon: "VSR" in bold green on the settings window's dark grey, with rounded corners.
// Run from the repository root:
//   dotnet run -c Release --project research/tools/AppIcon -- src/VsrTray/VsrTray.ico
// Writes the .ico (16 to 256 px) and a preview PNG of every size next to it in the system temp folder.

using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using VsrTray.Ui;

string output = args.Length > 0 ? args[0] : "VsrTray.ico";
int[] sizes = [16, 20, 24, 32, 40, 48, 64, 128, 256];

var images = sizes.Select(Draw).ToList();
WriteIco(output, images);
Console.WriteLine($"Wrote {Path.GetFullPath(output)}");

string preview = Path.Combine(Path.GetTempPath(), "VsrTray-icon-preview.png");
using (var sheet = new Bitmap(sizes.Sum() + 10 * (sizes.Length + 1), 256 + 20))
using (var g = Graphics.FromImage(sheet))
{
    g.Clear(Color.FromArgb(0x60, 0x60, 0x60));
    int x = 10;
    foreach (var (size, png) in sizes.Zip(images))
    {
        using var bmp = new Bitmap(new MemoryStream(png));
        g.DrawImageUnscaled(bmp, x, 10);
        x += size + 10;
    }
    sheet.Save(preview, ImageFormat.Png);
}
Console.WriteLine($"Preview: {preview}");

static byte[] Draw(int size)
{
    using var bmp = new Bitmap(size, size, PixelFormat.Format32bppArgb);
    using (var g = Graphics.FromImage(bmp))
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.Clear(Color.Transparent);

        // Rounded square, with a thin border so it doesn't vanish on a dark taskbar.
        float border = Math.Max(1f, size / 64f);
        var rect = new RectangleF(border / 2, border / 2, size - border, size - border);
        using (var path = Rounded(rect, size * 0.2f))
        {
            using var fill = new SolidBrush(Theme.Window);
            g.FillPath(fill, path);
            using var pen = new Pen(Theme.Border, border);
            g.DrawPath(pen, path);
        }

        // "VSR", fitted to the width: scale a path of the text so small sizes stay as large as possible.
        using var text = new GraphicsPath();
        using var family = new FontFamily("Segoe UI");
        text.AddString("VSR", family, (int)FontStyle.Bold, 100f, PointF.Empty, StringFormat.GenericTypographic);
        RectangleF b = text.GetBounds();
        float margin = size <= 24 ? size * 0.08f : size * 0.14f;
        float scale = (size - 2 * margin) / b.Width;
        using var m = new Matrix();
        m.Translate(size / 2f, size / 2f);
        m.Scale(scale, scale);
        m.Translate(-(b.Left + b.Width / 2), -(b.Top + b.Height / 2));
        text.Transform(m);
        using var green = new SolidBrush(Theme.Accent);
        g.FillPath(green, text);
    }
    using var ms = new MemoryStream();
    bmp.Save(ms, ImageFormat.Png);
    return ms.ToArray();
}

static GraphicsPath Rounded(RectangleF r, float radius)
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

// ICO with PNG-compressed entries (supported since Windows Vista).
static void WriteIco(string path, List<byte[]> pngs)
{
    using var w = new BinaryWriter(File.Create(path));
    w.Write((short)0); w.Write((short)1); w.Write((short)pngs.Count);
    int offset = 6 + 16 * pngs.Count;
    foreach (var png in pngs)
    {
        using var bmp = new Bitmap(new MemoryStream(png));
        w.Write((byte)(bmp.Width >= 256 ? 0 : bmp.Width));
        w.Write((byte)(bmp.Height >= 256 ? 0 : bmp.Height));
        w.Write((byte)0); w.Write((byte)0);
        w.Write((short)1); w.Write((short)32);
        w.Write(png.Length); w.Write(offset);
        offset += png.Length;
    }
    foreach (var png in pngs)
        w.Write(png);
}
