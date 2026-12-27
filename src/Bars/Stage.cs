using System.Runtime.InteropServices;
using JarvisDesktop.Canvas;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Bars;

/// <summary>One screen, and what of ours stands on it.</summary>
sealed class Stage
{
    public nint Monitor; public RECT Screen, Work; public bool Main; public Bar? Bar; public Space? Top, Side;
    /// <summary>One unit of the design in pixels: the look was measured on a screen that is 1920 wide.</summary>
    public double Unit = 1;
    /// <summary>A game, a video or a presentation covers this whole screen.</summary>
    public bool Full;
    public void Clear() { Bar?.Dispose(); Top?.Dispose(); Side?.Dispose(); (Bar, Top, Side) = (null, null, null); }

    public static List<Stage> All()
    {
        var list = new List<Stage>(); EnumDisplayMonitors(0, 0, (m, _, _, _) =>
        {
            var i = new MONITORINFOEX { Size = 104 }; if (GetMonitorInfo(m, ref i)) list.Add(new() { Monitor = m, Screen = i.Monitor, Work = i.Work, Main = (i.Flags & 1) != 0, Unit = Math.Clamp(Math.Min(i.Monitor.Width / 1920.0, i.Monitor.Height / 1080.0), .75, 4) }); return true;
        }, 0);
        return [.. list.OrderByDescending(s => s.Main)];
    }
}

/// <summary>
/// A strip at the edge of a screen that belongs to our bar: maximized windows end next to it. This is the official way, the same that
/// the Windows taskbar uses. The strip belongs to a window of ours, so Windows takes it back when the app is gone.
/// </summary>
sealed class Space : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct AppBar { public int Size; public nint Hwnd; public uint Message, Edge; public RECT Place; public nint Value; }
    [DllImport("shell32.dll")] static extern nint SHAppBarMessage(uint what, ref AppBar d);
    const string Class = "JarvisDesktop.Space"; const uint Told = 0x8010; static readonly WndProc Proc = Dispatch; static readonly Dictionary<nint, Space> Open = []; static bool _ready;
    readonly nint _hwnd; readonly RECT _screen; readonly uint _edge; readonly int _size; readonly Action _look; RECT _place; bool _busy;

    /// <param name="edge">0 = left, 1 = top.</param>
    public Space(RECT screen, uint edge, int size, Action look)
    {
        (_screen, _edge, _size, _look) = (screen, edge, size, look); var inst = GetModuleHandle(0); if (!_ready) { var c = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = Proc, Instance = inst, Name = Class }; RegisterClassEx(ref c); _ready = true; }
        _hwnd = CreateWindowEx(ToolWindow | NoActivate, Class, "", Popup, 0, 0, 0, 0, 0, 0, inst, 0); if (_hwnd == 0) return; Open[_hwnd] = this; var d = Data(); d.Message = Told; if (SHAppBarMessage(0, ref d) == 0) { Bars.Report("Windows gave no strip for the bar"); return; } Take();
    }
    AppBar Data() => new() { Size = Marshal.SizeOf<AppBar>(), Hwnd = _hwnd, Edge = _edge };
    void Take()
    {
        if (_busy) return; _busy = true;
        try
        {
            var d = Data(); d.Place = _screen; if (_edge == 1) d.Place.Bottom = d.Place.Top + _size; else d.Place.Right = d.Place.Left + _size; SHAppBarMessage(2, ref d);
            if (_edge == 1) d.Place.Bottom = d.Place.Top + _size; else d.Place.Right = d.Place.Left + _size; if (d.Place.Equals(_place)) return; SHAppBarMessage(3, ref d); _place = d.Place;
        }
        finally { _busy = false; }
    }
    static nint Dispatch(nint h, uint m, nint w, nint l) { if (m == Told && Open.TryGetValue(h, out var s)) { if (w == 1) s.Take(); else if (w == 2) s._look(); return 0; } return DefWindowProc(h, m, w, l); }
    public void Dispose() { if (_hwnd == 0) return; var d = Data(); SHAppBarMessage(1, ref d); Open.Remove(_hwnd); DestroyWindow(_hwnd); }
}
