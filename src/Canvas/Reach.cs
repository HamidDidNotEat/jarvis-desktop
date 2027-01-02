using System.Diagnostics;
using System.Runtime.InteropServices;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Canvas;

/// <summary>
/// Working in a window while it is shown small. The real window stands below the cover, unseen, and always so that the point under the mouse is
/// the same one in the picture and in the real window. The cover lets the mouse through. So every click, every turn of the wheel and every key
/// goes to the real program, and nothing has to be imitated. A mouse hook moves the window along, just before Windows passes on the mouse. It
/// lives on a thread of its own, so that the mouse never waits for us, and only while one looks from further away.
/// </summary>
sealed unsafe class Reach : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct Mouse { public int X, Y; public uint Data, Flags, Time; public nint Extra; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint Type, Free; public int X, Y, Data; public uint Flags, Time; public nint Extra; }
    delegate nint HookProc(int code, nint w, nint l); delegate bool Each(nint h, nint l);
    [DllImport("user32.dll", SetLastError = true)] static extern nint SetWindowsHookEx(int what, HookProc p, nint module, uint thread); [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(nint hook); [DllImport("user32.dll")] static extern nint CallNextHookEx(nint hook, int code, nint w, nint l);
    [DllImport("user32.dll")] static extern int GetMessage(out MSG m, nint h, uint a, uint b); [DllImport("user32.dll")] static extern bool PostThreadMessage(uint thread, uint m, nint w, nint l); [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId(); [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint thread, Each e, nint l);
    [DllImport("user32.dll")] static extern nint WindowFromPoint(POINT p); [DllImport("user32.dll")] static extern nint ChildWindowFromPointEx(nint h, POINT p, uint how); [DllImport("user32.dll")] static extern nint SendMessageTimeout(nint h, uint m, nint w, nint l, uint how, uint ms, out nint answer); [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT* all, int size);

    /// <summary>Notes to the view: the mouse has left the picture; the mouse is over the upper edge now; a press there was held back until it is clear whether it takes the window or a button.</summary>
    public const uint Left = 0x8011, Above = 0x8012, Pressed = 0x8013; const nint Mark = 0x4A44; const uint Stop = 0x12;

    /// <summary>The window under the mouse, and how its picture lies on the screen.</summary>
    sealed class Grip
    {
        public required nint Window; public required uint Thread, Process; public double Zoom, X, Y; public RECT Shown; public RECT[] Higher = []; public int OffX, OffY, AtX = int.MinValue, AtY, Head; public (nint Window, int X, int Y)[] Owned = []; public readonly HashSet<nint> Known = [];
        public volatile bool Down, Clicked, Late, Asked; public int LateX, LateY, SureX, SureY; public long At, Looked; public bool Menu;
    }
    readonly nint _watch; readonly bool _hidden; readonly Thread _thread; readonly HookProc _proc; readonly uint _own = (uint)Environment.ProcessId; uint _id; nint _hook; volatile Grip? _grip; Cover? _cover; Item? _item; nint _last; long _lastAt;

    public Reach(nint watch, bool hidden)
    {
        (_watch, _hidden, _proc) = (watch, hidden, Hook); using var ready = new ManualResetEventSlim(); _thread = new(() =>
        {
            _id = GetCurrentThreadId(); _ = PeekMessage(out _, 0, 0, 0, 0); if (!_hidden) { _hook = SetWindowsHookEx(14, _proc, GetModuleHandle(0), 0); if (_hook == 0) Log.Warn("View: no mouse hook, error " + Marshal.GetLastWin32Error() + ": windows cannot be used from further away"); } ready.Set();
            while (GetMessage(out var m, 0, 0, 0) > 0) if (m.Message == 0x113) { KillTimer(0, (nuint)m.W); if (_grip is { Late: true } g) { g.Late = false; if (!Popup(g)) Stand(g, g.LateX, g.LateY); } } else if (m.Message == Test) { var t = new Mouse { X = (int)m.L, Y = (int)(m.L >> 32) }; _held = Hook(0, m.W, (nint)(&t)) == 1; _played.Set(); } if (_hook != 0) UnhookWindowsHookEx(_hook);
        }) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "Mouse" }; _thread.Start(); ready.Wait(1000);
    }
    public bool Active => _grip != null; public Spot? Spot => _grip != null ? _item?.Spot : null;
    /// <summary>A button is held: the program may be in the middle of something.</summary>
    public bool Busy => _grip is { Down: true };
    /// <summary>This window has come to the front because somebody works in it, not because somebody wants to go there.</summary>
    public bool Holds(nint window) => _grip?.Window == window || _last == window && Environment.TickCount64 - _lastAt < 1500;

    // ---- on the thread of the view

    /// <summary>The mouse has come over this picture. False: here the window is not to be used but to be taken (its title bar, its edge), or it does not answer.</summary>
    public bool Take(Cover c, Item i, int x, int y)
    {
        Free(); if (_hook == 0 && !_hidden) return false; var s = i.Spot; nint h = s.Key.Handle; if (!GetWindowRect(h, out var all) || DwmGetWindowRect(h, 9, out var seen, 16) != 0 || i.Window.Place.Width != seen.Width || i.Window.Place.Height != seen.Height) return false;
        var (sx, sy) = c.Camera.ToScreen(i.Place.X + i.OffX, i.Place.Y + i.OffY); RECT On(RECT r) => new() { Left = r.Left + c.Area.Left, Top = r.Top + c.Area.Top, Right = r.Right + c.Area.Left, Bottom = r.Bottom + c.Area.Top };
        uint thread = GetWindowThreadProcessId(h, out uint process); var g = new Grip { Window = h, Thread = thread, Process = process, Zoom = c.Camera.Zoom, X = c.Area.Left + Math.Round(sx), Y = c.Area.Top + Math.Round(sy), Shown = On(i.Shown), Higher = [.. c.Items.SkipWhile(o => o != i).Skip(1).Where(o => o.Shown.Width > 0).Select(o => On(o.Shown))], OffX = all.Left - seen.Left, OffY = all.Top - seen.Top, Head = (int)(64 * c.Scale), Owned = [.. i.Window.Owned.Select(o => (o.Handle, o.Place.Left - i.Window.Place.Left, o.Place.Top - i.Window.Place.Top))] };
        EnumThreadWindows(g.Thread, (w, _) => { g.Known.Add(w); return true; }, 0); foreach (nint w in Higher(h)) g.Known.Add(w); g.Owned = [.. g.Owned.Where(o => GetWindowRect(o.Window, out _)).Select(o => { GetWindowRect(o.Window, out var w); DwmGetWindowRect(o.Window, 9, out var f, 16); return (o.Window, o.X + w.Left - f.Left - g.OffX, o.Y + w.Top - f.Top - g.OffY); })];
        SetWindowPos(h, LowestOnTop(), 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x200 | 0x4000); Stand(g, x, y); s.Aside = false; s.Under = true; if (!Arrived(g, h)) { Sync(s); return false; }
        c.Open = true; if (!Uses(g, x, y)) { c.Open = false; Sync(s); return false; } (g.SureX, g.SureY) = (x, y); (_cover, _item, _grip) = (c, i, g); return true;
    }
    static bool Arrived(Grip g, nint h) { for (long start = Stopwatch.GetTimestamp(); Stopwatch.GetElapsedTime(start).TotalMilliseconds < 60; Thread.Sleep(0)) if (GetWindowRect(h, out var r) && r.Left == g.AtX && r.Top == g.AtY) return true; return false; }
    static void Sync(Spot s) { if (DwmGetWindowRect(s.Key.Handle, 9, out var r, 16) == 0) s.Real = r; }

    /// <summary>The cover takes the mouse itself again.</summary>
    public void Free() { var g = _grip; _grip = null; if (_cover != null) _cover.Open = false; if (_item != null) Sync(_item.Spot); if (g is { Clicked: true }) (_last, _lastAt) = (g.Window, Environment.TickCount64); (_cover, _item) = (null, null); }

    /// <summary>Is this a place where the window itself wants the mouse? Title bar and edges are not: with them the window is taken and moved on the ground. Each program answers for itself, also those that draw their own title bar.</summary>
    bool Uses(Grip g, int x, int y)
    {
        if ((y - g.Y) / g.Zoom > g.Head && !Edge(g, x, y)) return true; nint at = g.Window, l = (nint)((y & 0xFFFF) << 16 | x & 0xFFFF);
        if (_hidden) for (; ; ) { var p = new POINT { X = x, Y = y }; ScreenToClient(at, ref p); nint c = ChildWindowFromPointEx(at, p, 5); if (c == 0 || c == at) break; at = c; } else { at = WindowFromPoint(new() { X = x, Y = y }); nint root = GetAncestor(at, 2); if (root != g.Window && !Array.Exists(g.Owned, o => o.Window == root)) return false; }
        for (; ; ) { if (SendMessageTimeout(at, 0x84, 0, l, 2, 60, out nint r) == 0) return false; if ((int)r == -1 && at != g.Window && GetAncestor(at, 1) is not 0 and var up && up != GetDesktop()) { at = up; continue; } return (int)r is 1 or 3 or 5 or 6 or 7 or 8 or 9 or 19 or 20 or 21; }
    }
    [DllImport("user32.dll", EntryPoint = "GetDesktopWindow")] static extern nint GetDesktop();
    static bool Edge(Grip g, int x, int y) => x - g.Shown.Left < 5 || g.Shown.Right - x < 5 || g.Shown.Bottom - y < 5;
    /// <summary>The mouse has come to the upper edge while the window is in use: does it still want the mouse there?</summary>
    /// <returns>False: the cover has it again.</returns>
    public bool Ask() { if (_grip is not { Down: false } g) return true; GetCursorPos(out var p); g.Asked = false; if (Uses(g, p.X, p.Y)) { (g.SureX, g.SureY) = (p.X, p.Y); return true; } Free(); return false; }
    /// <summary>A press at the upper edge was held back. True: it was meant for the window, and it gets it now.</summary>
    public bool Press(int x, int y)
    {
        if (_grip is not { } g || !Uses(g, x, y)) { Free(); return false; } (g.SureX, g.SureY, g.Down, g.Clicked) = (x, y, true, true); if (_hidden) return true; var i = stackalloc INPUT[2]; i[0] = new() { Flags = 2, Extra = Mark }; i[1] = new() { Flags = 4, Extra = Mark }; bool up = GetAsyncKeyState(1) >= 0; SendInput(up ? 2u : 1u, i, sizeof(INPUT)); if (up) g.Down = false; return true;
    }

    // ---- on the thread of the mouse: never wait for anybody here

    nint Hook(int code, nint w, nint l)
    {
        if (code == 0 && _grip is { } g && ((Mouse*)l)->Extra != Mark)
        {
            var m = (Mouse*)l; int x = m->X, y = m->Y; switch ((uint)w)
            {
                case 0x200: Moved(g, x, y); break;
                case 0x201 or 0x204 or 0x207 or 0x20B:
                    bool open = Popup(g); if (open && Over(x, y)) break; g.Late = false; Stand(g, x, y);                                       // a click beside an open menu closes it, and has to hit the right place
                    if ((uint)w == 0x201 && !open && (y - g.Y) / g.Zoom <= g.Head && Math.Abs(x - g.SureX) + Math.Abs(y - g.SureY) > 2) { PostMessage(_watch, Pressed, x, y); return 1; } g.Down = g.Clicked = true; break;
                case 0x202 or 0x205 or 0x208 or 0x20C: g.Down = false; break;
                case 0x20A or 0x20E: if (g.Late) { g.Late = false; Stand(g, x, y); } break;
            }
        }
        return CallNextHookEx(0, code, w, l);
    }
    void Moved(Grip g, int x, int y)
    {
        if (Popup(g)) return; if (!g.Down && !Inside(g, x, y)) { _grip = null; PostMessage(_watch, Left, 0, 0); return; }
        if (Stopwatch.GetElapsedTime(g.At).TotalMilliseconds < 6) { (g.LateX, g.LateY) = (x, y); if (!g.Late) { g.Late = true; SetTimer(0, 0, 10, 0); } } else { g.Late = false; Stand(g, x, y); }                // a fast mouse speaks a thousand times a second, the program does not have to hear that
        if (!g.Down && !g.Asked && ((y - g.Y) / g.Zoom <= g.Head || Edge(g, x, y)) && Math.Abs(x - g.SureX) + Math.Abs(y - g.SureY) > 2) { g.Asked = true; PostMessage(_watch, Above, 0, 0); }
    }
    /// <summary>The real window goes to where the point under the mouse is the same in both.</summary>
    static void Stand(Grip g, int x, int y)
    {
        int l = (int)Math.Round(x - (x - g.X) / g.Zoom) + g.OffX, t = (int)Math.Round(y - (y - g.Y) / g.Zoom) + g.OffY; if (l == g.AtX && t == g.AtY) return; (g.AtX, g.AtY, g.At) = (l, t, Stopwatch.GetTimestamp());
        SetWindowPos(g.Window, 0, l, t, 0, 0, Ground.Quietly); foreach (var (o, dx, dy) in g.Owned) SetWindowPos(o, 0, l + dx, t + dy, 0, 0, Ground.Quietly);
    }
    bool Inside(Grip g, int x, int y)
    {
        static bool In(RECT r, int x, int y) => x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom; if (!In(g.Shown, x, y)) return false; foreach (var r in g.Higher) if (In(r, x, y)) return false;
        GetWindowThreadProcessId(WindowFromPoint(new() { X = x, Y = y }), out uint pid); return pid != _own;                                     // our own bar or dock lies above it
    }
    /// <summary>After a click the program has opened a menu or a list: a small window without a title. It is shown in its real size, and as long as it is open the window stands still, or it would close at once.</summary>
    static bool Popup(Grip g)
    {
        if (!g.Clicked || g.Down) return false; if (Stopwatch.GetElapsedTime(g.Looked).TotalMilliseconds < 25) return g.Menu; bool any = false;
        foreach (nint h in Higher(g.Window)) if (!g.Known.Contains(h) && IsMenu(h) && (GetWindowThreadProcessId(h, out uint pid) != 0 && pid == g.Process || ClassOf(h) is "#32768" or "Xaml_WindowedPopupClass" or "Microsoft.UI.Content.PopupWindowSiteBridge")) { any = true; if ((GetWindowLongPtr(h, -20) & OnTop) == 0) SetWindowPos(h, -1, 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x4000); }
        g.Looked = Stopwatch.GetTimestamp(); return g.Menu = any;
    }
    /// <summary>All windows above this one.</summary>
    static IEnumerable<nint> Higher(nint window) { int n = 0; for (nint h = GetTopWindow(0); h != 0 && h != window && n++ < 400; h = GetWindow(h, 2)) yield return h; }
    static bool IsMenu(nint h)
    {
        if (!IsWindowVisible(h)) return false; long style = GetWindowLongPtr(h, -16), ex = GetWindowLongPtr(h, -20); if ((style & 0x80000000) == 0 || (style & 0xC00000) == 0xC00000 || (ex & ClickThrough) != 0 || !GetWindowRect(h, out var r) || r.Width < 24 || r.Height < 16) return false;
        return ClassOf(h) is not ("tooltips_class32" or "SysShadow") && (DwmGetWindowAttribute(h, 14, out int cloaked, 4) != 0 || cloaked == 0);
    }
    static bool Over(int x, int y) => IsMenu(GetAncestor(WindowFromPoint(new() { X = x, Y = y }), 2));

    const uint Test = 0x8014; readonly AutoResetEvent _played = new(false); bool _held;
    /// <summary>For tests without a real mouse: the same as the hook would do, on its own thread. True: the event was held back.</summary>
    internal bool Play(uint what, int x, int y) { PostThreadMessage(_id, Test, (nint)what, (nint)((long)y << 32 | (uint)x)); _played.WaitOne(1000); return _held; }
    public void Dispose() { Free(); if (_id != 0) PostThreadMessage(_id, Stop, 0, 0); _thread.Join(500); }
}
