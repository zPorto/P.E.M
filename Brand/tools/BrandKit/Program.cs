using System.IO;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// P.E.M logo, rebuilt from the traced source on its own grid: 512 x 273 units, stroke 51,
// corner cuts at 45 degrees, V and E slant at 4:3.
static class Logo
{
    public const double W = 512, H = 273, Stroke = 51;
    public const string P = "M0,0 L154,0 L205,51 L205,111 L154,162 L51,162 L51,235 L13,273 L0,273 Z M51,51 L137,51 L153,67 L153,95 L137,111 L101,111 L51,161 Z";
    public const string E = "M226,112 L307,112 L307,162 L205,162 L205,222 L320,222 L358,273 L154,273 L154,184 L163,184 L226,121 Z";
    public const string M = "M185,0 L319,0 L390,95 L461,0 L512,0 L512,273 L499,273 L461,235 L461,84 L390,179 L294,51 L225,51 L225,40 Z";
    public static readonly Color Ink = C("#101218"), White = C("#FFFFFF"), Cyan = C("#00E3FD"), Blue = C("#0062FD");
    public static readonly Color Good = C("#5DD39E");
    public static Color C(string h) => (Color)ColorConverter.ConvertFromString(h);
    public static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";
    public static Geometry G(string d) { var g = Geometry.Parse(d); g.Freeze(); return g; }
    public static DrawingGroup Drawing(Color p, Color e, Color m)
    {
        var dg = new DrawingGroup();
        dg.Children.Add(new GeometryDrawing(new SolidColorBrush(p), null, G(P)));
        dg.Children.Add(new GeometryDrawing(new SolidColorBrush(e), null, G(E)));
        dg.Children.Add(new GeometryDrawing(new SolidColorBrush(m), null, G(M)));
        return dg;
    }
}

static class Program
{
    static string Out = "";
    [STAThread]
    static int Main(string[] args)
    {
        Out = args[0]; string sourceJpg = args[1];
        foreach (var d in new[] { "svg", "png", "icon", "social", "guide", "source" }) Directory.CreateDirectory(Path.Combine(Out, d));
        int rc = Fidelity(sourceJpg);
        Svgs();
        Pngs();
        Icons();
        Social();
        GuideImages();
        var keptJpg = Path.Combine(Out, "source", "pem-logo-original.jpg");
        if (!string.Equals(Path.GetFullPath(sourceJpg), Path.GetFullPath(keptJpg), StringComparison.OrdinalIgnoreCase))
            File.Copy(sourceJpg, keptJpg, true);     // the documented command passes the kept copy itself
        Console.WriteLine("done");
        return rc;
    }

    // ---------- checks ----------
    static int Fidelity(string jpg)
    {
        var src = new FormatConvertedBitmap(new BitmapImage(new Uri(jpg)), PixelFormats.Bgra32, null, 0);
        int w = src.PixelWidth, h = src.PixelHeight; var a = new byte[w * h * 4]; src.CopyPixels(a, w * 4, 0);
        var keys = new[] { Logo.C("#101218"), Logo.C("#FEFEFE"), Logo.C("#01E3FD"), Logo.C("#0162FD") };
        int Cls(byte[] px, int i) { int best = 0; double bd = 1e9; for (int c = 0; c < 4; c++) { double d = Math.Pow(px[i + 2] - keys[c].R, 2) + Math.Pow(px[i + 1] - keys[c].G, 2) + Math.Pow(px[i] - keys[c].B, 2); if (d < bd) { bd = d; best = c; } } return best; }
        // vector drawn at the source position: logo origin (256,375), 1 unit = 1 px
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen()) { dc.DrawRectangle(new SolidColorBrush(keys[0]), null, new Rect(0, 0, w, h)); dc.PushTransform(new TranslateTransform(256, 375)); dc.DrawDrawing(Logo.Drawing(keys[1], keys[2], keys[3])); }
        var b = Raster(dv, w, h);
        bool ok = true;
        for (int c = 1; c <= 3; c++)
        {
            long inter = 0, uni = 0;
            for (int i = 0; i < a.Length; i += 4) { bool s = Cls(a, i) == c, v = Cls(b, i) == c; if (s && v) inter++; if (s || v) uni++; }
            double iou = (double)inter / uni;
            Console.WriteLine($"fidelity {new[] { "", "P white", "E cyan", "M blue" }[c]}: IoU {iou * 100:0.00}%");
            if (iou < 0.96) ok = false;   // edges of a JPEG blur by about half a pixel; clustered errors are checked below
            if (c == 3) { var cnt = new Dictionary<(int,int),(int src,int vec)>();
              for (int i = 0; i < a.Length; i += 4) { bool s2 = Cls(a, i) == c, v2 = Cls(b, i) == c; if (s2 != v2) { int px = (i/4)%w, py = (i/4)/w; var k = (px/16*16, py/16*16); cnt.TryGetValue(k, out var t); cnt[k] = s2 ? (t.src+1, t.vec) : (t.src, t.vec+1); } }
              Console.WriteLine($"   M totals: only-in-image {cnt.Values.Sum(v=>v.src)}, only-in-vector {cnt.Values.Sum(v=>v.vec)}, blocks>12: {cnt.Count(kv=>kv.Value.src+kv.Value.vec>12)}");
              foreach (var kv in cnt.Where(kv => kv.Value.src + kv.Value.vec > 18).OrderByDescending(kv => kv.Value.src + kv.Value.vec).Take(14)) Console.WriteLine($"   block x{kv.Key.Item1} y{kv.Key.Item2}: only-in-image {kv.Value.src}, only-in-vector {kv.Value.vec}"); }
        }
        return ok ? 0 : 2;
    }

    // ---------- raster helpers ----------
    static byte[] Raster(Visual v, int w, int h)
    {
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); rtb.Render(v);
        var cb = new FormatConvertedBitmap(rtb, PixelFormats.Bgra32, null, 0);
        var px = new byte[w * h * 4]; cb.CopyPixels(px, w * 4, 0); return px;
    }
    static BitmapSource Bmp(Visual v, int w, int h) => BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, Raster(v, w, h), w * 4);
    static void SavePng(BitmapSource b, string rel)
    {
        var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b));
        using var f = File.Create(Path.Combine(Out, rel)); enc.Save(f);
    }
    static byte[] PngBytes(BitmapSource b) { var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(b)); using var m = new MemoryStream(); enc.Save(m); return m.ToArray(); }

    // logo of a given width at (x,y)
    static void DrawLogo(DrawingContext dc, double x, double y, double width, Color p, Color e, Color m, double opacity = 1)
    {
        double s = width / Logo.W;
        dc.PushTransform(new TranslateTransform(x, y)); dc.PushTransform(new ScaleTransform(s, s));
        if (opacity < 1) dc.PushOpacity(opacity);
        dc.DrawDrawing(Logo.Drawing(p, e, m));
        if (opacity < 1) dc.Pop();
        dc.Pop(); dc.Pop();
    }
    static Typeface Face(FontWeight w) => new(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, w, FontStretches.Normal);
    static FormattedText Text(string s, double size, Color c, FontWeight w) =>
        new(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face(w), size, new SolidColorBrush(c), 1.0);

    // ---------- SVG ----------
    static void Svgs()
    {
        string Svg(Color p, Color e, Color m, Color? bg, double pad)
        {
            double w = Logo.W + 2 * pad, h = Logo.H + 2 * pad;
            var sb = new StringBuilder();
            sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {w} {h}\" width=\"{w}\" height=\"{h}\" role=\"img\" aria-label=\"P.E.M\">\n");
            sb.Append("  <title>P.E.M</title>\n");
            if (bg is { } b) sb.Append($"  <rect width=\"{w}\" height=\"{h}\" fill=\"{Logo.Hex(b)}\"/>\n");
            sb.Append($"  <g transform=\"translate({pad} {pad})\">\n");
            sb.Append($"    <path fill=\"{Logo.Hex(p)}\" fill-rule=\"evenodd\" d=\"{Logo.P}\"/>\n");
            sb.Append($"    <path fill=\"{Logo.Hex(e)}\" d=\"{Logo.E}\"/>\n");
            sb.Append($"    <path fill=\"{Logo.Hex(m)}\" d=\"{Logo.M}\"/>\n  </g>\n</svg>\n");
            return sb.ToString();
        }
        void W(string n, string s) => File.WriteAllText(Path.Combine(Out, "svg", n), s);
        W("pem-logo.svg", Svg(Logo.White, Logo.Cyan, Logo.Blue, null, 0));
        W("pem-logo-on-ink.svg", Svg(Logo.White, Logo.Cyan, Logo.Blue, Logo.Ink, Logo.Stroke));
        W("pem-logo-for-light-bg.svg", Svg(Logo.Ink, Logo.Cyan, Logo.Blue, null, 0));
        W("pem-logo-white.svg", Svg(Logo.White, Logo.White, Logo.White, null, 0));
        W("pem-logo-ink.svg", Svg(Logo.Ink, Logo.Ink, Logo.Ink, null, 0));
        // app icon: rounded ink tile, logo 78 % wide
        double t = 1024, lw = t * 0.78, s = lw / Logo.W, lx = (t - lw) / 2, ly = (t - Logo.H * s) / 2;
        var ic = new StringBuilder();
        ic.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {t} {t}\" width=\"{t}\" height=\"{t}\" role=\"img\" aria-label=\"P.E.M\">\n  <title>P.E.M</title>\n");
        ic.Append($"  <rect width=\"{t}\" height=\"{t}\" rx=\"{t * 0.22}\" fill=\"{Logo.Hex(Logo.Ink)}\"/>\n");
        ic.Append($"  <g transform=\"translate({lx.ToString("0.###", CultureInfo.InvariantCulture)} {ly.ToString("0.###", CultureInfo.InvariantCulture)}) scale({s.ToString("0.######", CultureInfo.InvariantCulture)})\">\n");
        ic.Append($"    <path fill=\"#FFFFFF\" fill-rule=\"evenodd\" d=\"{Logo.P}\"/>\n    <path fill=\"{Logo.Hex(Logo.Cyan)}\" d=\"{Logo.E}\"/>\n    <path fill=\"{Logo.Hex(Logo.Blue)}\" d=\"{Logo.M}\"/>\n  </g>\n</svg>\n");
        W("pem-icon.svg", ic.ToString());
    }

    // ---------- PNG logos ----------
    static void Pngs()
    {
        foreach (var (name, p, e, m, bg) in new (string, Color, Color, Color, Color?)[] {
            ("pem-logo", Logo.White, Logo.Cyan, Logo.Blue, null),
            ("pem-logo-for-light-bg", Logo.Ink, Logo.Cyan, Logo.Blue, null),
            ("pem-logo-white", Logo.White, Logo.White, Logo.White, null),
            ("pem-logo-ink", Logo.Ink, Logo.Ink, Logo.Ink, null),
            ("pem-logo-on-ink", Logo.White, Logo.Cyan, Logo.Blue, Logo.Ink) })
        foreach (int width in new[] { 512, 1024, 2048 })
        {
            double pad = bg is null ? 0 : width * Logo.Stroke / Logo.W;
            int w = (int)Math.Round(width + 2 * pad), h = (int)Math.Round(width * Logo.H / Logo.W + 2 * pad);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen()) { if (bg is { } b) dc.DrawRectangle(new SolidColorBrush(b), null, new Rect(0, 0, w, h)); DrawLogo(dc, pad, pad, width, p, e, m); }
            SavePng(Bmp(dv, w, h), Path.Combine("png", $"{name}-{width}.png"));
        }
    }

    // ---------- icons ----------
    static BitmapSource Icon(int size, bool setup)
    {
        // small sizes: logo fills more of the tile so the letters stay readable
        double logoShare = size <= 24 ? 0.94 : size <= 48 ? 0.86 : 0.78;
        double radius = size * (size <= 24 ? 0.16 : 0.22);
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRoundedRectangle(new SolidColorBrush(Logo.Ink), null, new Rect(0, 0, size, size), radius, radius);
            double lw = size * logoShare, lh = lw * Logo.H / Logo.W;
            double ly = setup && size >= 32 ? size * 0.16 : (size - lh) / 2;
            DrawLogo(dc, (size - lw) / 2, ly, lw, Logo.White, Logo.Cyan, Logo.Blue);
            if (setup)
            {
                // installer badge: green disc with a down arrow, bottom-right
                double r = size * 0.23, cx = size - r - size * 0.04, cy = size - r - size * 0.04;
                dc.DrawEllipse(new SolidColorBrush(Logo.Ink), null, new Point(cx, cy), r + Math.Max(1, size * 0.03), r + Math.Max(1, size * 0.03));
                dc.DrawEllipse(new SolidColorBrush(Logo.Good), null, new Point(cx, cy), r, r);
                var pen = new Pen(new SolidColorBrush(Logo.Ink), Math.Max(1.2, size * 0.055)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                var g = new StreamGeometry();
                using (var c = g.Open())
                {
                    c.BeginFigure(new Point(cx, cy - r * 0.52), false, false); c.LineTo(new Point(cx, cy + r * 0.45), true, true);
                    c.BeginFigure(new Point(cx - r * 0.42, cy + r * 0.05), false, false); c.LineTo(new Point(cx, cy + r * 0.47), true, true); c.LineTo(new Point(cx + r * 0.42, cy + r * 0.05), true, true);
                }
                dc.DrawGeometry(null, pen, g);
            }
        }
        return Bmp(dv, size, size);
    }
    static void Icons()
    {
        int[] pngSizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256, 512, 1024 };
        foreach (var setup in new[] { false, true })
        {
            string baseName = setup ? "pem-setup-icon" : "pem-icon";
            foreach (int s in pngSizes) SavePng(Icon(s, setup), Path.Combine("icon", $"{baseName}-{s}.png"));
            WriteIco(Path.Combine(Out, "icon", setup ? "pem-setup.ico" : "pem.ico"), new[] { 16, 20, 24, 32, 40, 48, 64, 256 }.Select(s => (s, Icon(s, setup))).ToList());
        }
    }
    // ICO: sizes up to 64 as 32-bit BMP (with AND mask) for old readers such as System.Drawing.Icon, 256 as PNG.
    static void WriteIco(string path, List<(int Size, BitmapSource Img)> frames)
    {
        var blobs = new List<byte[]>();
        foreach (var (size, img) in frames)
        {
            if (size >= 256) { blobs.Add(PngBytes(img)); continue; }
            var px = new byte[size * size * 4]; img.CopyPixels(px, size * 4, 0);
            using var m = new MemoryStream(); using var bw = new BinaryWriter(m);
            bw.Write(40); bw.Write(size); bw.Write(size * 2); bw.Write((short)1); bw.Write((short)32); bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);
            for (int y = size - 1; y >= 0; y--) bw.Write(px, y * size * 4, size * 4);
            int maskStride = ((size + 31) / 32) * 4;
            for (int y = size - 1; y >= 0; y--)
            {
                var row = new byte[maskStride];
                for (int x = 0; x < size; x++) if (px[(y * size + x) * 4 + 3] == 0) row[x / 8] |= (byte)(0x80 >> (x % 8));
                bw.Write(row);
            }
            blobs.Add(m.ToArray());
        }
        using var f = new BinaryWriter(File.Create(path));
        f.Write((short)0); f.Write((short)1); f.Write((short)frames.Count);
        int offset = 6 + 16 * frames.Count;
        for (int i = 0; i < frames.Count; i++)
        {
            int s = frames[i].Size;
            f.Write((byte)(s >= 256 ? 0 : s)); f.Write((byte)(s >= 256 ? 0 : s)); f.Write((byte)0); f.Write((byte)0);
            f.Write((short)1); f.Write((short)32); f.Write(blobs[i].Length); f.Write(offset); offset += blobs[i].Length;
        }
        foreach (var b in blobs) f.Write(b);
    }

    // ---------- social preview and README banner ----------
    static void TriBar(DrawingContext dc, double x, double y, double w, double h)
    {
        double third = w / 3;
        dc.DrawRectangle(new SolidColorBrush(Logo.White), null, new Rect(x, y, third, h));
        dc.DrawRectangle(new SolidColorBrush(Logo.Cyan), null, new Rect(x + third, y, third, h));
        dc.DrawRectangle(new SolidColorBrush(Logo.Blue), null, new Rect(x + 2 * third, y, third, h));
    }
    static void Social()
    {
        var fg1 = Logo.C("#AEB6C6"); var fg2 = Logo.C("#6F788C");
        void Card(string rel, int w, int h, double logoW, double logoY, string line1, string line2, double size1)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Logo.Ink), null, new Rect(0, 0, w, h));
                DrawLogo(dc, (w - logoW) / 2, logoY, logoW, Logo.White, Logo.Cyan, Logo.Blue);
                double ty = logoY + logoW * Logo.H / Logo.W + size1 * 1.4;
                var t1 = Text(line1, size1, fg1, FontWeights.SemiBold); dc.DrawText(t1, new Point((w - t1.Width) / 2, ty));
                var t2 = Text(line2, size1 * 0.62, fg2, FontWeights.Normal); dc.DrawText(t2, new Point((w - t2.Width) / 2, ty + t1.Height + size1 * 0.35));
                TriBar(dc, 0, h - 8, w, 8);
            }
            SavePng(Bmp(dv, w, h), rel);
        }
        Card(Path.Combine("social", "github-social-preview.png"), 1280, 640, 520, 150,
             "Mouse & keyboard → virtual Xbox controller", "Windows  ·  .NET 8  ·  MIT", 40);
        Card(Path.Combine("social", "readme-banner.png"), 1280, 460, 360, 64,
             "Mouse & keyboard → virtual Xbox controller", "Mouse e teclado → controle de Xbox virtual", 34);
    }

    // ---------- images for the brand guide ----------
    static void GuideImages()
    {
        var fg1 = Logo.C("#AEB6C6"); var fg2 = Logo.C("#6F788C"); var line = Logo.C("#222A3A");
        // palette
        {
            var sw = new (string Name, Color C, string Use)[] {
                ("Ink", Logo.Ink, "Backgrounds"), ("White", Logo.White, "P, main text"),
                ("Signal Cyan", Logo.Cyan, "E, highlights, links"), ("Drive Blue", Logo.Blue, "M, buttons, focus") };
            int w = 1280, h = 400; var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Logo.C("#0B0D12")), null, new Rect(0, 0, w, h));
                for (int i = 0; i < sw.Length; i++)
                {
                    double x = 40 + i * 305;
                    dc.DrawRoundedRectangle(new SolidColorBrush(sw[i].C), new Pen(new SolidColorBrush(line), 2), new Rect(x, 40, 280, 200), 16, 16);
                    dc.DrawText(Text(sw[i].Name, 28, Logo.White, FontWeights.SemiBold), new Point(x, 262));
                    dc.DrawText(Text($"{Logo.Hex(sw[i].C)}   RGB {sw[i].C.R} {sw[i].C.G} {sw[i].C.B}", 18, fg1, FontWeights.Normal), new Point(x, 304));
                    dc.DrawText(Text(sw[i].Use, 18, fg2, FontWeights.Normal), new Point(x, 334));
                }
            }
            SavePng(Bmp(dv, w, h), Path.Combine("guide", "palette.png"));
        }
        // construction grid: 1 unit = stroke width
        {
            double s = 2.0, pad = 70; int w = (int)(Logo.W * s + 2 * pad), h = (int)(Logo.H * s + 2 * pad + 40);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Logo.Ink), null, new Rect(0, 0, w, h));
                var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(70, 0x6F, 0x78, 0x8C)), 1);
                for (double u = 0; u <= Logo.W + 0.1; u += Logo.Stroke) dc.DrawLine(gridPen, new Point(pad + u * s, pad), new Point(pad + u * s, pad + Logo.H * s));
                for (double u = 0; u <= Logo.H + 0.1; u += Logo.Stroke) dc.DrawLine(gridPen, new Point(pad, pad + u * s), new Point(pad + Logo.W * s, pad + u * s));
                DrawLogo(dc, pad, pad, Logo.W * s, Logo.White, Logo.Cyan, Logo.Blue, 0.85);
                var outline = new Pen(new SolidColorBrush(Logo.C("#FFB347")), 1.5) { DashStyle = DashStyles.Dash };
                dc.DrawRectangle(null, outline, new Rect(pad, pad, Logo.W * s, Logo.H * s));
                dc.DrawText(Text("1 unit = stroke width (51 of 512)   ·   all corner cuts 45°   ·   V and E slant 4:3   ·   proportion 512 : 273", 20, fg1, FontWeights.Normal), new Point(pad, pad + Logo.H * s + 24));
            }
            SavePng(Bmp(dv, w, h), Path.Combine("guide", "construction.png"));
        }
        // clear space: 1 unit on every side
        {
            double s = 1.4, u = Logo.Stroke * s, pad = 80; int w = (int)(Logo.W * s + 2 * (pad + u)), h = (int)(Logo.H * s + 2 * (pad + u));
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Logo.Ink), null, new Rect(0, 0, w, h));
                var zone = new Rect(pad, pad, Logo.W * s + 2 * u, Logo.H * s + 2 * u);
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(40, 0x00, 0xE3, 0xFD)), new Pen(new SolidColorBrush(Logo.Cyan), 1.5) { DashStyle = DashStyles.Dash }, zone);
                DrawLogo(dc, pad + u, pad + u, Logo.W * s, Logo.White, Logo.Cyan, Logo.Blue);
                var lbl = Text("1 unit", 18, Logo.Cyan, FontWeights.SemiBold);
                dc.DrawText(lbl, new Point(pad + 4, pad + 4));
                dc.DrawText(Text("Keep at least 1 unit (one stroke width) clear around the logo.", 20, fg1, FontWeights.Normal), new Point(pad, pad + zone.Height + 18));
            }
            SavePng(Bmp(dv, w, h + 50), Path.Combine("guide", "clear-space.png"));
        }
        // icon sizes strip
        {
            int[] sizes = { 16, 24, 32, 48, 64, 128, 256 }; int w = 40 + sizes.Sum() + 40 * sizes.Length, h = 360;
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Logo.C("#1C2232")), null, new Rect(0, 0, w, h));
                double x = 40;
                foreach (int s in sizes)
                {
                    dc.DrawImage(Icon(s, false), new Rect(x, 40 + (256 - s), s, s));
                    var t = Text($"{s}", 16, fg1, FontWeights.Normal); dc.DrawText(t, new Point(x + (s - t.Width) / 2, 310));
                    x += s + 40;
                }
            }
            SavePng(Bmp(dv, w, h), Path.Combine("guide", "icon-sizes.png"));
        }
        // logo on dark vs light
        {
            int w = 1280, h = 360; var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Logo.Ink), null, new Rect(0, 0, w / 2, h));
                dc.DrawRectangle(new SolidColorBrush(Logo.C("#F2F5FA")), null, new Rect(w / 2, 0, w / 2, h));
                DrawLogo(dc, 100, (h - 440 * Logo.H / Logo.W) / 2, 440, Logo.White, Logo.Cyan, Logo.Blue);
                DrawLogo(dc, w / 2 + 100, (h - 440 * Logo.H / Logo.W) / 2, 440, Logo.Ink, Logo.Cyan, Logo.Blue);
            }
            SavePng(Bmp(dv, w, h), Path.Combine("guide", "dark-and-light.png"));
        }
        // contrast ratios for the guide
        double L(Color c) { double f(byte v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); } return 0.2126 * f(c.R) + 0.7152 * f(c.G) + 0.0722 * f(c.B); }
        double Cr(Color a, Color b) { double x = L(a), y = L(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }
        Console.WriteLine($"contrast White/Ink {Cr(Logo.White, Logo.Ink):0.0}, Cyan/Ink {Cr(Logo.Cyan, Logo.Ink):0.0}, Blue/Ink {Cr(Logo.Blue, Logo.Ink):0.0}, White/Blue {Cr(Logo.White, Logo.Blue):0.0}, Ink/Cyan {Cr(Logo.Ink, Logo.Cyan):0.0}, Blue/Light {Cr(Logo.Blue, Logo.C("#F2F5FA")):0.0}, Cyan/Light {Cr(Logo.Cyan, Logo.C("#F2F5FA")):0.0}");
    }
}
