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
    /// <summary>All icons close together in one small picture, in rows of Across. Cells = where each one belongs on the layer.</summary>
    public sealed record Shot(int[] Pixels, int W, int H, int Across, List<RECT> Cells) { public int Width => Across * W; public int Height => (Cells.Count + Across - 1) / Across * H; }
    readonly bool _hidden; nint _window; readonly List<nint> _thumbs = []; Shot? _shot; List<RECT> _cells = []; double _x, _y; bool _away;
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
        int w = own.Max(c => c.Width), h = own.Max(c => c.Height) + 6, left = Math.Max(0, own.Min(c => c.Left)), top = Math.Max(0, own.Min(c => c.Top)), all = Math.Min(at.Width, own.Max(c => c.Right)) - left, tall = Math.Min(at.Height, own.Max(c => c.Bottom) + 6) - top; if (all < 8 || tall < 8 || w > 600 || h > 600) return null;
        var head = new byte[40]; BitConverter.TryWriteBytes(head.AsSpan(0), 40); BitConverter.TryWriteBytes(head.AsSpan(4), all); BitConverter.TryWriteBytes(head.AsSpan(8), -tall); head[12] = 1; head[14] = 32; nint dc = CreateCompatibleDC(0), map = CreateDIBSection(dc, head, 0, out nint bits, 0, 0), old = SelectObject(dc, map);
        try
        {
            if (map == 0) return null; SetViewportOrgEx(dc, -left, -top, 0); if (!PrintWindow(list, dc, 0)) return null; var s = new Shot(new int[0], w, h, (int)Math.Ceiling(Math.Sqrt(own.Count)), own); var px = new int[s.Width * s.Height];
            for (int n = 0; n < own.Count; n++) for (int y = 0; y < h; y++) { int row = own[n].Top - top + y, from = Math.Max(0, own[n].Left - left), skip = from - (own[n].Left - left), count = Math.Min(w - skip, all - from); if (row >= 0 && row < tall && count > 0) Marshal.Copy(bits + (row * all + from) * 4, px, (n / s.Across * h + y) * s.Width + n % s.Across * w + skip, count); }
            return Array.Exists(px, c => c == 0 || (uint)c >> 24 is > 0 and < 255) ? s with { Pixels = px } : null;                                // without any transparency it would cover the wallpaper
        }
        finally { SelectObject(dc, old); DeleteObject(map); DeleteDC(dc); }
    }
    public void Use(Shot? s)
    {
        if (_thumbs.Count > 0) return; if (_window != 0) { DestroyWindow(_window); _window = 0; } if (s == null) { _cells = []; return; } _shot = s with { Pixels = [] }; _cells = s.Cells; const int e = Plates.Edge; int w = s.Width, h = s.Height;
        _window = Paint(PictureWindow(Plates.SoftClass(), w + 2 * e, h + 2 * e), w + 2 * e, h + 2 * e, bits => { for (int y = 0; y < h; y++) Marshal.Copy(s.Pixels, y * w, bits + ((y + e) * (w + 2 * e) + e) * 4, w); });
    }

    /// <summary>The picture takes the place of the real icons, below all windows.</summary>
    public bool Connect(nint cover)
    {
        if (_window == 0 || _thumbs.Count > 0) return false; foreach (var _ in _cells) { if (DwmRegisterThumbnail(cover, _window, out nint t) != 0) { Disconnect(); return false; } _thumbs.Add(t); } if (!_hidden && Find().View is not 0 and var v) { _away = true; ShowWindowAsync(v, 0); } return true;
    }
    public void Disconnect() { foreach (nint t in _thumbs) DwmUnregisterThumbnail(t); _thumbs.Clear(); }
    public void Draw(Camera c, Ground g)
    {
        if (_shot is not { } s) return; double vx = GetSystemMetrics(76) - g.Area.Left + _x, vy = GetSystemMetrics(77) - g.Area.Top + _y, z = c.Zoom; const int e = Plates.Edge;
        for (int n = 0; n < _thumbs.Count; n++)
        {
            var (x, y) = c.ToScreen(vx + _cells[n].Left, vy + _cells[n].Top); int l = (int)Math.Round(x), t = (int)Math.Round(y), sx = e + n % s.Across * s.W, sy = e + n / s.Across * s.H, w = (int)Math.Round(s.W * z), h = (int)Math.Round(s.H * z);
            var p = new ThumbnailProperties { Flags = 1 | 2 | 4 | 8, Opacity = 255, Visible = l + w > 0 && t + h > 0 && l < g.Area.Width && t < g.Area.Height ? 1 : 0, Source = new() { Left = sx, Top = sy, Right = sx + s.W, Bottom = sy + s.H }, Destination = new() { Left = l, Top = t, Right = l + w, Bottom = t + h } }; DwmUpdateThumbnailProperties(_thumbs[n], ref p);
        }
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
