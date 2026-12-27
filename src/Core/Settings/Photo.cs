using System.Runtime.InteropServices;

namespace JarvisDesktop.Settings;

/// <summary>A picture in memory, with the drawing functions every Windows has (GDI+). Only used in the short helper runs, never in the part that is always there.</summary>
public sealed unsafe class Photo : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct Start { public uint Version; public nint Callback; public int A, B; }
    [StructLayout(LayoutKind.Sequential)] struct Data { public int W, H, Line, Format; public nint Scan, Rest; }
    [StructLayout(LayoutKind.Sequential)] struct Parameters { public nint Count; public Guid Id; public uint Values, Type; public nint Value; }
    [StructLayout(LayoutKind.Sequential)] struct Rect { public int X, Y, W, H; }
    [DllImport("gdiplus.dll")] static extern int GdiplusStartup(out nint token, in Start s, nint no); [DllImport("gdiplus.dll", CharSet = CharSet.Unicode)] static extern int GdipCreateBitmapFromFile(string file, out nint b); [DllImport("gdiplus.dll")] static extern int GdipCreateBitmapFromScan0(int w, int h, int line, int format, nint scan, out nint b);
    [DllImport("gdiplus.dll")] static extern int GdipGetImageWidth(nint b, out int w); [DllImport("gdiplus.dll")] static extern int GdipGetImageHeight(nint b, out int h); [DllImport("gdiplus.dll")] static extern int GdipGetImageGraphicsContext(nint b, out nint g); [DllImport("gdiplus.dll")] static extern int GdipDeleteGraphics(nint g); [DllImport("gdiplus.dll")] static extern int GdipDisposeImage(nint b);
    [DllImport("gdiplus.dll")] static extern int GdipSetInterpolationMode(nint g, int mode); [DllImport("gdiplus.dll")] static extern int GdipSetPixelOffsetMode(nint g, int mode); [DllImport("gdiplus.dll")] static extern int GdipDrawImageRectRectI(nint g, nint b, int x, int y, int w, int h, int sx, int sy, int sw, int sh, int unit, nint attributes, nint callback, nint data);
    [DllImport("gdiplus.dll")] static extern int GdipCreateImageAttributes(out nint a); [DllImport("gdiplus.dll")] static extern int GdipSetImageAttributesWrapMode(nint a, int mode, uint color, int clamp); [DllImport("gdiplus.dll")] static extern int GdipDisposeImageAttributes(nint a);
    [DllImport("gdiplus.dll", CharSet = CharSet.Unicode)] static extern int GdipSaveImageToFile(nint b, string file, in Guid encoder, in Parameters p); [DllImport("gdiplus.dll")] static extern int GdipBitmapLockBits(nint b, in Rect r, uint how, int format, ref Data d); [DllImport("gdiplus.dll")] static extern int GdipBitmapUnlockBits(nint b, ref Data d); [DllImport("gdiplus.dll")] static extern int GdipImageRotateFlip(nint b, int how); [DllImport("gdiplus.dll")] static extern int GdipGetPropertyItemSize(nint b, uint id, out uint size); [DllImport("gdiplus.dll")] static extern int GdipGetPropertyItem(nint b, uint id, uint size, byte* item);
    const int Bgr32 = 0x22009;
    static nint _token; nint _b; public readonly int Width, Height;
    static void Ok(int s) { if (s != 0) throw new InvalidDataException("Windows cannot read or write this picture (" + s + ")"); }
    static void Ready() { if (_token == 0) Ok(GdiplusStartup(out _token, new Start { Version = 1 }, 0)); }

    Photo(nint b) { _b = b; Ok(GdipGetImageWidth(b, out Width)); Ok(GdipGetImageHeight(b, out Height)); if (Width < 1 || Height < 1) throw new InvalidDataException("An empty picture"); }
    public static Photo Load(string file) { Ready(); Ok(GdipCreateBitmapFromFile(file, out nint b)); Turn(b); return new(b); }
    /// <summary>Photos of a phone lie on their side and only carry a note that says so (Exif 274).</summary>
    static void Turn(nint b) { if (GdipGetPropertyItemSize(b, 0x112, out uint size) != 0 || size is < 26 or > 200) return; var item = stackalloc byte[200]; if (GdipGetPropertyItem(b, 0x112, size, item) != 0) return; int how = *(ushort*)*(nint*)(item + 16) switch { 3 => 2, 6 => 1, 8 => 3, _ => 0 }; if (how > 0) _ = GdipImageRotateFlip(b, how); }
    /// <summary>Pixels as Windows gives them: BGRA, top line first. They are copied.</summary>
    public static Photo Of(ReadOnlySpan<byte> pixels, int w, int h) { Ready(); fixed (byte* p = pixels) { Ok(GdipCreateBitmapFromScan0(w, h, w * 4, Bgr32, (nint)p, out nint b)); using var raw = new Photo(b); return raw.Part(0, 0, w, h, w, h); } }

    /// <summary>A piece of it, in another size.</summary>
    public Photo Part(int x, int y, int w, int h, int toWidth, int toHeight)
    {
        Ok(GdipCreateBitmapFromScan0(toWidth, toHeight, 0, Bgr32, 0, out nint b)); Ok(GdipGetImageGraphicsContext(b, out nint g)); _ = GdipSetInterpolationMode(g, 7); _ = GdipSetPixelOffsetMode(g, 2);
        _ = GdipCreateImageAttributes(out nint edge); _ = GdipSetImageAttributesWrapMode(edge, 3, 0, 0);   // without this the outermost pixels get darker
        int s = GdipDrawImageRectRectI(g, _b, 0, 0, toWidth, toHeight, x, y, w, h, 2, edge, 0, 0); _ = GdipDisposeImageAttributes(edge); _ = GdipDeleteGraphics(g); if (s != 0) { _ = GdipDisposeImage(b); Ok(s); } return new(b);
    }
    /// <summary>The middle of it in the shape of a screen.</summary>
    public Photo Cover(int w, int h) { double k = Math.Min(Width / (double)w, Height / (double)h); int pw = Math.Max(1, (int)(w * k)), ph = Math.Max(1, (int)(h * k)); return Part((Width - pw) / 2, (Height - ph) / 2, pw, ph, w, h); }
    public void SaveJpeg(string file, int quality)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!); int q = quality; var p = new Parameters { Count = 1, Id = new("1d5be4b5-fa4a-452d-9cdd-5db35105e7eb"), Values = 1, Type = 4, Value = (nint)(&q) }; string fresh = file + ".new";
        Ok(GdipSaveImageToFile(_b, fresh, new Guid("557cf401-1a04-11d3-9a73-0000f81ef32e"), p)); File.Move(fresh, file, true);
    }
    public byte[] Pixels() { var d = new Data(); Ok(GdipBitmapLockBits(_b, new Rect { W = Width, H = Height }, 1, Bgr32, ref d)); var all = new byte[Width * Height * 4]; for (int y = 0; y < Height; y++) Marshal.Copy(d.Scan + y * d.Line, all, y * Width * 4, Width * 4); _ = GdipBitmapUnlockBits(_b, ref d); return all; }
    public void Dispose() { if (_b != 0) _ = GdipDisposeImage(_b); _b = 0; }

    /// <summary>How different two pictures are for the eye from far away: 0 = the same, 255 = black and white.</summary>
    public double Distance(Photo other) { using var a = Cover(32, 18); using var b = other.Cover(32, 18); byte[] x = a.Pixels(), y = b.Pixels(); long sum = 0; for (int i = 0; i < x.Length; i++) if (i % 4 != 3) sum += Math.Abs(x[i] - y[i]); return sum / (32 * 18 * 3.0); }

    /// <summary>The desktop as it is now (picture and icons, without windows), only the main screen.</summary>
    public static Photo? Desktop()
    {
        var progman = GetShellWindow(); if (progman == 0 || !GetWindowRect(progman, out var r)) return null; int w = r.R - r.L, h = r.B - r.T; if (w < 100 || h < 100) return null;
        nint dc = CreateCompatibleDC(0); var head = new Head { Size = 40, W = w, H = -h, Planes = 1, Bits = 32 }; nint map = CreateDIBSection(dc, head, 0, out nint bits, 0, 0), old = SelectObject(dc, map);
        try { if (map == 0 || !PrintWindow(progman, dc, 2)) return null; using var all = Of(new ReadOnlySpan<byte>((void*)bits, w * h * 4), w, h); int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1); return all.Part(-r.L, -r.T, sw, sh, sw, sh); }   // the main screen begins at 0, 0
        finally { SelectObject(dc, old); DeleteObject(map); DeleteDC(dc); }
    }
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] struct Head { public uint Size; public int W, H; public ushort Planes, Bits; public uint C, S; public int X, Y; public uint U, I; }
    [DllImport("user32.dll")] static extern nint GetShellWindow(); [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out RECT r); [DllImport("user32.dll")] static extern bool PrintWindow(nint h, nint dc, uint how); [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc); [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc); [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc, nint o); [DllImport("gdi32.dll")] static extern bool DeleteObject(nint o); [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc, in Head h, uint use, out nint bits, nint section, uint offset);
}

/// <summary>The colors of a look, taken from a picture: the accent has the strongest color of the picture, the others are dark shades of the same family.</summary>
public static class Palette
{
    public static (uint Accent, uint On, uint Tint, uint Ground, int Veil) Of(Photo photo)
    {
        using var small = photo.Cover(160, 90); var px = small.Pixels(); var weight = new double[36]; double sumC = 0, sumL = 0; int n = px.Length / 4; var all = new (double L, double C, double H)[n];
        for (int i = 0; i < n; i++) { var c = all[i] = ToLch(px[i * 4 + 2], px[i * 4 + 1], px[i * 4]); sumC += c.C; sumL += c.L; if (c.C > .02) weight[(int)(c.H / 10) % 36] += c.C * c.C * (c.L is > .15 and < .97 ? 1 : .2); }
        double colorful = sumC / n; int best = Enumerable.Range(0, 36).MaxBy(h => weight[(h + 35) % 36] + 2 * weight[h] + weight[(h + 1) % 36]); double sx = 0, sy = 0, cs = 0, w = 0;
        foreach (var c in all) { double d = Math.Abs((c.H - best * 10 - 5 + 540) % 360 - 180); if (d > 25 || c.C <= .02) continue; double k = c.C * c.C; sx += Math.Cos(c.H * Math.PI / 180) * k; sy += Math.Sin(c.H * Math.PI / 180) * k; cs += c.C * k; w += k; }
        double hue = w == 0 ? 0 : (Math.Atan2(sy, sx) * 180 / Math.PI + 360) % 360, strong = w == 0 ? 0 : cs / w; var lit = all.Where(c => c.L > .32).ToList(); bool grey = strong < .024 || lit.Count < n / 200 || lit.Average(c => c.C) < .012;   // only what is bright enough to have a color counts, not a black sky                                            // a grey picture gets a white accent, as in the video
        var accent = grey ? ToRgb(.94, .004, hue) : ToRgb(.79, Math.Clamp(strong * .8, .055, .115), hue); var on = ToRgb(.23, grey ? .004 : .04, hue); double mood = Math.Clamp(colorful * 1.1, .004, .085);
        // How dark the glass has to be, so that white text can be read on the brightest place (the picture is blurred there, so single bright points do not count)
        using var soft = photo.Cover(16, 9); var s = soft.Pixels(); double bright = Enumerable.Range(0, s.Length / 4).Max(i => Light(s[i * 4 + 2], s[i * 4 + 1], s[i * 4])); int veil = 40; while (veil < 88 && bright * Math.Pow(1 - veil / 100.0, 2.2) + .008 > .12) veil += 2;
        return (accent, on, ToRgb(grey ? .36 : .28, mood, hue), ToRgb(.18, mood * .45, hue), veil);
    }
    static double Light(byte r, byte g, byte b) => .2126 * Linear(r) + .7152 * Linear(g) + .0722 * Linear(b);
    static double Linear(double v) { v /= 255; return v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); }
    static double Curved(double v) => 255 * (v <= .0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1 / 2.4) - .055);

    /// <summary>Lightness, strength and hue the way the eye sees them (OKLCH, Björn Ottosson, public domain).</summary>
    public static (double L, double C, double H) ToLch(byte r8, byte g8, byte b8)
    {
        double r = Linear(r8), g = Linear(g8), b = Linear(b8), l = Math.Cbrt(.4122214708 * r + .5363325363 * g + .0514459929 * b), m = Math.Cbrt(.2119034982 * r + .6806995451 * g + .1073969566 * b), s = Math.Cbrt(.0883024619 * r + .2817188376 * g + .6299787005 * b);
        double L = .2104542553 * l + .7936177850 * m - .0040720468 * s, A = 1.9779984951 * l - 2.4285922050 * m + .4505937099 * s, B = .0259040371 * l + .7827717662 * m - .8086757660 * s; return (L, Math.Sqrt(A * A + B * B), (Math.Atan2(B, A) * 180 / Math.PI + 360) % 360);
    }
    public static uint ToRgb(double L, double C, double hue)
    {
        for (; ; C *= .94)                                                                              // too strong for a screen: a little less of it, but the same hue
        {
            double a = C * Math.Cos(hue * Math.PI / 180), b = C * Math.Sin(hue * Math.PI / 180), l = Math.Pow(L + .3963377774 * a + .2158037573 * b, 3), m = Math.Pow(L - .1055613458 * a - .0638541728 * b, 3), s = Math.Pow(L - .0894841775 * a - 1.2914855480 * b, 3);
            double r = 4.0767416621 * l - 3.3077115913 * m + .2309699292 * s, g = -1.2684380046 * l + 2.6097574011 * m - .3413193965 * s, e = -.0041960863 * l - .7034186147 * m + 1.7076147010 * s;
            if (C > .003 && (r is < -.001 or > 1.001 || g is < -.001 or > 1.001 || e is < -.001 or > 1.001)) continue;
            uint One(double v) => (uint)Math.Clamp(Math.Round(Curved(Math.Clamp(v, 0, 1))), 0, 255); return One(r) << 16 | One(g) << 8 | One(e);
        }
    }
}
