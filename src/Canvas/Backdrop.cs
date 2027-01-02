using System.Runtime.InteropServices;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Canvas;

/// <summary>
/// Small windows of one color or with a soft picture, never seen themselves. The view uses their live pictures as plates, shadows and dots.
/// They wait ready as long as the desktop is an endless ground, so that a drag begins at once; the big picture with the dots is only there
/// while something moves. Windows cuts off a picture that is stretched to more than its own size (seen on build 26300), but
/// not when only an inner part of it is asked for. So each of them has an edge that is never used.
/// </summary>
sealed class Plates : IDisposable
{
    public const int Edge = 2; const string Soft = "JarvisDesktop.Soft"; public readonly nint Black, Accent; readonly nint _accentBrush, _blackBrush; nint _dots; static readonly WndProc Proc = DefWindowProc; static int _number; static bool _ready;
    readonly Dictionary<(int, int), nint> _shades = []; readonly HashSet<(int, int)> _used = [];
    /// <summary>The view rests: shadows that no window needs any more go, and the dots give their memory back.</summary>
    /// <param name="dots">They are wanted at all.</param>
    public void Rest(IEnumerable<Layout.Rect> windows, bool dots)
    {
        _used.Clear(); foreach (var w in windows) Shade((int)w.Width, (int)w.Height); foreach (var k in _shades.Keys.Where(k => !_used.Contains(k)).ToList()) { DestroyWindow(_shades[k]); _shades.Remove(k); }
        if (_painted) { _painted = false; DestroyWindow(_dots); _dots = 0; } if (dots) _ = Dots;
    }
    public Plates(uint accentBgr) { _blackBrush = CreateSolidBrush(0); _accentBrush = CreateSolidBrush(accentBgr); Black = Make(_blackBrush); Accent = Make(_accentBrush); }
    nint _ground, _groundBrush; uint _groundColor;
    /// <summary>The color behind the wallpaper.</summary>
    public nint Ground(uint bgr)
    {
        if (_ground != 0 && bgr == _groundColor) return _ground; if (_ground != 0) { DestroyWindow(_ground); DeleteObject(_groundBrush); } _groundColor = bgr; return _ground = Make(_groundBrush = CreateSolidBrush(bgr));
    }
    static nint Make(nint brush)
    {
        string name = "JarvisDesktop.Plate" + ++_number; var c = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = Proc, Instance = GetModuleHandle(0), Name = name, Background = brush }; RegisterClassEx(ref c);
        var h = CreateWindowEx(ToolWindow | NoActivate | ClickThrough, name, "", Popup, 0, 0, 8 + 2 * Edge, 8 + 2 * Edge, 0, 0, c.Instance, 0);
        int square = 1; DwmSetWindowAttribute(h, 33, ref square, 4); Flag(h, 13, true); ShowWindow(h, 4); return h;   // cloaked: Windows draws it, but nobody sees it
    }
    public static string SoftClass() { if (!_ready) { var c = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = Proc, Instance = GetModuleHandle(0), Name = Soft }; RegisterClassEx(ref c); _ready = true; } return Soft; }

    // ---- the dots of the ground

    public const int Tile = 1280, Step = 64;
    /// <summary>A square of the ground with 20 x 20 dots: light, with a dark edge, so that they can be seen on every wallpaper.</summary>
    public nint Dots => _dots != 0 ? _dots : _dots = PictureWindow(SoftClass(), Tile + 2 * Edge, Tile + 2 * Edge); bool _painted;
    /// <summary>This takes some thousandths of a second, so it is done after the first picture. The dots fade in anyway.</summary>
    public void PaintDots()
    {
        if (_painted) return; _painted = true; Paint(Dots, Tile + 2 * Edge, Tile + 2 * Edge, bits =>
    {
        const int r = 5; var dot = new uint[(2 * r + 1) * (2 * r + 1)]; for (int y = -r; y <= r; y++) for (int x = -r; x <= r; x++)
        {
            double d = Math.Sqrt(x * x + y * y), light = Math.Clamp(2.9 - d, 0, 1) * .72, dark = Math.Clamp((5 - d) / 2.6, 0, 1) * .25 * (1 - light); int a = (int)Math.Round((light + dark) * 255), c = (int)Math.Round(light * 255); dot[(y + r) * (2 * r + 1) + x + r] = (uint)(a << 24 | c << 16 | c << 8 | c);
        }
        var line = new int[2 * r + 1]; for (int cy = Step / 2; cy < Tile; cy += Step) for (int cx = Step / 2; cx < Tile; cx += Step) for (int y = 0; y <= 2 * r; y++) { for (int x = 0; x <= 2 * r; x++) line[x] = (int)dot[y * (2 * r + 1) + x]; Marshal.Copy(line, 0, bits + ((cy - r + y + Edge) * (Tile + 2 * Edge) + cx - r + Edge) * 4, line.Length); }
    });
    }

    // ---- the shadow of a window

    /// <summary>Room for the shadow around a window, at 100 %.</summary>
    public const int Margin = 48; const int Small = 8;
    /// <summary>A soft shadow for a window of this size, one point for 8 x 8 pixels. Stretched it looks the same.</summary>
    public (nint Window, RECT Part) Shade(int width, int height)
    {
        int w = Math.Max(8, (width + 2 * Margin) / Small), h = Math.Max(8, (height + 2 * Margin) / Small); var part = new RECT { Left = Edge, Top = Edge, Right = Edge + w, Bottom = Edge + h }; _used.Add((w, h)); if (_shades.TryGetValue((w, h), out nint known)) return (known, part);
        double[] Line(int n, int size, double down) { var a = new double[n]; for (int i = 0; i < n; i++) { double at = (i + .5) * (size + 2.0 * Margin) / n - Margin; a[i] = .5 * (Blur((at - down) / 15) - Blur((at - down - size) / 15)); } return a; }
        var xs = Line(w, width, 0); var ys = Line(h, height, 9); return (_shades[(w, h)] = Paint(PictureWindow(SoftClass(), w + 2 * Edge, h + 2 * Edge), w + 2 * Edge, h + 2 * Edge, bits => { var line = new int[w]; for (int y = 0; y < h; y++) { for (int x = 0; x < w; x++) line[x] = (int)(xs[x] * ys[y] * .46 * 255) << 24; Marshal.Copy(line, 0, bits + ((y + Edge) * (w + 2 * Edge) + Edge) * 4, w); } }), part);
    }
    /// <summary>From -1 to 1 like the edge of a blurred plate (the usual close formula for erf).</summary>
    static double Blur(double x) { double z = Math.Abs(x) / 1.41421356, t = 1 / (1 + .3275911 * z), e = 1 - ((((1.061405429 * t - 1.453152027) * t + 1.421413741) * t - .284496736) * t + .254829592) * t * Math.Exp(-z * z); return x < 0 ? -e : e; }

    public void Dispose() { DestroyWindow(Black); DestroyWindow(Accent); if (_ground != 0) { DestroyWindow(_ground); DeleteObject(_groundBrush); } if (_dots != 0) DestroyWindow(_dots); foreach (nint s in _shades.Values) DestroyWindow(s); DeleteObject(_blackBrush); DeleteObject(_accentBrush); }
}

/// <summary>The dots on the ground. They move with the windows, so one feels the ground also where it is empty. Far away, every second dot fades out, again and again, so it never gets crowded.</summary>
sealed class Dots(nint cover, Plates plates) : IDisposable
{
    readonly List<nint> _tiles = []; int _shown;
    /// <summary>Has to be called before the windows are connected: what is asked for later lies on top.</summary>
    public void Connect(int count) { while (_tiles.Count < count) { if (DwmRegisterThumbnail(cover, plates.Dots, out nint t) != 0) return; _tiles.Add(t); } }
    static int Fit(int width, int height, double size) => ((int)(width / size) + 2) * ((int)(height / size) + 2);
    /// <summary>How many tiles are needed at real size, and how many at most.</summary>
    public static int Near(int width, int height) => Fit(width, height, Plates.Tile); public static int Most(int width, int height) => Fit(width, height, Plates.Tile / 2.0) + Fit(width, height, Plates.Tile);

    public void Draw(Camera c, double strength)
    {
        int n = 0; if (strength > .01)
        {
            plates.PaintDots();
            double level = -Math.Log2(Math.Clamp(c.Zoom, Camera.MinZoom, 1)), whole = Math.Floor(level), part = level - whole;                 // between two levels both are there, one fades out, the other one in
            foreach (var (l, strong) in new[] { (whole, 1 - part), (whole + 1, part) })
            {
                double ground = Plates.Tile * Math.Pow(2, l), size = ground * c.Zoom; byte opacity = (byte)Math.Round(255 * strong * strength); if (opacity < 3) continue;
                var (x0, y0) = c.ToScreen(Math.Floor((c.X - c.Width / 2 / c.Zoom) / ground) * ground, Math.Floor((c.Y - c.Height / 2 / c.Zoom) / ground) * ground);
                for (double y = y0; y < c.Height; y += size) for (double x = x0; x < c.Width; x += size)
                {
                    if (n >= _tiles.Count) break; var p = new ThumbnailProperties { Flags = 1 | 2 | 4 | 8, Visible = 1, Opacity = opacity, Source = new() { Left = Plates.Edge, Top = Plates.Edge, Right = Plates.Edge + Plates.Tile, Bottom = Plates.Edge + Plates.Tile }, Destination = new() { Left = (int)Math.Round(x), Top = (int)Math.Round(y), Right = (int)Math.Round(x + size), Bottom = (int)Math.Round(y + size) } }; DwmUpdateThumbnailProperties(_tiles[n++], ref p);
                }
            }
        }
        for (int i = n; i < _shown; i++) { var p = new ThumbnailProperties { Flags = 8 }; DwmUpdateThumbnailProperties(_tiles[i], ref p); } _shown = n;
    }
    public void Dispose() { foreach (nint t in _tiles) DwmUnregisterThumbnail(t); _tiles.Clear(); }
}
