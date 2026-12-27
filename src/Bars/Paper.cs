using System.Runtime.InteropServices;
using static JarvisDesktop.Bars.Com;

namespace JarvisDesktop.Bars;

public enum Side { Left, Middle, Right }

/// <summary>A picture for the paper: an app icon, a cover, the glass. Pixels are BGRA with the transparency already multiplied in, top line first.</summary>
public sealed unsafe class Picture : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct Size { public uint W, H; }
    [StructLayout(LayoutKind.Sequential)] struct Properties { public int Format, Alpha; public float DpiX, DpiY; }
    [DllImport("shlwapi.dll")] static extern void* SHCreateMemStream(byte* data, uint length);
    internal void* Bitmap; public readonly int Width, Height;

    public Picture(ReadOnlySpan<byte> pixels, int width, int height)
    {
        if (pixels.Length < width * height * 4) throw new ArgumentException("Too few pixels");
        (Width, Height) = (width, height); var p = new Properties { Format = 87, Alpha = 1, DpiX = 96, DpiY = 96 }; void* b;
        fixed (byte* data = pixels) Ok(((delegate* unmanaged<void*, Size, void*, uint, Properties*, void**, int>)Table(Ink.Target)[4])(Ink.Target, new() { W = (uint)width, H = (uint)height }, data, (uint)width * 4, &p, &b)); Bitmap = b;
    }

    /// <summary>The middle square of a picture file (JPEG, PNG...), at the size it will have on the screen. Null when the file is broken.</summary>
    public static Picture? Square(byte[] file, int size)
    {
        void* all = null, stream = null, reader = null, frame = null, small = null, plain = null;
        try
        {
            all = Create("cacaf262-9370-4615-a13b-9f5539da4c0a", "ec5ec8a9-c395-4314-9c77-54d7a935ff70"); fixed (byte* d = file) stream = SHCreateMemStream(d, (uint)file.Length); if (stream == null) return null;
            void* r, f, s, c; Ok(((delegate* unmanaged<void*, void*, Guid*, int, void**, int>)Table(all)[4])(all, stream, null, 0, &r)); reader = r; Ok(((delegate* unmanaged<void*, uint, void**, int>)Table(r)[13])(r, 0, &f)); frame = f;
            uint w, h; Ok(((delegate* unmanaged<void*, uint*, uint*, int>)Table(f)[3])(f, &w, &h)); if (w == 0 || h == 0) return null; double k = size / (double)Math.Min(w, h); uint nw = (uint)Math.Max(size, Math.Round(w * k)), nh = (uint)Math.Max(size, Math.Round(h * k)); if (nw > 40 * size || nh > 40 * size) return null;
            Ok(((delegate* unmanaged<void*, void**, int>)Table(all)[11])(all, &s)); small = s; Ok(((delegate* unmanaged<void*, void*, uint, uint, int, int>)Table(s)[8])(s, f, nw, nh, 3));
            var bgra = new Guid("6fddc324-4e03-4bfe-b185-3d77768dc910"); Ok(((delegate* unmanaged<void*, void**, int>)Table(all)[10])(all, &c)); plain = c; Ok(((delegate* unmanaged<void*, void*, Guid*, int, void*, double, int, int>)Table(c)[8])(c, s, &bgra, 0, null, 0, 0));
            var part = stackalloc int[4] { (int)(nw - size) / 2, (int)(nh - size) / 2, size, size }; var pixels = new byte[size * size * 4]; fixed (byte* p = pixels) Ok(((delegate* unmanaged<void*, int*, uint, uint, byte*, int>)Table(c)[7])(c, part, (uint)size * 4, (uint)pixels.Length, p));
            return new(pixels, size, size);
        }
        catch (Exception oops) { Log.Quiet(oops); return null; }
        finally { Release(ref plain); Release(ref small); Release(ref frame); Release(ref reader); Release(ref stream); Release(ref all); }
    }
    public void Dispose() => Release(ref Bitmap);
}

/// <summary>A sheet of paper in memory with see-through parts. Colors are 0xAARRGGBB, sizes are screen pixels.</summary>
public sealed unsafe class Paper : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct Color { public float R, G, B, A; }
    [StructLayout(LayoutKind.Sequential)] struct Round { public Box R; public float X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct Oval { public float X, Y, Rx, Ry; }
    [StructLayout(LayoutKind.Sequential)] struct Matrix { public float A, B, C, D, X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct BrushProperties { public int ExtendX, ExtendY, Smooth; }
    [StructLayout(LayoutKind.Sequential)] struct Header { public uint Size; public int W, H; public ushort Planes, Bits; public uint C, S; public int X, Y; public uint U, I; }
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc); [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc); [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc, nint o); [DllImport("gdi32.dll")] static extern bool DeleteObject(nint o);
    [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc, ref Header h, uint use, out nint bits, nint section, uint offset);

    public readonly int Width, Height; public readonly nint Dc; readonly nint _map, _old, _bits; void* _t; static void* _brush; static void* _brushOf;

    public Paper(int width, int height)
    {
        (Width, Height) = (Math.Max(1, width), Math.Max(1, height)); Dc = CreateCompatibleDC(0); var h = new Header { Size = 40, W = Width, H = -Height, Planes = 1, Bits = 32 };
        _map = CreateDIBSection(Dc, ref h, 0, out _bits, 0, 0); if (_map == 0) { DeleteDC(Dc); throw new OutOfMemoryException("No memory for a picture of " + Width + " x " + Height); }
        _old = SelectObject(Dc, _map);
    }
    /// <summary>For tests and for the glass: the pixels themselves.</summary>
    public Span<byte> Pixels => new((void*)_bits, Width * Height * 4);

    /// <summary>Starts with an empty sheet and lets "what" draw on it.</summary>
    public void Draw(Action<Paper> what)
    {
        _t = Ink.Target; var all = stackalloc int[4] { 0, 0, Width, Height }; Ok(((delegate* unmanaged<void*, nint, int*, int>)Table(_t)[57])(_t, Dc, all));
        ((delegate* unmanaged<void*, void>)Table(_t)[48])(_t); var none = new Color(); ((delegate* unmanaged<void*, Color*, void>)Table(_t)[47])(_t, &none);
        try { what(this); } finally { Ok(((delegate* unmanaged<void*, void*, void*, int>)Table(_t)[49])(_t, null, null)); }
    }

    void* Brush(uint c)
    {
        var f = new Color { A = (c >> 24) / 255f, R = (c >> 16 & 255) / 255f, G = (c >> 8 & 255) / 255f, B = (c & 255) / 255f };
        if (_brush == null || _brushOf != _t) { void* b; Ok(((delegate* unmanaged<void*, Color*, void*, void**, int>)Table(_t)[8])(_t, &f, null, &b)); _brush = b; _brushOf = _t; } else ((delegate* unmanaged<void*, Color*, void>)Table(_brush)[8])(_brush, &f);
        return _brush;
    }
    internal static void Forget() { Release(ref _brush); _brushOf = null; }

    public void Fill(Box b, float radius, uint color) { var r = new Round { R = b, X = radius, Y = radius }; ((delegate* unmanaged<void*, Round*, void*, void>)Table(_t)[19])(_t, &r, Brush(color)); }
    /// <summary>An outline. It lies inside the box.</summary>
    public void Line(Box b, float radius, float width, uint color) { var r = new Round { R = b.Inset(width / 2), X = radius - width / 2, Y = radius - width / 2 }; ((delegate* unmanaged<void*, Round*, void*, float, void*, void>)Table(_t)[18])(_t, &r, Brush(color), width, null); }
    /// <summary>Fills a box with a piece of a picture. "at" = where the whole picture would lie.</summary>
    public void Fill(Box b, float radius, Picture picture, Box at)
    {
        void* brush; var how = new BrushProperties { Smooth = 1 }; Ok(((delegate* unmanaged<void*, void*, BrushProperties*, void*, void**, int>)Table(_t)[7])(_t, picture.Bitmap, &how, null, &brush));
        var m = new Matrix { A = at.Width / picture.Width, D = at.Height / picture.Height, X = at.Left, Y = at.Top }; ((delegate* unmanaged<void*, Matrix*, void>)Table(brush)[5])(brush, &m);
        var r = new Round { R = b, X = radius, Y = radius }; ((delegate* unmanaged<void*, Round*, void*, void>)Table(_t)[19])(_t, &r, brush); Release(ref brush);
    }
    public void Show(Picture p, Box at, float opacity = 1) => ((delegate* unmanaged<void*, void*, Box*, float, int, Box*, void>)Table(_t)[26])(_t, p.Bitmap, &at, opacity, 1, null);
    public void Dot(float x, float y, float radius, uint color) { var o = new Oval { X = x, Y = y, Rx = radius, Ry = radius }; ((delegate* unmanaged<void*, Oval*, void*, void>)Table(_t)[21])(_t, &o, Brush(color)); }

    /// <summary>An icon of the family, with its left top corner at x, y.</summary>
    public void Icon(string name, float x, float y, float size, uint color)
    {
        var m = new Matrix { A = size / 24, D = size / 24, X = x, Y = y }; var normal = new Matrix { A = 1, D = 1 }; var set = (delegate* unmanaged<void*, Matrix*, void>)Table(_t)[30]; set(_t, &m); var brush = Brush(color);
        foreach (var (shape, filled) in Ink.Icon(name)) if (filled) ((delegate* unmanaged<void*, void*, void*, void*, void>)Table(_t)[23])(_t, (void*)shape, brush, null); else ((delegate* unmanaged<void*, void*, void*, float, void*, void>)Table(_t)[22])(_t, (void*)shape, brush, 1.7f, Ink.RoundLine);
        set(_t, &normal);
    }
    /// <summary>One line of text in the middle of the box's height. Too long: cut with "...".</summary>
    public void Text(string text, Font font, Box b, uint color, Side side = Side.Left)
    {
        if (text.Length == 0) return; var f = Ink.Format(font); ((delegate* unmanaged<void*, int, int>)Table(f)[3])(f, side switch { Side.Left => 0, Side.Right => 1, _ => 2 });
        fixed (char* s = text) ((delegate* unmanaged<void*, char*, uint, void*, Box*, void*, int, int, void>)Table(_t)[27])(_t, s, (uint)text.Length, f, &b, Brush(color), 4, 0);   // 4 = emoji in color
    }
    public void Dispose() { SelectObject(Dc, _old); DeleteObject(_map); DeleteDC(Dc); }
}
