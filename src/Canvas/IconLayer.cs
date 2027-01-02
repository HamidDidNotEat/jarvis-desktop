using System.Runtime.InteropServices;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Canvas;

/// <summary>
/// The desktop icons as a layer that moves with the ground. Explorer draws them into a see-through window of their own, above the wallpaper
/// (seen on build 26300). So the whole layer is moved, and no icon loses its saved place. While the view moves, a picture of the layer glides
/// and gets smaller, and the real one is hidden for that moment.
/// </summary>
sealed class IconLayer : IDisposable
{
    [DllImport("user32.dll")] static extern bool PrintWindow(nint h, nint dc, uint how); [DllImport("gdi32.dll")] static extern bool SetViewportOrgEx(nint dc, int x, int y, nint old);
    public sealed record Shot(int[] Pixels, RECT Part, List<RECT> Cells);
    readonly bool _hidden; nint _window, _thumb; RECT _part; List<RECT> _cells = []; double _x, _y; bool _away;
    public IconLayer(Ground g, bool hidden) { _hidden = hidden; (_x, _y) = (g.X, g.Y); }

    public static (nint View, nint List) Find()
    {
        nint shell = GetShellWindow(), view = FindWindowEx(shell, 0, "SHELLDLL_DefView", null); for (nint h = 0; view == 0 && (h = FindWindowEx(0, h, "WorkerW", null)) != 0;) view = FindWindowEx(h, 0, "SHELLDLL_DefView", null);
        return (view, view == 0 ? 0 : FindWindowEx(view, 0, "SysListView32", null));
    }
    /// <summary>Only where the icons really have a layer of their own. In older versions of Windows the wallpaper belongs to the same window.</summary>
    public static bool There => Find() is { View: not 0 and var v, List: not 0 } && (GetWindowLongPtr(v, -20) & Layered) != 0;

    /// <summary>A picture of all icons with their transparency. It takes some thousandths of a second, so it is taken on the side.</summary>
    /// <param name="cells">Where the icons are now, in pixels of the screens.</param>
    public static Shot? Take(List<RECT> cells)
    {
        var (_, list) = Find(); if (list == 0 || cells.Count == 0 || !GetWindowRect(list, out var at)) return null; List<RECT> own = [.. cells.Select(c => new RECT { Left = c.Left - at.Left, Top = c.Top - at.Top, Right = c.Right - at.Left, Bottom = c.Bottom - at.Top })];
        var p = new RECT { Left = Math.Max(0, own.Min(c => c.Left) - 8), Top = Math.Max(0, own.Min(c => c.Top) - 8), Right = Math.Min(at.Width, own.Max(c => c.Right) + 8), Bottom = Math.Min(at.Height, own.Max(c => c.Bottom) + 24) }; int w = p.Width, h = p.Height; if (w < 8 || h < 8) return null;
        var head = new byte[40]; BitConverter.TryWriteBytes(head.AsSpan(0), 40); BitConverter.TryWriteBytes(head.AsSpan(4), w); BitConverter.TryWriteBytes(head.AsSpan(8), -h); head[12] = 1; head[14] = 32; nint dc = CreateCompatibleDC(0), map = CreateDIBSection(dc, head, 0, out nint bits, 0, 0), old = SelectObject(dc, map);
        try { if (map == 0) return null; SetViewportOrgEx(dc, -p.Left, -p.Top, 0); if (!PrintWindow(list, dc, 0)) return null; var px = new int[w * h]; Marshal.Copy(bits, px, 0, px.Length); return Array.Exists(px, c => (uint)c >> 24 is > 0 and < 255 || c == 0) ? new(px, p, own) : null; }      // without any transparency it would cover the wallpaper
        finally { SelectObject(dc, old); DeleteObject(map); DeleteDC(dc); }
    }
    public void Use(Shot? s)
    {
        if (_thumb != 0) return; if (_window != 0) { DestroyWindow(_window); _window = 0; } if (s == null) { _cells = []; return; } (_part, _cells) = (s.Part, s.Cells); const int e = Plates.Edge; int w = _part.Width, h = _part.Height;
        _window = Paint(PictureWindow(Plates.SoftClass(), w + 2 * e, h + 2 * e), w + 2 * e, h + 2 * e, bits => { for (int y = 0; y < h; y++) Marshal.Copy(s.Pixels, y * w, bits + ((y + e) * (w + 2 * e) + e) * 4, w); });
    }

    /// <summary>The picture takes the place of the real icons, below all windows.</summary>
    public bool Connect(nint cover)
    {
        if (_window == 0 || _thumb != 0 || DwmRegisterThumbnail(cover, _window, out _thumb) != 0) return false; if (!_hidden && Find().View is not 0 and var v) { _away = true; ShowWindowAsync(v, 0); } return true;
    }
    public void Disconnect() { if (_thumb != 0) DwmUnregisterThumbnail(_thumb); _thumb = 0; }
    (double X, double Y) Place(Ground g) { int vx = GetSystemMetrics(76), vy = GetSystemMetrics(77); return (vx - g.Area.Left + _part.Left + _x, vy - g.Area.Top + _part.Top + _y); }
    public void Draw(Camera c, Ground g)
    {
        var (px, py) = Place(g); var (x, y) = c.ToScreen(px, py); const int e = Plates.Edge;
        var p = new ThumbnailProperties { Flags = 1 | 2 | 4 | 8, Opacity = 255, Visible = 1, Source = new() { Left = e, Top = e, Right = e + _part.Width, Bottom = e + _part.Height }, Destination = new() { Left = (int)Math.Round(x), Top = (int)Math.Round(y), Right = (int)Math.Round(x) + (int)Math.Round(_part.Width * c.Zoom), Bottom = (int)Math.Round(y) + (int)Math.Round(_part.Height * c.Zoom) } }; DwmUpdateThumbnailProperties(_thumb, ref p);
    }

    /// <summary>The view rests: the real icons stand where their picture is.</summary>
    /// <returns>Where the icons are now, in pixels of the screens. Null: nobody knows.</returns>
    public List<RECT>? Rest(Ground g)
    {
        int dx = (int)Math.Round(_x - g.X), dy = (int)Math.Round(_y - g.Y); if (!_hidden) Put(dx, dy); _away = false; if (_cells.Count == 0) return null; int vx = GetSystemMetrics(76) + dx, vy = GetSystemMetrics(77) + dy;
        return [.. _cells.Select(c => new RECT { Left = c.Left + vx, Top = c.Top + vy, Right = c.Right + vx, Bottom = c.Bottom + vy })];
    }
    static bool Put(int dx, int dy)
    {
        var (view, _) = Find(); if (view == 0 || !GetWindowRect(GetAncestor(view, 1), out var home) || !GetWindowRect(view, out var now)) return false; bool there = now.Left == home.Left + dx && now.Top == home.Top + dy; if (there && IsWindowVisible(view)) return true;
        return SetWindowPos(view, 0, dx, dy, 0, 0, 0x1 | 0x4 | 0x10 | 0x40 | 0x4000);          // a child window counts from its parent. 0x40: and it is shown again
    }
    /// <summary>Exactly as Explorer had it.</summary>
    public static bool Home() => Put(0, 0);
    public void Dispose() { Disconnect(); if (_window != 0) DestroyWindow(_window); _window = 0; if (!_hidden) Home(); }
    public bool Away => _away;
}
