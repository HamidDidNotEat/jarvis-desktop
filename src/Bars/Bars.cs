using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using JarvisDesktop.Canvas;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Bars;

public sealed record BarsOptions
{
    /// <summary>Here the icons are kept.</summary>
    public required string Folder { get; init; }
    /// <summary>Starts a second run of this program with these arguments ("--icons ..."). It has to call Bars.Helper.</summary>
    public required Func<string, Process?> StartHelper { get; init; }
    public Action OpenWindow { get; init; } = () => { }; public Action AllWindows { get; init; } = () => { }; public Action<string> Log { get; init; } = _ => { };
    /// <summary>Asked first when an app in the dock is clicked: when the view of all windows is open, it flies there itself.</summary>
    public Func<nint, bool> FlyTo { get; init; } = _ => false;
    /// <summary>For tests: only the windows of these programs count.</summary>
    public Func<uint, bool>? Only { get; init; }
    /// <summary>For tests: everything is drawn and works, but nobody sees it and nothing is started.</summary>
    public bool Hidden { get; init; }
}

/// <summary>
/// Our own bar and dock. They live inside the background part, belong to the main screen, and disappear with it. Windows tells us when
/// something changes (windows, sound, network, music), so nearly nothing runs in between. With the look "My Windows" nothing of this exists.
/// They step aside for full-screen programs, and the dock steps aside for every window that needs its place.
/// </summary>
public sealed class Bars : IDisposable
{
    delegate void Event(nint hook, uint what, nint h, int thing, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(nint h); [DllImport("user32.dll")] static extern bool DeregisterShellHookWindow(nint h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll")] static extern nint SetWinEventHook(uint from, uint to, nint module, Event e, uint process, uint thread, uint flags); [DllImport("user32.dll")] static extern bool UnhookWinEvent(nint hook); [DllImport("user32.dll")] static extern bool IsZoomed(nint h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindow(string cls, string? title);
    const string Class = "JarvisDesktop.Bars"; const uint Run = 0x8001, Jobs = 0x8002; const nuint TickTimer = 1, LookTimer = 2, FollowTimer = 3, ScreenTimer = 4, TagTimer = 5, GlassTimer = 6;
    static Bars? _one; static readonly WndProc Proc = Dispatch; static readonly ConcurrentQueue<Action> Queue = new(); static readonly uint ShellMessage = RegisterWindowMessage("SHELLHOOK");

    readonly BarsOptions _o; readonly nint _hwnd; readonly Event _event; readonly List<nint> _hooks = []; nint _moves, _trayMoves; uint _movesOf; Bar? _bar; Dock? _dock; Edge? _edge; Tag? _tagUp, _tagDown; Menu? _menuUp, _menuDown; Style? _style; bool _called, _canvas, _present; long _soon = long.MaxValue; (string Text, POINT At)? _later; nint _monitor;

    internal Style Style => _style!; internal Glass? Glass { get; private set; } internal IconStore Icons { get; } internal RECT Screen { get; private set; } internal RECT Work { get; private set; }
    /// <summary>One unit of the design in pixels: the look was measured on a screen that is 1920 wide.</summary>
    internal double Unit { get; private set; } = 1; internal bool MenuOpen => _menuUp?.IsOpen == true || _menuDown?.IsOpen == true;

    public Bars(BarsOptions o)
    {
        if (_one != null) throw new InvalidOperationException("There is only one bar"); _one = this; _o = o; Sheet.Hidden = o.Hidden; Icons = new(Path.Combine(o.Folder, "icons"), o.StartHelper, () => { _dock?.Refresh(); }); _event = Happened;
        var c = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = Proc, Instance = GetModuleHandle(0), Name = Class }; RegisterClassEx(ref c); _hwnd = CreateWindowEx(ToolWindow | NoActivate, Class, "", Popup, 0, 0, 0, 0, 0, 0, c.Instance, 0); if (_hwnd == 0) throw new InvalidOperationException("The bar could not create its window");
    }
    /// <summary>The short second run of the program, see IconStore.</summary>
    public static int Helper(string folder, int size) => IconStore.Run(folder, size);

    internal static void Wake() { if (_one is { } b) PostMessage(b._hwnd, Run, 0, 0); }
    internal static void OnMain(Action job) { Queue.Enqueue(job); if (_one is { } b) PostMessage(b._hwnd, Jobs, 0, 0); }
    internal static void Report(string text) => _one?._o.Log("Bar: " + text);
    internal void OpenWindow() => _o.OpenWindow(); internal void AllWindows() => _o.AllWindows(); internal bool FlyTo(nint window) => _o.FlyTo(window);
    /// <summary>The view of all windows is open: then nothing covers the dock.</summary>
    public bool CanvasOpen { set { if (_canvas == value) return; _canvas = value; if (_style != null) Look(); } }

    /// <summary>True while the user is asked "Keep this look?": then bar and dock are in view above everything, so that there is something to judge.</summary>
    public bool Present { set { if (_present == value) return; _present = value; if (_style != null) Look(); } }

    public void Show(Style style)
    {
        if (style == _style) return; var old = _style; bool same = old != null && old.Bar == style.Bar && old.Dock == style.Dock && old.Glass == style.Glass; _style = style; Sheet.Response = style.Response;
        if (same) { if (style.Tint != old!.Tint) { _bar?.ForgetGlass(); _dock?.ForgetGlass(); } _bar?.Refresh(); _dock?.Refresh(); return; }
        Build();
    }

    /// <summary>Pixels at the edges of the main screen that bar and dock need.</summary>
    public (int Left, int Top, int Bottom) Room => (_dock != null && _style!.Dock == "side" ? _dock.Place.Right - Screen.Left : 0, _bar == null ? 0 : _bar.Sheets.Max(s => s.Place.Bottom) - Screen.Top, _dock != null && _style!.Dock != "side" ? Screen.Bottom - _dock.Place.Top : 0);

    void Build()
    {
        Clear(); if (_style is not { Empty: false } style) { _style = null; Ink.Close(); GC.Collect(); return; }
        try
        {
            Measure(); if (style.Glass) Glass = Glass.Take(); RegisterShellHookWindow(_hwnd); foreach (var (from, to) in new[] { (3u, 3u), (0xAu, 0xBu), (0x16u, 0x17u) }) _hooks.Add(SetWinEventHook(from, to, 0, _event, 0, 0, 2));
            if (style.Dock == "float" && FindWindow("Shell_TrayWnd", null) is var tray && tray != 0) { uint thread = GetWindowThreadProcessId(tray, out uint pid); _trayMoves = SetWinEventHook(0x800B, 0x800B, 0, _event, pid, thread, 2); }
            if (style.Dock != "none") { _dock = new(this, style.Dock == "side"); _dock.Pins(Apps.Pinned()); _edge = new(() => { if (_dock is { Wanted: false }) { _called = true; Look(); } }); }
            if (style.Bar != "taskbar") { _bar = new(this); SetTimer(_hwnd, TickTimer, _bar.Tick(), 0); }
            Look();
        }
        catch (Exception e) { Report("could not be shown: " + e); Clear(); _style = null; }
    }
    void Measure()
    {
        _monitor = MonitorFromPoint(default, 1); var i = new MONITORINFOEX { Size = 104 }; GetMonitorInfo(_monitor, ref i); Screen = i.Monitor; Work = i.Work; Unit = Math.Clamp(Math.Min(i.Monitor.Width / 1920.0, i.Monitor.Height / 1080.0), .75, 4);
    }
    void Clear()
    {
        foreach (nuint t in new[] { TickTimer, LookTimer, FollowTimer, TagTimer, GlassTimer }) KillTimer(_hwnd, t); _soon = long.MaxValue; DeregisterShellHookWindow(_hwnd); foreach (nint h in _hooks) UnhookWinEvent(h); _hooks.Clear(); if (_moves != 0) UnhookWinEvent(_moves); if (_trayMoves != 0) UnhookWinEvent(_trayMoves); _moves = _trayMoves = 0; _movesOf = 0;
        _bar?.Dispose(); _dock?.Dispose(); _edge?.Dispose(); _tagUp?.Dispose(); _tagDown?.Dispose(); _menuUp?.Dispose(); _menuDown?.Dispose(); (_bar, _dock, _edge, _tagUp, _tagDown, _menuUp, _menuDown, Glass, _called) = (null, null, null, null, null, null, null, null, false); Icons.Clear();
    }

    /// <summary>Who is in front, what is open, what is covered. Afterwards bar and dock are where they belong.</summary>
    void Look()
    {
        KillTimer(_hwnd, LookTimer); _soon = long.MaxValue; if (_style == null) return;
        nint front = GetForegroundWindow(); var windows = WindowList.Read(_o.Only); var first = windows.FirstOrDefault(w => w.Handle == front); bool full = FullScreen(front); Follow(front);
        bool large = first is { Minimized: false } && first.Monitor == _monitor && IsZoomed(front);                 // a maximized window needs the upper edge for its own title bar
        _bar?.Come(!full && (_canvas || _present || !large)); _bar?.Title(first?.Title ?? "");
        if (_dock == null) return; _dock.Update(windows, front); if (_called && !Near()) _called = false; if (_called) Soon(300); var d = _dock.Place;
        bool covered = windows.Any(w => !w.Minimized && w.Place.Left < d.Right && w.Place.Right > d.Left && w.Place.Top < d.Bottom && w.Place.Bottom > d.Top); _dock.Come(!full && (_canvas || _present || !Taskbar() && (!covered || _called || _dock.MouseInside || _menuUp?.IsOpen == true))); if (_edge == null) return; var s = Screen; _edge.At(_style.Dock == "side" ? new() { Left = s.Left, Top = d.Top, Right = s.Left + 2, Bottom = d.Bottom } : new() { Left = d.Left, Top = s.Bottom - 2, Right = d.Right, Bottom = s.Bottom }); _edge.Come(!full);
    }
    /// <summary>The Windows taskbar hides itself on this PC and has just come up (Win key, or the mouse at the lower edge): two docks at once are one too many.</summary>
    bool Taskbar() => _trayMoves != 0 && Work.Bottom == Screen.Bottom && FindWindow("Shell_TrayWnd", null) is var t && t != 0 && IsWindowVisible(t) && GetWindowRect(t, out var r) && r.Top > Screen.Top + 100 && r.Top < Screen.Bottom - 12;
    /// <summary>The mouse is on the dock or between the dock and the edge of the screen.</summary>
    bool Near() { GetCursorPos(out var p); var d = _dock!.Place; int more = (int)(20 * Unit); return p.X >= Math.Min(d.Left, _style!.Dock == "side" ? Screen.Left : d.Left) - more && p.X < d.Right + more && p.Y >= d.Top - more && p.Y < Math.Max(d.Bottom, Screen.Bottom) + more; }

    /// <summary>A game, a video or a presentation covers the whole main screen. A maximized normal window does not count.</summary>
    bool FullScreen(nint front)
    {
        if (front == 0 || front == GetShellWindow()) return false; GetWindowThreadProcessId(front, out uint pid); if (pid == Environment.ProcessId || !GetWindowRect(front, out var r) || ClassOf(front) is "WorkerW" or "Progman") return false;
        return r.Left <= Screen.Left && r.Top <= Screen.Top && r.Right >= Screen.Right && r.Bottom >= Screen.Bottom && !(IsZoomed(front) && (GetWindowLongPtr(front, -16) & 0x40000) != 0);
    }
    /// <summary>Tells us when the window in front moves or grows by itself. Only this one program is watched.</summary>
    void Follow(nint front)
    {
        uint thread = front == 0 ? 0 : GetWindowThreadProcessId(front, out _); if (thread == _movesOf) return; if (_moves != 0) UnhookWinEvent(_moves); _moves = 0; _movesOf = thread; if (thread == 0) return;
        GetWindowThreadProcessId(front, out uint pid); if (pid != Environment.ProcessId) _moves = SetWinEventHook(0x800B, 0x800B, 0, _event, pid, thread, 2);
    }
    void Happened(nint hook, uint what, nint h, int thing, int child, uint thread, uint time)
    {
        if (thing != 0 || child != 0) return;
        switch (what) { case 0x800B: if (hook == _trayMoves) { if (ClassOf(h) == "Shell_TrayWnd") Soon(60); } else if (h == GetForegroundWindow()) Soon(130); break; case 0xA: SetTimer(_hwnd, FollowTimer, 110, 0); break; case 0xB: KillTimer(_hwnd, FollowTimer); Soon(20); break; default: Soon(40); break; }
    }
    /// <summary>Looks again after this time, or earlier when that is already planned.</summary>
    internal void Soon(uint ms) { long at = Environment.TickCount64 + ms; if (at >= _soon) return; _soon = at; SetTimer(_hwnd, LookTimer, ms, 0); }

    /// <summary>Shows the name of the thing under the mouse. In the dock at once, on the bar after half a second.</summary>
    internal void Tip(string? text, POINT at, bool above, Sheet from)
    {
        _later = null; KillTimer(_hwnd, TagTimer); if (text == null || MenuOpen) { _tagUp?.Come(false); _tagDown?.Come(false); return; }
        if (above) (_tagUp ??= new(this, true)).Say(text, at); else if (_tagDown is { Wanted: true }) _tagDown.Say(text, at); else { _later = (text, at); SetTimer(_hwnd, TagTimer, 450, 0); }
    }
    internal void Ask(POINT at, bool above, string? title, params Menu.Line[] lines) { _tagUp?.Come(false); _tagDown?.Come(false); if (above) (_menuUp ??= new(this, true)).Open(at, title, lines); else (_menuDown ??= new(this, false)).Open(at, title, lines); }

    static nint Dispatch(nint h, uint m, nint w, nint l) { if (_one is { } b && b._hwnd == h) try { if (b.Handle(m, w, l)) return 0; } catch (Exception e) { Report("Error: " + e); } return DefWindowProc(h, m, w, l); }
    bool Handle(uint m, nint w, nint l)
    {
        if (m == ShellMessage)
        {
            switch ((int)w & 0xFFFF) { case 4 or 0x8004: Soon(20); break; case 1 or 2 or 13 or 16: Soon(60); break; case 5: Soon(220); break; case 6: if (_style?.Bar == "strip" && l == GetForegroundWindow()) Soon(150); break; case 0x8006: _dock?.Call(l); break; }
            return true;
        }
        switch (m)
        {
            case Run: Frames.Run(); return true;
            case Jobs: while (Queue.TryDequeue(out var job)) job(); return true;
            case 0x113:
                switch ((nuint)w)
                {
                    case TickTimer: if (_bar != null) SetTimer(_hwnd, TickTimer, _bar.Tick(), 0); break; case LookTimer or FollowTimer: Look(); break; case ScreenTimer: KillTimer(_hwnd, ScreenTimer); if (_style != null) Build(); break;
                    case TagTimer: KillTimer(_hwnd, TagTimer); if (_later is { } t) (_tagDown ??= new(this, false)).Say(t.Text, t.At); _later = null; break;
                    case GlassTimer: KillTimer(_hwnd, GlassTimer); if (_style?.Glass == true) { Glass = Glass.Take(); _bar?.ForgetGlass(); _dock?.ForgetGlass(); _bar?.Refresh(); _dock?.Refresh(); } break;
                }
                return true;
            case 0x7E: if (_style != null) SetTimer(_hwnd, ScreenTimer, 700, 0); return true;                                                    // other screens: measure and build again
            case 0x1A: if (_style == null) return true; if (w == 0x14) SetTimer(_hwnd, GlassTimer, 1500, 0); else if (w == 0x2F) SetTimer(_hwnd, ScreenTimer, 700, 0); return true;   // another wallpaper; another free area of the screen
        }
        return false;
    }

    /// <summary>For tests: all pieces with their place, from below to above.</summary>
    internal IEnumerable<Sheet> Sheets => new Sheet?[] { _edge, _dock }.Concat(_bar?.Sheets ?? []).Concat([_tagUp, _tagDown, _menuUp, _menuDown]).OfType<Sheet>();
    internal void Pretend(Glass glass) { Glass = glass; _bar?.ForgetGlass(); _dock?.ForgetGlass(); _bar?.Refresh(); _dock?.Refresh(); }
    internal (Bar? Bar, Dock? Dock) Pieces => (_bar, _dock);
    public void Dispose() { if (_one != this) return; Clear(); Icons.Dispose(); Ink.Close(); DestroyWindow(_hwnd); _one = null; Queue.Clear(); }
}
