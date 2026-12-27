using System.Diagnostics;
using System.Runtime.InteropServices;
using JarvisDesktop.Canvas;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Bars;

/// <summary>Everything that moves gets one step for every new picture of the screen. Nothing runs while nothing moves.</summary>
static class Frames
{
    static readonly List<Func<double, bool>> Moving = []; static readonly Stopwatch Clock = Stopwatch.StartNew(); static bool _running;
    /// <summary>True while somebody else already draws picture by picture (the canvas). Then it calls Step for us.</summary>
    public static Func<bool>? Others;
    public static bool Busy => Moving.Count > 0;
    /// <param name="step">Gets the seconds since the last picture, returns false when it has arrived.</param>
    public static void Add(Func<double, bool> step) { if (!Moving.Contains(step)) Moving.Add(step); }
    public static void Step(double dt) { for (int i = Moving.Count - 1; i >= 0; i--) { if (i >= Moving.Count) continue; var m = Moving[i]; if (!m(dt)) Moving.Remove(m); } }
    public static void Forget(Func<double, bool> step) => Moving.Remove(step);
    /// <summary>Runs until everything has arrived. Called from the message loop, never from inside a mouse message.</summary>
    public static void Run()
    {
        if (_running || Moving.Count == 0 || Others?.Invoke() == true) return; _running = true; double last = -1; int quick = 0;
        try
        {
            while (Moving.Count > 0)
            {
                double now = Clock.Elapsed.TotalSeconds, gap = last < 0 ? 1 / 200.0 : now - last; last = now; Step(Math.Min(gap, .05));
                DwmFlush(); quick = Clock.Elapsed.TotalSeconds - now < .001 ? quick + 1 : 0; if (quick > 12) Thread.Sleep(1);
                while (PeekMessage(out var m, 0, 0, 0, 1)) { if (m.Message == 0x12) { PostQuitMessage((int)m.W); return; } TranslateMessage(ref m); DispatchMessage(ref m); }
            }
        }
        finally { _running = false; }
    }
}

/// <summary>
/// A window that is only a drawing with see-through parts: the bar, the dock, a name tag. It never takes the focus, is not in Alt+Tab
/// and stays above normal windows. Where nothing is drawn, the mouse goes through.
/// </summary>
abstract class Sheet : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct Blend { public byte Op, Flags, Alpha, Format; }
    [DllImport("user32.dll")] static extern unsafe bool UpdateLayeredWindow(nint h, nint screen, POINT* at, SIZE* size, nint dc, POINT* from, uint key, Blend* b, uint how);
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
    const string Class = "JarvisDesktop.Sheet"; static readonly WndProc Proc = Dispatch; static readonly Dictionary<nint, Sheet> All = []; static bool _ready;

    /// <summary>For tests: everything is drawn and works, but nobody sees it.</summary>
    public static bool Hidden;
    public readonly nint Hwnd; public Paper? Paper { get; private set; }
    /// <summary>Where it stands when it is completely in view.</summary>
    public RECT Place { get; private set; }
    /// <summary>1 = in view, 0 = pushed out over its edge.</summary>
    public double In { get; private set; } = 0; double _speed; bool _wanted, _inside; readonly Func<double, bool> _step; readonly int _outX, _outY;

    /// <param name="outX">Direction in which it leaves the screen: (0, -1) = over the top edge.</param>
    protected Sheet(int outX, int outY, bool mouse = true)
    {
        (_outX, _outY, _step) = (outX, outY, Step); var inst = GetModuleHandle(0);
        if (!_ready) { var c = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = Proc, Instance = inst, Name = Class, Cursor = LoadCursor(0, 32512) }; RegisterClassEx(ref c); _ready = true; }
        Hwnd = CreateWindowEx(ToolWindow | NoActivate | 0x80000 | 0x8 | (mouse ? 0 : ClickThrough), Class, "", Popup, 0, 0, 1, 1, 0, 0, inst, 0); if (Hwnd == 0) throw new InvalidOperationException("A window of the bar could not be created");
        All[Hwnd] = this; Flag(Hwnd, 3, true); if (Hidden) Flag(Hwnd, 13, true);
    }

    protected abstract void Paint(Paper p);
    /// <summary>Draws it again. The place may be a new one.</summary>
    protected void Show(RECT place)
    {
        if (Paper == null || Paper.Width != place.Width || Paper.Height != place.Height) { Paper?.Dispose(); Paper = new(place.Width, place.Height); }
        Place = place; Paper.Draw(Paint); Give();
    }
    unsafe void Give(bool moved = false)
    {
        if (Paper == null) return; var (x, y) = Now(); var at = new POINT { X = x, Y = y }; var size = new SIZE { W = Paper.Width, H = Paper.Height }; var zero = new POINT(); var b = new Blend { Alpha = Fades ? (byte)Math.Clamp(In * 255, 0, 255) : (byte)255, Format = 1 };
        if (moved) UpdateLayeredWindow(Hwnd, 0, &at, null, 0, null, 0, &b, 2); else UpdateLayeredWindow(Hwnd, 0, &at, &size, Paper.Dc, &zero, 0, &b, 2);
    }
    (int X, int Y) Now() { double away = 1 - In; return (Place.Left + (int)Math.Round(_outX * away * (Fades ? 10 : Place.Width + 4)), Place.Top + (int)Math.Round(_outY * away * (Fades ? 10 : Place.Height + 4 + Margin))); }
    /// <summary>Small things that belong to another one (menu, name tag) do not come over the edge. They fade in, a few pixels away from their place.</summary>
    protected virtual bool Fades => false;
    /// <summary>Distance between it and the edge of the screen, so that it really is gone when it is out.</summary>
    protected virtual int Margin => 0;

    /// <summary>Draws it again with what is true now.</summary>
    public virtual void Refresh() { }
    bool _stale;
    /// <summary>Out of view (behind a game, for example) nothing is drawn. It is made up for when it comes back.</summary>
    protected bool Sleeps() { bool s = Paper != null && !_wanted && In == 0; if (s) _stale = true; return s; }
    public bool Wanted => _wanted;
    /// <summary>How long a movement takes, about, in seconds. 0 = no movement.</summary>
    public static double Response = .16;
    public void Come(bool wanted)
    {
        if (_wanted == wanted) return; _wanted = wanted; if (wanted) { if (_stale) { _stale = false; Refresh(); } ShowWindow(Hwnd, 4); SetWindowPos(Hwnd, -1, 0, 0, 0, 0, 0x13); }
        if (Response <= 0) { In = wanted ? 1 : 0; _speed = 0; Move(); Arrived(); return; }
        Frames.Add(_step); Bars.Wake();
    }
    bool Step(double dt)
    {
        double to = _wanted ? 1 : 0, w = 2 * Math.PI / Response, e = Math.Exp(-w * dt), d = In - to, c = _speed + w * d; In = to + (d + c * dt) * e; _speed = (_speed - w * c * dt) * e;   // the same soft stop as the camera of the canvas
        bool there = Math.Abs(In - to) < .002 && Math.Abs(_speed) < .1; if (there) { In = to; _speed = 0; } Move(); if (there) Arrived(); return !there;
    }
    void Move() { if (Fades) { Give(true); return; } var (x, y) = Now(); SetWindowPos(Hwnd, 0, x, y, 0, 0, 0x1 | 0x4 | 0x10); }
    void Arrived() { if (!_wanted) { ShowWindow(Hwnd, 0); if (_inside) { _inside = false; MouseLeft(); } } }

    protected virtual void MouseAt(int x, int y) { }
    protected virtual void MouseLeft() { }
    /// <param name="button">0 = left, 1 = right, 2 = middle.</param>
    protected virtual void Clicked(int button, int x, int y) { }
    protected virtual void Pressed(bool down) { }
    protected virtual void Wheel(int steps, int x, int y) { }
    protected virtual void Key(int key) { }
    /// <summary>Another window is in front now.</summary>
    protected virtual void Left() { }
    public bool MouseInside => _inside;

    static nint Dispatch(nint h, uint m, nint w, nint l)
    {
        if (!All.TryGetValue(h, out var s)) return DefWindowProc(h, m, w, l); int x = (short)(l & 0xFFFF), y = (short)(l >> 16 & 0xFFFF);
        try
        {
            switch (m)
            {
                case 0x06 when (w & 0xFFFF) == 0: s.Left(); return 0;
                case 0x100: s.Key((int)w); return 0;
                case 0x21: return 3;                                                                    // a click never takes the focus away from the program in use
                case 0x20: SetCursor(LoadCursor(0, 32512)); return 1;
                case 0x200: if (!s._inside) { s._inside = true; var t = new TRACKMOUSEEVENT { Size = 24, Flags = 2, Hwnd = h }; if (!Hidden) TrackMouseEvent(ref t); } s.MouseAt(x, y); return 0;
                case 0x2A3: s._inside = false; s.MouseLeft(); return 0;
                case 0x201: s.Pressed(true); return 0;
                case 0x202: s.Pressed(false); s.Clicked(0, x, y); return 0;
                case 0x205: s.Clicked(1, x, y); return 0;
                case 0x208: s.Clicked(2, x, y); return 0;
                case 0x20A: var p = new POINT { X = x, Y = y }; ScreenToClient(h, ref p); s.Wheel((short)(w >> 16) / 120, p.X, p.Y); return 0;
            }
        }
        catch (Exception e) { Bars.Report("Error: " + e); }
        return DefWindowProc(h, m, w, l);
    }
    [DllImport("user32.dll")] static extern bool ScreenToClient(nint h, ref POINT p);
    public virtual void Dispose() { Frames.Forget(_step); All.Remove(Hwnd); DestroyWindow(Hwnd); Paper?.Dispose(); Paper = null; }
}
