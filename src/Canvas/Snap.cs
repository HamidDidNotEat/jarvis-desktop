using System.Runtime.InteropServices;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Canvas;

/// <summary>
/// A picture of any part of the screens, also across two of them (the tool of Windows stops at the edge of a screen). The screens stand still and
/// get darker, the mouse pulls a frame, and what is in it goes to the clipboard. It only exists while the frame is pulled.
/// </summary>
public sealed class Snap : IDisposable
{
    [DllImport("gdi32.dll")] static extern bool BitBlt(nint d, int x, int y, int w, int h, nint s, int sx, int sy, uint how); [DllImport("msimg32.dll")] static extern bool AlphaBlend(nint d, int x, int y, int w, int h, nint s, int sx, int sy, int sw, int sh, uint how); [DllImport("user32.dll")] static extern bool UpdateWindow(nint h); [DllImport("user32.dll", EntryPoint = "InvalidateRect")] static extern bool Again(nint h, ref RECT r, bool erase);
    [DllImport("user32.dll")] static extern bool OpenClipboard(nint h); [DllImport("user32.dll")] static extern bool CloseClipboard(); [DllImport("user32.dll")] static extern bool EmptyClipboard(); [DllImport("user32.dll")] static extern nint SetClipboardData(uint kind, nint memory); [DllImport("kernel32.dll")] static extern nint GlobalAlloc(uint how, nuint size); [DllImport("kernel32.dll")] static extern nint GlobalLock(nint m); [DllImport("kernel32.dll")] static extern bool GlobalUnlock(nint m); [DllImport("kernel32.dll")] static extern nint GlobalFree(nint m);
    const string Class = "JarvisDesktop.Snap", Hint = "Pull a frame over what you want, also across two screens.   Click: this screen.   Enter: all screens.   Esc: nothing."; static readonly WndProc Proc = Dispatch; static Snap? _one; static bool _ready;
    readonly nint _hwnd, _bright, _brightMap, _dark, _darkMap, _bits, _frame, _before; readonly int _x, _y, _w, _h; readonly Action<int, int> _done; readonly bool _hidden; POINT? _from; RECT _now; bool _gone;

    /// <param name="done">Called with the width and height of the picture in the clipboard, 0 = nothing was taken.</param>
    public static void Begin(uint accentBgr, Action<int, int> done, bool hidden = false) { if (_one == null) _one = new(accentBgr, done, hidden); else _one.End(default); }
    Snap(uint accent, Action<int, int> done, bool hidden)
    {
        (_done, _hidden, _before) = (done, hidden, GetForegroundWindow()); (_x, _y, _w, _h) = (GetSystemMetrics(76), GetSystemMetrics(77), GetSystemMetrics(78), GetSystemMetrics(79)); nint screen = GetDC(0); (_bright, _brightMap, _bits) = Copy(); (_dark, _darkMap, nint dark) = Copy(); BitBlt(_bright, 0, 0, _w, _h, screen, _x, _y, 0x40CC0020); BitBlt(_dark, 0, 0, _w, _h, _bright, 0, 0, 0xCC0020); ReleaseDC(0, screen); _ = dark;
        nint one = CreateCompatibleDC(0), dot = CreateDIBSection(one, Head(1, 1), 0, out _, 0, 0), old = SelectObject(one, dot); AlphaBlend(_dark, 0, 0, _w, _h, one, 0, 0, 1, 1, 110 << 16); SelectObject(one, old); DeleteObject(dot); DeleteDC(one); Hints(); _frame = CreateSolidBrush(accent);
        if (!_ready) { var c = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = Proc, Instance = GetModuleHandle(0), Name = Class, Cursor = LoadCursor(0, 32515) }; RegisterClassEx(ref c); _ready = true; }
        _hwnd = NoGame(CreateWindowEx(ToolWindow | OnTop, Class, "", Popup, _x, _y, _w, _h, 0, 0, GetModuleHandle(0), 0)); Flag(_hwnd, 3, true); if (hidden) Flag(_hwnd, 13, true); _one = this; ShowWindow(_hwnd, hidden ? 4 : 5); if (!hidden) SetForegroundWindow(_hwnd); UpdateWindow(_hwnd); Log.Write($"Snap: begins, {_w}x{_h}");
    }
    static byte[] Head(int w, int h) { var b = new byte[40]; BitConverter.TryWriteBytes(b.AsSpan(0), 40); BitConverter.TryWriteBytes(b.AsSpan(4), w); BitConverter.TryWriteBytes(b.AsSpan(8), -h); b[12] = 1; b[14] = 32; return b; }
    (nint Dc, nint Map, nint Bits) Copy() { nint dc = CreateCompatibleDC(0), map = CreateDIBSection(dc, Head(_w, _h), 0, out nint bits, 0, 0); SelectObject(dc, map); return (dc, map, bits); }
    void Hints()
    {
        SetBkMode(_dark, 1); SetTextColor(_dark, 0xFFFFFF); EnumDisplayMonitors(0, 0, (m, _, _, _) =>
        {
            var i = new MONITORINFOEX { Size = 104 }; if (!GetMonitorInfo(m, ref i)) return true; GetDpiForMonitor(m, 0, out uint dpi, out _); int size = (int)(18 * dpi / 96); nint font = CreateFont(-size, 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI"), old = SelectObject(_dark, font); var r = new RECT { Left = i.Monitor.Left - _x, Top = i.Monitor.Top - _y + 3 * size, Right = i.Monitor.Right - _x, Bottom = i.Monitor.Top - _y + 6 * size }; DrawText(_dark, Hint, -1, ref r, 1); SelectObject(_dark, old); DeleteObject(font); return true;
        }, 0);
    }

    static nint Dispatch(nint h, uint m, nint w, nint l) { if (_one is { _gone: false } s && (s._hwnd == h || s._hwnd == 0)) try { if (s.Handle(h, m, w, l)) return 0; } catch (Exception e) { Log.Error("Snap", e); s.End(default); } return DefWindowProc(h, m, w, l); }
    bool Handle(nint h, uint m, nint w, nint l)
    {
        var p = new POINT { X = (short)(l & 0xFFFF), Y = (short)(l >> 16 & 0xFFFF) }; switch (m)
        {
            case 0x0F: nint dc = BeginPaint(h, out var ps); var r = ps.Paint; BitBlt(dc, r.Left, r.Top, r.Width, r.Height, _dark, r.Left, r.Top, 0xCC0020); if (_now.Width > 0 && _now.Height > 0) { var f = Wider(_now, 2); FillRect(dc, ref f, _frame); BitBlt(dc, _now.Left, _now.Top, _now.Width, _now.Height, _bright, _now.Left, _now.Top, 0xCC0020); } EndPaint(h, ref ps); return true;
            case 0x14: return true;
            case 0x201: _from = p; if (!_hidden) SetCapture(h); return true;
            case 0x200: if (_from is { } a) { var old = Wider(_now, 3); _now = new() { Left = Math.Max(0, Math.Min(a.X, p.X)), Top = Math.Max(0, Math.Min(a.Y, p.Y)), Right = Math.Min(_w, Math.Max(a.X, p.X)), Bottom = Math.Min(_h, Math.Max(a.Y, p.Y)) }; var now = Wider(_now, 3); Again(h, ref old, false); Again(h, ref now, false); } return true;
            case 0x202: if (_from == null) return true; if (!_hidden) ReleaseCapture(); if (_now is { Width: > 4, Height: > 4 }) { End(_now); return true; } var at = new POINT { X = p.X + _x, Y = p.Y + _y }; var i = new MONITORINFOEX { Size = 104 }; GetMonitorInfo(MonitorFromPoint(at, 2), ref i); End(new() { Left = i.Monitor.Left - _x, Top = i.Monitor.Top - _y, Right = i.Monitor.Right - _x, Bottom = i.Monitor.Bottom - _y }); return true;
            case 0x205: End(default); return true;
            case 0x100: if (w == 0x1B) End(default); else if (w == 0x0D) End(new() { Right = _w, Bottom = _h }); return true;
            case 0x06 when (w & 0xFFFF) == 0: End(default); return true;
        }
        return false;
    }
    static RECT Wider(RECT r, int by) => new() { Left = r.Left - by, Top = r.Top - by, Right = r.Right + by, Bottom = r.Bottom + by };
    /// <summary>The picture goes to the clipboard, and everything of this is gone.</summary>
    void End(RECT r)
    {
        if (_gone) return; _gone = true; _one = null; int w = r.Width, h = r.Height; DestroyWindow(_hwnd); if (w > 0 && h > 0 && !_hidden && !Give(r)) (w, h) = (0, 0); foreach (var (dc, map) in new[] { (_bright, _brightMap), (_dark, _darkMap) }) { DeleteDC(dc); DeleteObject(map); } DeleteObject(_frame); if (!_hidden && IsWindow(_before)) SetForegroundWindow(_before); Log.Write($"Snap: {(w > 0 ? $"{w}x{h} in the clipboard" : "nothing taken")}"); _done(w, h);
    }
    bool Give(RECT r)
    {
        int w = r.Width, h = r.Height; nint m = GlobalAlloc(2, (nuint)(40 + (long)w * h * 4)); if (m == 0) return false; nint p = GlobalLock(m); var head = Head(w, -h); Marshal.Copy(head, 0, p, 40); var line = new int[w];
        for (int y = 0; y < h; y++) { Marshal.Copy(_bits + ((r.Top + y) * _w + r.Left) * 4, line, 0, w); for (int x = 0; x < w; x++) line[x] |= unchecked((int)0xFF000000); Marshal.Copy(line, 0, p + 40 + (h - 1 - y) * w * 4, w); } GlobalUnlock(m);      // the lowest line first: that is what every program understands
        for (int i = 0; i < 10; i++) { if (OpenClipboard(0)) { EmptyClipboard(); bool ok = SetClipboardData(8, m) != 0; CloseClipboard(); if (!ok) GlobalFree(m); return ok; } Thread.Sleep(30); } GlobalFree(m); Log.Warn("Snap: another program holds the clipboard"); return false;
    }
    /// <summary>For tests.</summary>
    internal static nint Window => _one?._hwnd ?? 0;
    public void Dispose() => End(default);
}
