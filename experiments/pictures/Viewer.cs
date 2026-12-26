using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using static JarvisDesktop.Experiments.Pictures.Native;

namespace JarvisDesktop.Experiments.Pictures;

/// <summary>
/// The window that shows the live pictures. Its background is pink on purpose:
/// where the capture is pink, Windows drew no picture at all.
/// It never takes the keyboard and does not appear in Alt+Tab.
/// </summary>
sealed class Viewer : IDisposable
{
    static readonly WndProc Proc = (h, m, w, l) => m == WmMouseActivate ? 3 /* do not activate */ : DefWindowProc(h, m, w, l);
    static bool _registered;

    public readonly nint Hwnd;
    readonly int _x, _y, _w, _h;
    readonly List<nint> _thumbs = [];
    readonly nint _dc, _bitmap, _bits, _old;

    public Viewer(int x, int y, int w, int h, bool black = false)
    {
        (_x, _y, _w, _h) = (x, y, w, h);
        Register();
        Hwnd = CreateWindowEx(ExTopmost | ExToolWindow | ExNoActivate, black ? "JDT-ViewerBlack" : "JDT-Viewer", "JDT viewer", WsPopup, x, y, w, h, 0, 0, GetModuleHandle(0), 0);
        SetWindowPos(Hwnd, HwndTopmost, x, y, w, h, SwpNoActivate | SwpShowWindow);
        var screen = GetDC(0);
        _dc = CreateCompatibleDC(screen);
        var header = new BITMAPINFOHEADER { Size = 40, Width = w, Height = -h, Planes = 1, BitCount = 32 };
        _bitmap = CreateDIBSection(_dc, ref header, 0, out _bits, 0, 0);
        _old = SelectObject(_dc, _bitmap);
        ReleaseDC(0, screen);
    }

    public static void Register()
    {
        if (_registered) return;
        var cls = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = Proc, Instance = GetModuleHandle(0), ClassName = "JDT-Viewer", Background = CreateSolidBrush(0xFF00FF) };
        RegisterClassEx(ref cls);
        var cover = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = Proc, Instance = GetModuleHandle(0), ClassName = "JDT-Cover", Background = CreateSolidBrush(0x50483C) };
        RegisterClassEx(ref cover);
        var dark = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = Proc, Instance = GetModuleHandle(0), ClassName = "JDT-ViewerBlack", Background = CreateSolidBrush(0) };
        RegisterClassEx(ref dark);
        _registered = true;
    }

    public static nint Cover(bool toolWindow, uint extra = 0) =>
        CreateWindowEx(ExNoActivate | (toolWindow ? ExToolWindow : 0) | extra, "JDT-Cover", "JDT cover", toolWindow ? WsPopup : WsOverlappedWindow, 0, 0, 10, 10, 0, 0, GetModuleHandle(0), 0);

    /// <summary>Adds a live picture of a window. Returns Windows' answer (0 = fine).</summary>
    public int Add(nint source, RECT place, out nint thumb)
    {
        int hr = DwmRegisterThumbnail(Hwnd, source, out thumb);
        if (hr != 0) return hr;
        _thumbs.Add(thumb);
        return Move(thumb, place);
    }

    public static int Move(nint thumb, RECT place, byte opacity = 255)
    {
        var p = new ThumbnailProperties { Flags = TnpDestination | TnpVisible | TnpOpacity, Destination = place, Visible = 1, Opacity = opacity };
        return DwmUpdateThumbnailProperties(thumb, ref p);
    }

    public void Clear() { foreach (var t in _thumbs) DwmUnregisterThumbnail(t); _thumbs.Clear(); }

    /// <summary>Copies only this window's own area from the screen and returns a fingerprint of the picture.</summary>
    public unsafe ulong Capture()
    {
        var screen = GetDC(0);
        BitBlt(_dc, 0, 0, _w, _h, screen, _x, _y, 0x00CC0020);
        ReleaseDC(0, screen);
        ulong hash = 14695981039346656037;
        var p = (uint*)_bits;
        for (int i = 0; i < _w * _h; i += 3) hash = (hash ^ (p[i] & 0xFFFFFF)) * 1099511628211;
        return hash;
    }

    /// <summary>"empty" = no picture (pink background), "black" = a black picture, "picture" = something real.</summary>
    public unsafe string Look(RECT area)
    {
        var p = (uint*)_bits;
        long pink = 0, dark = 0, all = 0;
        for (int y = area.Top; y < area.Bottom; y += 2)
            for (int x = area.Left; x < area.Right; x += 2)
            {
                uint c = p[y * _w + x] & 0xFFFFFF; all++;
                if (c == 0xFF00FF) pink++;
                if ((c >> 16) < 12 && ((c >> 8) & 255) < 12 && (c & 255) < 12) dark++;
            }
        return pink > all * 0.95 ? "empty" : dark > all * 0.95 ? "black" : "picture";
    }

    /// <summary>The most frequent color that is not white, black or grey: in the test pattern that is the blue.</summary>
    public unsafe string CommonColor()
    {
        var count = new Dictionary<uint, int>(); var p = (uint*)_bits;
        for (int i = 0; i < _w * _h; i += 7)
        {
            uint c = p[i] & 0xFFFFFF; int r = (int)(c >> 16), g = (int)(c >> 8 & 255), b = (int)(c & 255);
            if (Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) > 40) count[c] = count.GetValueOrDefault(c) + 1;
        }
        return count.Count == 0 ? "none" : count.MaxBy(k => k.Value).Key.ToString("X6");
    }

    public Bitmap Picture()
    {
        using var raw = new Bitmap(_w, _h, _w * 4, PixelFormat.Format32bppRgb, _bits);
        return new Bitmap(raw);   // a real copy: the shared memory is overwritten by the next capture
    }

    public void Dispose()
    {
        Clear();
        SelectObject(_dc, _old); DeleteObject(_bitmap); DeleteDC(_dc);
        DestroyWindow(Hwnd);
    }
}
