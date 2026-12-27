using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using static JarvisDesktop.Bars.Com;

namespace JarvisDesktop.Bars;

[StructLayout(LayoutKind.Sequential)]
public record struct Box(float Left, float Top, float Right, float Bottom)
{
    public readonly float Width => Right - Left; public readonly float Height => Bottom - Top; public readonly float CenterX => (Left + Right) / 2; public readonly float CenterY => (Top + Bottom) / 2;
    public static Box At(double x, double y, double w, double h) => new((float)x, (float)y, (float)(x + w), (float)(y + h));
    public readonly Box Inset(float d) => new(Left + d, Top + d, Right - d, Bottom - d);
    public readonly bool Has(float x, float y) => x >= Left && x < Right && y >= Top && y < Bottom;
}

/// <summary>A font as it is asked for. Size in screen pixels.</summary>
public readonly record struct Font(string Family, int Weight, float Size);

/// <summary>
/// Drawing with what Windows already has: Direct2D for shapes and DirectWrite for text, both computed by the processor, so that no
/// graphics driver is loaded into our memory. The numbers in the calls are places in the function tables of the Windows headers
/// (d2d1.h, dwrite.h), read with experiments\facts\vt.py. Everything here belongs to one thread.
/// </summary>
static unsafe partial class Ink
{
    [DllImport("d2d1.dll")] static extern int D2D1CreateFactory(int type, in Guid iid, void* options, out void* factory);
    [DllImport("dwrite.dll")] static extern int DWriteCreateFactory(int type, in Guid iid, out void* factory);
    [StructLayout(LayoutKind.Sequential)] struct TargetProperties { public int Type, Format, Alpha; public float DpiX, DpiY; public int Usage, Level; }
    [StructLayout(LayoutKind.Sequential)] struct StrokeProperties { public int Start, End, Dash, Join; public float Miter; public int Style; public float Offset; }
    [StructLayout(LayoutKind.Sequential)] struct Arc { public float X, Y, Rx, Ry, Angle; public int Sweep, Large; }
    [StructLayout(LayoutKind.Sequential)] struct Curve { public float X1, Y1, X2, Y2, X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct TextMetrics { public float Left, Top, Width, WidthAll, Height, LayoutWidth, LayoutHeight; public uint Bidi, Lines; }
    [StructLayout(LayoutKind.Sequential)] struct Trimming { public int How; public uint Delimiter, Count; }
    [StructLayout(LayoutKind.Sequential)] public struct P(float x, float y) { public float X = x, Y = y; }

    static void* _d2d, _write, _target, _round; static readonly Dictionary<Font, nint> Formats = []; static readonly Dictionary<string, (nint Shape, bool Filled)[]> Shapes = [];

    /// <summary>The one drawing target. Every sheet of paper is put under it when it is drawn on, so pictures and brushes can be shared.</summary>
    public static void* Target
    {
        get
        {
            if (_target != null) return _target;
            void* t; var p = new TargetProperties { Type = 1, Format = 87, Alpha = 1, DpiX = 96, DpiY = 96 };                 // drawn by the processor, BGRA, premultiplied
            Ok(((delegate* unmanaged<void*, TargetProperties*, void**, int>)Table(D2D)[16])(D2D, &p, &t)); _target = t;
            ((delegate* unmanaged<void*, int, void>)Table(t)[34])(t, 2); return t;                                              // text in greys: color fringes look wrong on glass
        }
    }
    static void* D2D { get { if (_d2d == null) Ok(D2D1CreateFactory(0, new Guid("06152247-6f50-465a-9245-118bfd3b6007"), null, out _d2d)); return _d2d; } }
    static void* Write { get { if (_write == null) Ok(DWriteCreateFactory(0, new Guid("b859ee5a-d838-4b5b-a2e8-1adc7d93db48"), out _write)); return _write; } }
    /// <summary>Lines with round ends and corners, as in the icon family.</summary>
    public static void* RoundLine { get { if (_round == null) { void* s; var p = new StrokeProperties { Start = 2, End = 2, Dash = 2, Join = 2, Miter = 1 }; Ok(((delegate* unmanaged<void*, StrokeProperties*, float*, uint, void**, int>)Table(D2D)[11])(D2D, &p, null, 0, &s)); _round = s; } return _round; } }

    public static void* Format(Font f)
    {
        if (Formats.TryGetValue(f, out var known)) return (void*)known;
        void* t; fixed (char* name = f.Family, local = "en-us") Ok(((delegate* unmanaged<void*, char*, void*, int, int, int, float, char*, void**, int>)Table(Write)[15])(Write, name, null, f.Weight, 0, 5, f.Size, local, &t));
        void* dots; Ok(((delegate* unmanaged<void*, void*, void**, int>)Table(Write)[20])(Write, t, &dots)); var cut = new Trimming { How = 1 };
        Ok(((delegate* unmanaged<void*, int, int>)Table(t)[5])(t, 1)); Ok(((delegate* unmanaged<void*, int, int>)Table(t)[4])(t, 2)); Ok(((delegate* unmanaged<void*, Trimming*, void*, int>)Table(t)[9])(t, &cut, dots)); Release(ref dots);   // one line, middle of the height, cut with "..."
        Formats[f] = (nint)t; return t;
    }
    public static float Measure(string text, Font f)
    {
        if (text.Length == 0) return 0;
        void* l; var format = Format(f); fixed (char* s = text) Ok(((delegate* unmanaged<void*, char*, uint, void*, float, float, void**, int>)Table(Write)[18])(Write, s, (uint)text.Length, format, 100000, 1000, &l));
        TextMetrics m; int hr = ((delegate* unmanaged<void*, TextMetrics*, int>)Table(l)[60])(l, &m); Release(ref l); Ok(hr); return m.WidthAll;
    }

    /// <summary>The shapes of an icon on its grid of 24. Made once, then kept.</summary>
    public static (nint Shape, bool Filled)[] Icon(string name)
    {
        if (Shapes.TryGetValue(name, out var known)) return known;
        var list = Icons.All[name].Split(';').Select(part =>
        {
            var w = part.Split(' ', 2); if (w[0] is "p" or "f") return ((nint)Path(w[1]), w[0] == "f");
            var n = w[1].Split(' ').Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            string d = w[0] == "r" ? Rounded(n[0], n[1], n[2], n[3], n[4]) : FormattableString.Invariant($"M{n[0] - n[2]} {n[1]}a{n[2]} {n[2]} 0 1 0 {2 * n[2]} 0a{n[2]} {n[2]} 0 1 0 {-2 * n[2]} 0z");
            return ((nint)Path(d), w[0] == "d");
        }).ToArray();
        return Shapes[name] = list;
    }
    static string Rounded(float x, float y, float w, float h, float r) => FormattableString.Invariant($"M{x + r} {y}h{w - 2 * r}a{r} {r} 0 0 1 {r} {r}v{h - 2 * r}a{r} {r} 0 0 1 {-r} {r}h{-(w - 2 * r)}a{r} {r} 0 0 1 {-r} {-r}v{-(h - 2 * r)}a{r} {r} 0 0 1 {r} {-r}z");

    [GeneratedRegex(@"[a-zA-Z]|[-+]?(?:\d+\.?\d*|\.\d+)")] private static partial Regex Words();
    /// <summary>A shape from the path text of an SVG file (M L H V C S A Z, big and small letters).</summary>
    static void* Path(string d)
    {
        void* shape, sink; Ok(((delegate* unmanaged<void*, void**, int>)Table(D2D)[10])(D2D, &shape)); Ok(((delegate* unmanaged<void*, void**, int>)Table(shape)[17])(shape, &sink)); var t = Table(sink);
        var words = Words().Matches(d).Select(m => m.Value).ToArray(); int i = 0; float x = 0, y = 0, sx = 0, sy = 0, cx = 0, cy = 0; char c = 'M'; bool open = false;
        float N() => float.Parse(words[i++], CultureInfo.InvariantCulture);
        ((delegate* unmanaged<void*, int, void>)t[3])(sink, 1);
        while (i < words.Length)
        {
            if (char.IsLetter(words[i][0])) c = words[i++][0]; bool near = char.IsLower(c); float ox = near ? x : 0, oy = near ? y : 0; bool curve = false;
            switch (char.ToUpperInvariant(c))
            {
                case 'M': if (open) ((delegate* unmanaged<void*, int, void>)t[8])(sink, 0); x = sx = ox + N(); y = sy = oy + N(); ((delegate* unmanaged<void*, P, int, void>)t[5])(sink, new(x, y), 0); open = true; c = near ? 'l' : 'L'; break;
                case 'L': x = ox + N(); y = oy + N(); Line(sink, x, y); break;
                case 'H': x = ox + N(); Line(sink, x, y); break;
                case 'V': y = oy + N(); Line(sink, x, y); break;
                case 'C' or 'S':
                    var b = new Curve { X1 = 2 * x - cx, Y1 = 2 * y - cy }; if (char.ToUpperInvariant(c) == 'C') { b.X1 = ox + N(); b.Y1 = oy + N(); }
                    b.X2 = ox + N(); b.Y2 = oy + N(); b.X = ox + N(); b.Y = oy + N(); (cx, cy, x, y, curve) = (b.X2, b.Y2, b.X, b.Y, true); ((delegate* unmanaged<void*, Curve*, void>)t[11])(sink, &b); break;
                case 'A': var a = new Arc { Rx = N(), Ry = N(), Angle = N(), Large = (int)N(), Sweep = (int)N() }; a.X = x = ox + N(); a.Y = y = oy + N(); ((delegate* unmanaged<void*, Arc*, void>)t[14])(sink, &a); break;
                case 'Z': ((delegate* unmanaged<void*, int, void>)t[8])(sink, 1); open = false; (x, y) = (sx, sy); if (i < words.Length && char.ToUpperInvariant(words[i][0]) != 'M') { ((delegate* unmanaged<void*, P, int, void>)t[5])(sink, new(x, y), 0); open = true; } break;
                default: throw new FormatException("Unknown letter in a path: " + c);
            }
            if (!curve) (cx, cy) = (x, y);
        }
        if (open) ((delegate* unmanaged<void*, int, void>)t[8])(sink, 0);
        int hr = ((delegate* unmanaged<void*, int>)t[9])(sink); Release(ref sink); Ok(hr); return shape;
        static void Line(void* sink, float x, float y) => ((delegate* unmanaged<void*, P, void>)Table(sink)[10])(sink, new(x, y));
    }

    /// <summary>Gives everything back. The next drawing starts again by itself.</summary>
    public static void Close()
    {
        foreach (var f in Formats.Values) { var p = (void*)f; Release(ref p); } Formats.Clear();
        foreach (var list in Shapes.Values) foreach (var s in list) { var p = (void*)s.Shape; Release(ref p); } Shapes.Clear();
        Paper.Forget(); Release(ref _round); Release(ref _target); Release(ref _write); Release(ref _d2d);
    }
}
