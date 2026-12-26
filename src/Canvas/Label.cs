using System.Runtime.InteropServices;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Canvas;

/// <summary>The small name tag under a window picture. The mouse goes through it.</summary>
sealed class Label : IDisposable
{
    const string Class = "JarvisDesktop.CanvasLabel"; const uint Flags = 0x20 | 0x4 | 0x800 | 0x8000;   // one line, vertically centered, no "&" marks, cut with "..."
    static readonly WndProc Proc = Handle; static Label? _shown; static bool _ready;
    readonly nint _hwnd, _font; readonly double _scale; string _text = "";

    public Label(nint owner, double scale)
    {
        _scale = scale; var inst = GetModuleHandle(0);
        if (!_ready) { var c = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = Proc, Instance = inst, Name = Class, Background = CreateSolidBrush(0x22201D) }; RegisterClassEx(ref c); _ready = true; }
        _hwnd = CreateWindowEx(ToolWindow | NoActivate | ClickThrough, Class, "", Popup, 0, 0, 10, 10, owner, 0, inst, 0);
        _font = CreateFont((int)Math.Round(-13.5 * scale), 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI Variable Text"); int round = 3; DwmSetWindowAttribute(_hwnd, 33, ref round, 4);
    }

    /// <summary>Shows the text centered at x, with its top at y, inside the screen.</summary>
    public void Show(string text, int x, int y, RECT screen)
    {
        if (text.Length > 90) text = text[..88] + "...";
        var dc = GetDC(_hwnd); var old = SelectObject(dc, _font); var r = new RECT(); DrawText(dc, text, -1, ref r, 0x400 | 0x20 | 0x800); SelectObject(dc, old); ReleaseDC(_hwnd, dc);
        int w = Math.Min(r.Width + (int)(24 * _scale), screen.Width - 20), h = (int)(30 * _scale);
        _text = text; _shown = this; InvalidateRect(_hwnd, 0, true);
        SetWindowPos(_hwnd, 0, Math.Clamp(x - w / 2, screen.Left + 8, screen.Right - w - 8), Math.Min(y, screen.Bottom - h - 8), w, h, 0x10 | 0x40);
    }
    public void Hide() => ShowWindow(_hwnd, 0);

    static nint Handle(nint h, uint m, nint w, nint l)
    {
        if (m != 15 || _shown is not { } me || me._hwnd != h) return DefWindowProc(h, m, w, l);
        var dc = BeginPaint(h, out var p); var old = SelectObject(dc, me._font); SetBkMode(dc, 1); SetTextColor(dc, 0xF1F4F2);
        int pad = (int)(12 * me._scale); DwmGetWindowRect(h, 9, out var size, 16); var r = new RECT { Left = pad, Right = size.Width - pad, Bottom = size.Height }; DrawText(dc, me._text, -1, ref r, Flags | 1);
        SelectObject(dc, old); EndPaint(h, ref p); return 0;
    }
    public void Dispose() { if (_shown == this) _shown = null; DestroyWindow(_hwnd); DeleteObject(_font); }
}
