using System.Runtime.InteropServices;
using JarvisDesktop.Canvas;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Bars;

/// <summary>One screen, and what of ours stands on it.</summary>
sealed class Stage
{
    public nint Monitor; public RECT Screen, Work; public bool Main; public Bar? Bar; public Dock? Dock; public Space? Top, Side, Foot;
    /// <summary>The lines at the edges that notice the mouse while bar or dock are away, and whether the mouse has called them back.</summary>
    public Edge? Above, Below; public bool BarCalled, DockCalled;
    /// <summary>One unit of the design in pixels: the look was measured on a screen that is 1920 wide.</summary>
    public double Unit = 1;
    /// <summary>A game, a video or a presentation covers this whole screen.</summary>
    public bool Full;
    public void Clear() { Bar?.Dispose(); Dock?.Dispose(); Above?.Dispose(); Below?.Dispose(); Top?.Dispose(); Side?.Dispose(); Foot?.Dispose(); (Bar, Dock, Above, Below, Top, Side, Foot, BarCalled, DockCalled) = (null, null, null, null, null, null, null, false, false); }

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
    readonly nint _hwnd; readonly RECT _screen; readonly uint _edge; readonly int _size; readonly Action _look; RECT _place; public RECT Place => _place; bool _busy; string _said = "";

    /// <param name="edge">0 = left, 1 = top, 3 = bottom.</param>
    public Space(RECT screen, uint edge, int size, Action look)
    {
        (_screen, _edge, _size, _look) = (screen, edge, size, look); var inst = GetModuleHandle(0); if (!_ready) { var c = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = Proc, Instance = inst, Name = Class }; Log.Ok(RegisterClassEx(ref c) != 0, "Bar: register strip window class"); _ready = true; }
        _hwnd = CreateWindowEx(ToolWindow | NoActivate, Class, "", Popup, 0, 0, 0, 0, 0, 0, inst, 0); Log.Ok(_hwnd != 0, $"Bar: create strip window screen {screen.Left},{screen.Top} {screen.Width}x{screen.Height}"); if (_hwnd == 0) return; Open[_hwnd] = this; var d = Data(); d.Message = Told; if (SHAppBarMessage(0, ref d) == 0) { Bars.Report("Windows gave no strip for the bar"); return; } Take();
    }
    AppBar Data() => new() { Size = Marshal.SizeOf<AppBar>(), Hwnd = _hwnd, Edge = _edge };
    void Take()
    {
        if (_busy) return; _busy = true;
        try
        {
            var d = Data(); d.Place = _screen; Cut(ref d.Place); var wanted = d.Place; var queried = SHAppBarMessage(2, ref d) != 0; string said = $"Bar: strip wanted {wanted.Left},{wanted.Top} {wanted.Width}x{wanted.Height}, Windows gave {d.Place.Left},{d.Place.Top} {d.Place.Width}x{d.Place.Height}, query {(queried ? "ok" : "failed")}"; if (said != _said) Log.Write(_said = said);
            Cut(ref d.Place); if (d.Place.Equals(_place)) return; bool set = SHAppBarMessage(3, ref d) != 0; _place = d.Place; Log.Write($"Bar: strip set {d.Place.Left},{d.Place.Top} {d.Place.Width}x{d.Place.Height}, result {(set ? "ok" : "failed")}");
        }
        finally { _busy = false; }
        void Cut(ref RECT r) { if (_edge == 1) r.Bottom = r.Top + _size; else if (_edge == 3) r.Top = r.Bottom - _size; else r.Right = r.Left + _size; }
    }
    static nint Dispatch(nint h, uint m, nint w, nint l) { if (m == Told && Open.TryGetValue(h, out var s)) { if (w == 1) s.Take(); else if (w == 2) s._look(); return 0; } return DefWindowProc(h, m, w, l); }
    public void Dispose() { if (_hwnd == 0) return; var d = Data(); bool removed = SHAppBarMessage(1, ref d) != 0; var screen = _screen; var info = new MONITORINFOEX { Size = 104 }; bool gotWork = GetMonitorInfo(MonitorFromRect(ref screen, 2), ref info); Log.Write($"Bar: strip removed screen {_screen.Left},{_screen.Top} {_screen.Width}x{_screen.Height}, result {(removed ? "ok" : "failed")}, work area {(gotWork ? $"{info.Work.Left},{info.Work.Top} {info.Work.Width}x{info.Work.Height}" : "unavailable")}"); Open.Remove(_hwnd); Log.Ok(DestroyWindow(_hwnd), "Bar: destroy strip window"); }
}
