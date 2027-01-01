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
    /// <summary>Starts a second run of this program with these arguments ("--icons ...", "--apps ..."). It has to call Bars.Helper.</summary>
    public required Func<string, Process?> StartHelper { get; init; }
    public Action OpenWindow { get; init; } = () => { }; public Action AllWindows { get; init; } = () => { }; public Action<string> Log { get; init; } = _ => { };
    /// <summary>Asked first when an app in the dock is clicked: when the view of all windows is open, it flies there itself.</summary>
    public Func<nint, bool> FlyTo { get; init; } = _ => false;
    /// <summary>The windows on the ground of a screen and the part in view, for the small map in the bar. Null = the desktop is as large as the screen.</summary>
    public Func<nint, (List<(Layout.Rect Place, bool Front)> Windows, Layout.Rect View)?> Ground { get; init; } = _ => null;
    /// <summary>The wheel over the bar: look at the desktop from further away, or closer.</summary>
    public Action<int> Zoom { get; init; } = _ => { };
    /// <summary>True: a full-screen program is in front. The hotkeys sleep then, so that no game loses a key.</summary>
    public Action<bool> FullScreen { get; init; } = _ => { };
    /// <summary>For tests: only the windows of these programs count.</summary>
    public Func<uint, bool>? Only { get; init; }
    /// <summary>For tests: everything is drawn and works, but nobody sees it and nothing is started.</summary>
    public bool Hidden { get; init; }
}

/// <summary>
/// Our own bar, dock and launcher. They live inside the background part and disappear with it. The bar can stand on every screen, dock and
/// launcher belong to the main one. Windows tells us when something changes (windows, sound, network, music), so nearly nothing runs in
/// between. With the look "My Windows" nothing of this exists. They step aside for full-screen programs, and the dock steps aside for
/// every window that needs its place.
/// </summary>
public sealed class Bars : IDisposable
{
    delegate void Event(nint hook, uint what, nint h, int thing, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(nint h); [DllImport("user32.dll")] static extern bool DeregisterShellHookWindow(nint h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string s); [DllImport("user32.dll")] static extern bool LockWorkStation(); [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
    [DllImport("user32.dll")] static extern nint SetWinEventHook(uint from, uint to, nint module, Event e, uint process, uint thread, uint flags); [DllImport("user32.dll")] static extern bool UnhookWinEvent(nint hook); [DllImport("user32.dll")] static extern bool IsZoomed(nint h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindow(string cls, string? title);
    const string Class = "JarvisDesktop.Bars"; const uint Run = 0x8001, Jobs = 0x8002; const nuint TickTimer = 1, LookTimer = 2, FollowTimer = 3, ScreenTimer = 4, TagTimer = 5, GlassTimer = 6, AreaTimer = 7;
    static Bars? _one; static readonly WndProc Proc = Dispatch; static readonly ConcurrentQueue<Action> Queue = new(); static readonly uint ShellMessage = RegisterWindowMessage("SHELLHOOK");

    readonly BarsOptions _o; readonly nint _hwnd; readonly Event _event; readonly List<nint> _hooks = []; nint _moves, _trayMoves; uint _movesOf; List<Stage> _stages = []; Shared? _facts; Dock? _dock; Edge? _edge; Tag? _tagUp, _tagDown; Menu? _menuUp, _menuDown; Launcher? _launcher; Style? _style;
    bool _called, _canvas, _present, _own, _space, _full; long _soon = long.MaxValue; (Stage At, string Text, POINT Place)? _later;

    internal Style Style => _style!; internal Glass? Glass { get; private set; } internal IconStore Icons { get; } internal Stage Main => _stages.Count > 0 ? _stages[0] : Stage.All()[0]; internal RECT Screen => Main.Screen; internal RECT Work => Main.Work; internal double Unit => Main.Unit;
    internal bool MenuOpen => _menuUp?.IsOpen == true || _menuDown?.IsOpen == true;
    /// <summary>The Windows taskbar hides itself because of us: the lower edge of the screen belongs to the dock.</summary>
    internal bool OwnEdge => _own;

    public Bars(BarsOptions o)
    {
        if (_one != null) throw new InvalidOperationException("There is only one bar"); _one = this; _o = o; Sheet.Hidden = o.Hidden; Icons = new(Path.Combine(o.Folder, "icons"), o.StartHelper, () => { _dock?.Refresh(); }); _event = Happened;
        var c = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = Proc, Instance = GetModuleHandle(0), Name = Class }; RegisterClassEx(ref c); _hwnd = CreateWindowEx(ToolWindow | NoActivate, Class, "", Popup, 0, 0, 0, 0, 0, 0, c.Instance, 0); if (_hwnd == 0) throw new InvalidOperationException("The bar could not create its window");
    }
    /// <summary>The short second runs of the program, see IconStore and AppList.</summary>
    public static int Helper(string folder, int size) => IconStore.Run(folder, size);
    public static int ListPrograms(string folder, int size) => AppList.Run(folder, size);

    /// <summary>The screens from left to right, for the window.</summary>
    public static object[] Screens() { var all = Stage.All(); return [.. all.OrderBy(s => s.Screen.Left).Select(s => new { main = s.Main, width = s.Screen.Width, height = s.Screen.Height, name = s.Main ? "Main screen" : s.Screen.Left < all[0].Screen.Left ? "Left screen" : s.Screen.Left > all[0].Screen.Left ? "Right screen" : "Second screen" })]; }

    /// <summary>For the report: each screen with its free area.</summary>
    public static IEnumerable<string> Areas() => Stage.All().Select(s => $"{s.Screen.Width}x{s.Screen.Height} at {s.Screen.Left},{s.Screen.Top} free {s.Work.Left},{s.Work.Top} {s.Work.Width}x{s.Work.Height}");

    internal static void Wake() { if (_one is { } b) PostMessage(b._hwnd, Run, 0, 0); }
    internal static void OnMain(Action job) { Queue.Enqueue(job); if (_one is { } b) PostMessage(b._hwnd, Jobs, 0, 0); }
    internal static void Report(string text) => _one?._o.Log("Bar: " + text);
    internal void OpenWindow() => _o.OpenWindow(); internal void AllWindows() => _o.AllWindows(); internal void Zoom(int steps) => _o.Zoom(steps); internal (List<(Layout.Rect Place, bool Front)> Windows, Layout.Rect View)? Map(nint monitor) => _o.Ground(monitor); internal bool FlyTo(nint window) => _o.FlyTo(window);
    /// <summary>The view of all windows is open: then nothing covers the dock.</summary>
    public bool CanvasOpen { set { if (_canvas == value) return; _canvas = value; if (_style != null) Look(); } }
    /// <summary>The ground has moved below the screen, other windows are in view now.</summary>
    public void Again() { if (_style != null) Soon(15); }
    /// <summary>True while the user is asked "Keep this look?": then bar and dock are in view above everything, so that there is something to judge.</summary>
    public bool Present { set { if (_present == value) return; _present = value; if (_style != null) Look(); } }
    public bool Any => _style != null;

    /// <param name="own">The Windows taskbar hides itself for this look: the dock gets the lower edge of the screen for itself.</param>
    /// <param name="space">Bar and side dock get their own strip of the screen, maximized windows end next to it.</param>
    public void Show(Style style, bool own = false, bool space = false)
    {
        if (style == _style && own == _own && space == _space) return; var old = _style; bool same = old != null && own == _own && space == _space && old.Bar == style.Bar && old.Dock == style.Dock && old.Glass == style.Glass && old.Everywhere == style.Everywhere; Log.Write($"Bar: style {(old == null ? "none" : old.Bar + "/" + old.Dock)} -> {style.Bar}/{style.Dock}, screens {Stage.All().Count}, own strip {own}, reserve {space}"); (_style, _own, _space) = (style, own, space); Sheet.Response = style.Response;
        if (same) { if (style.Tint != old!.Tint) ForgetGlass(); Redraw(); return; }
        Build();
    }
    void ForgetGlass() { foreach (var s in _stages) s.Bar?.ForgetGlass(); _dock?.ForgetGlass(); }
    void Redraw() { foreach (var s in _stages) s.Bar?.Refresh(); _dock?.Refresh(); }

    /// <summary>Pixels at the edges of a screen that bar and dock need. The view of all windows leaves them free.</summary>
    public (int Left, int Top, int Bottom) RoomOn(nint monitor)
    {
        if (_stages.FirstOrDefault(s => s.Monitor == monitor) is not { } at) return default; var dock = at.Main ? _dock : null; bool side = _style?.Dock == "side";
        return (dock != null && side ? dock.Place.Right - at.Screen.Left : 0, at.Bar == null ? 0 : at.Bar.Sheets.Max(s => s.Place.Bottom) - at.Screen.Top, dock != null && !side ? at.Screen.Bottom - dock.Place.Top : 0);
    }

    void Build()
    {
        var started = Stopwatch.GetTimestamp(); Clear(); if (_style is not { Empty: false } style) { _style = null; Ink.Close(); GC.Collect(); Log.Write($"Bar: style removed, elapsed {Stopwatch.GetElapsedTime(started).TotalMilliseconds:0.0} ms"); return; }
        try
        {
            _stages = Stage.All(); if (style.Glass) Glass = Glass.Take(); RegisterShellHookWindow(_hwnd); foreach (var (from, to) in new[] { (3u, 3u), (0xAu, 0xBu), (0x16u, 0x17u) }) _hooks.Add(SetWinEventHook(from, to, 0, _event, 0, 0, 2));
            if (style.Dock == "float" && FindWindow("Shell_TrayWnd", null) is var tray && tray != 0) { uint thread = GetWindowThreadProcessId(tray, out uint pid); _trayMoves = SetWinEventHook(0x800B, 0x800B, 0, _event, pid, thread, 2); }
            if (style.Bar != "taskbar") { _facts = new(style.Bar, Redraw); _facts.Tick(); foreach (var s in _stages) if (s.Main || style.Everywhere) s.Bar = new(this, s, _facts); SetTimer(_hwnd, TickTimer, _facts.Next, 0); }
            if (style.Dock != "none") { _dock = new(this, style.Dock == "side"); _dock.Pins(Apps.Pinned()); _edge = new(() => { if (_dock is { Wanted: false }) { _called = true; Look(); } }); }
            _launcher = new(this, _o.Folder, _o.StartHelper); Look(); if (_space && !_o.Hidden) Reserve(); Log.Write($"Bar: style ready {style.Bar}/{style.Dock}, screens {_stages.Count}, elapsed {Stopwatch.GetElapsedTime(started).TotalMilliseconds:0.0} ms");
        }
        catch (Exception e) { Log.Error("Bar: style could not be shown", e); Clear(); _style = null; }
    }
    /// <summary>The bar gets a strip of its own at the top. So maximized windows end below it, and it covers no desktop icon.</summary>
    void Reserve()
    {
        foreach (var s in _stages)
        {
            if (s.Bar != null) s.Top = new(s.Screen, 1, (int)MathF.Round((float)((_style!.Bar switch { "strip" => 34, "corners" => 52, _ => 42 }) * s.Unit)), () => Soon(30));
            if (s.Main && _dock != null && _style!.Dock == "side") s.Side = new(s.Screen, 0, (int)(60 * s.Unit), () => Soon(30));
        }
    }
    /// <summary>Another free area of the screen (a taskbar, our own strip). Only when the screens themselves have changed, everything is built again.</summary>
    void Area()
    {
        var now = Stage.All(); if (now.Count != _stages.Count || now.Zip(_stages).Any(p => p.First.Monitor != p.Second.Monitor || !p.First.Screen.Equals(p.Second.Screen))) { Log.Write($"Bar: screens changed, screens {_stages.Count} -> {now.Count}, rebuilding bars"); Build(); return; }
        foreach (var (a, b) in now.Zip(_stages)) b.Work = a.Work; _dock?.Refresh(); Look();
    }
    void Clear()
    {
        foreach (nuint t in new[] { TickTimer, LookTimer, FollowTimer, TagTimer, GlassTimer, AreaTimer }) KillTimer(_hwnd, t); _soon = long.MaxValue; DeregisterShellHookWindow(_hwnd); foreach (nint h in _hooks) UnhookWinEvent(h); _hooks.Clear(); if (_moves != 0) UnhookWinEvent(_moves); if (_trayMoves != 0) UnhookWinEvent(_trayMoves); _moves = _trayMoves = 0; _movesOf = 0;
        foreach (var s in _stages) s.Clear(); _facts?.Dispose(); _dock?.Dispose(); _edge?.Dispose(); _tagUp?.Dispose(); _tagDown?.Dispose(); _menuUp?.Dispose(); _menuDown?.Dispose(); _launcher?.Dispose(); (_facts, _dock, _edge, _tagUp, _tagDown, _menuUp, _menuDown, _launcher, Glass, _called) = (null, null, null, null, null, null, null, null, null, false); _stages = []; Icons.Clear(); Game(false);
    }

    /// <summary>Who is in front, what is open, what is covered. Afterwards bar and dock are where they belong.</summary>
    void Look()
    {
        KillTimer(_hwnd, LookTimer); _soon = long.MaxValue; if (_style == null || _stages.Count == 0) return;
        nint front = GetForegroundWindow(); if (_o.Only is { } only) { GetWindowThreadProcessId(front, out uint pid); if (!only(pid)) front = 0; } nint home = front == 0 ? 0 : MonitorFromWindow(front, 0); var windows = WindowList.Read(_o.Only); Follow(front);
        foreach (var s in _stages)
        {
            var top = windows.FirstOrDefault(w => !w.Minimized && w.Monitor == s.Monitor && w.Place.Meets(s.Screen)); s.Full = home == s.Monitor && FullScreen(s, front) || top != null && FullScreen(s, top.Handle);
            bool large = s.Top == null && top != null && IsZoomed(top.Handle);                                      // without a strip of its own, the bar leaves the upper edge to the title bar of a maximized window
            s.Bar?.Come(!s.Full && (_canvas || _present || !large)); s.Bar?.Title(top?.Title ?? ""); s.Bar?.Look();
        }
        Game(_stages.Any(s => s.Full && s.Monitor == home), front); if (_dock == null) return; bool full = Main.Full, menu = _menuUp?.IsOpen == true, launch = _launcher is { IsOpen: true } l && l.At.Main && _style.Dock != "side";
        _dock.Update(windows, front); if (_called && !Near()) _called = false; if (_called) Soon(300); var d = _dock.Place; bool covered = windows.Any(w => !w.Minimized && w.Place.Left < d.Right && w.Place.Right > d.Left && w.Place.Top < d.Bottom && w.Place.Bottom > d.Top);
        _dock.Come(!full && !launch && (_canvas || _present || !Taskbar() && (!covered || _called || _dock.MouseInside || menu))); if (_edge == null) return; var m = Screen;
        _edge.At(_style.Dock == "side" ? new() { Left = m.Left, Top = d.Top, Right = m.Left + 2, Bottom = d.Bottom } : new() { Left = _own ? m.Left : d.Left, Top = m.Bottom - 2, Right = _own ? m.Right : d.Right, Bottom = m.Bottom }); _edge.Come(!full);
    }
    void Game(bool on, nint h = 0) { if (_full == on) return; _full = on; if (h != 0 && GetWindowRect(h, out var r)) { GetWindowThreadProcessId(h, out uint pid); string program = Reports.ScreenNow.ProgramOf(pid); Log.Write($"Bar: full-screen window {(on ? "came to front" : "left")}, {program}, class {ClassOf(h)}, {r.Left},{r.Top} {r.Width}x{r.Height}"); } else Log.Write($"Bar: full-screen window {(on ? "came to front" : "left")}, rectangle unavailable"); _o.FullScreen(on); }
    /// <summary>The Windows taskbar hides itself on this PC and has just come up (Win key, or the mouse at the lower edge): two docks at once are one too many.</summary>
    bool Taskbar() => _trayMoves != 0 && Work.Bottom == Screen.Bottom && FindWindow("Shell_TrayWnd", null) is var t && t != 0 && IsWindowVisible(t) && GetWindowRect(t, out var r) && r.Top > Screen.Top + 100 && r.Top < Screen.Bottom - 12;
    /// <summary>The mouse is on the dock or between the dock and the edge of the screen.</summary>
    bool Near() { GetCursorPos(out var p); var d = _dock!.Place; int more = (int)(20 * Unit); return p.X >= Math.Min(d.Left, _style!.Dock == "side" ? Screen.Left : d.Left) - more && p.X < d.Right + more && p.Y >= d.Top - more && p.Y < Math.Max(d.Bottom, Screen.Bottom) + more; }

    /// <summary>A game, a video or a presentation covers this whole screen. A maximized normal window does not count.</summary>
    static bool FullScreen(Stage s, nint h)
    {
        if (h == 0 || h == GetShellWindow()) return false; GetWindowThreadProcessId(h, out uint pid); if (pid == Environment.ProcessId || !GetWindowRect(h, out var r) || ClassOf(h) is "WorkerW" or "Progman") return false;
        return r.Left <= s.Screen.Left && r.Top <= s.Screen.Top && r.Right >= s.Screen.Right && r.Bottom >= s.Screen.Bottom && !(IsZoomed(h) && (GetWindowLongPtr(h, -16) & 0x40000) != 0);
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
    internal void Tip(Stage on, string? text, POINT at, bool above)
    {
        _later = null; KillTimer(_hwnd, TagTimer); if (text == null || MenuOpen) { _tagUp?.Come(false); _tagDown?.Come(false); return; }
        if (above) (_tagUp ??= new(this, true)).Say(on, text, at); else if (_tagDown is { Wanted: true }) _tagDown.Say(on, text, at); else { _later = (on, text, at); SetTimer(_hwnd, TagTimer, 450, 0); }
    }
    internal void Ask(Stage on, POINT at, bool above, string? title, params Menu.Line[] lines) { _tagUp?.Come(false); _tagDown?.Come(false); if (above) (_menuUp ??= new(this, true)).Open(on, at, title, lines); else (_menuDown ??= new(this, false)).Open(on, at, title, lines); }

    /// <summary>Opens the launcher, or closes it. By hotkey it comes on the screen with the mouse.</summary>
    internal void Launch(Stage at) { _tagDown?.Come(false); _launcher?.Open(at); }
    public void Launch() { if (_launcher == null) return; GetCursorPos(out var p); nint m = MonitorFromPoint(p, 1); Launch(_stages.FirstOrDefault(s => s.Monitor == m) ?? Main); }
    /// <summary>The commands of the launcher and of the power button.</summary>
    internal void Command(string what)
    {
        if (_o.Hidden && what is not ("canvas" or "window")) { Report("Would do " + what); return; }
        switch (what) { case "canvas": AllWindows(); break; case "window": OpenWindow(); break; case "lock": LockWorkStation(); break; case "sleep": SetSuspendState(false, false, false); break; case "signout": Apps.Start("shutdown.exe", "/l"); break; case "restart": Apps.Start("shutdown.exe", "/r /t 0"); break; case "off": Apps.Start("shutdown.exe", "/s /hybrid /t 0"); break; }
    }

    static nint Dispatch(nint h, uint m, nint w, nint l) { if (_one is { } b && b._hwnd == h) try { if (b.Handle(m, w, l)) return 0; } catch (Exception e) { Log.Error("Error", e); } return DefWindowProc(h, m, w, l); }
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
                    case TickTimer: if (_facts != null) { bool draw = _facts.Tick(); SetTimer(_hwnd, TickTimer, _facts.Next, 0); if (draw) foreach (var s in _stages) s.Bar?.Refresh(); } break; case LookTimer or FollowTimer: Look(); break; case ScreenTimer: KillTimer(_hwnd, ScreenTimer); if (_style != null) Build(); break; case AreaTimer: KillTimer(_hwnd, AreaTimer); if (_style != null) Area(); break;
                    case TagTimer: KillTimer(_hwnd, TagTimer); if (_later is { } t) (_tagDown ??= new(this, false)).Say(t.At, t.Text, t.Place); _later = null; break;
                    case GlassTimer: KillTimer(_hwnd, GlassTimer); if (_style?.Glass == true) { Glass = Glass.Take(); ForgetGlass(); Redraw(); } break;
                }
                return true;
            case 0x7E: if (_style != null) SetTimer(_hwnd, ScreenTimer, 700, 0); return true;                                                    // other screens: measure and build again
            case 0x1A: if (_style == null) return true; if (w == 0x14) SetTimer(_hwnd, GlassTimer, 1500, 0); else if (w == 0x2F) SetTimer(_hwnd, AreaTimer, 120, 0); return true;   // another wallpaper; another free area of the screen
        }
        return false;
    }
    /// <summary>The desktop has another picture. Windows fades it in for about a second, then the glass is made again.</summary>
    public void NewPicture() { if (_style?.Glass == true) SetTimer(_hwnd, GlassTimer, 1500, 0); }
    /// <summary>Explorer has started again: it has forgotten our strips.</summary>
    public void ExplorerBack() { if (_style != null) SetTimer(_hwnd, ScreenTimer, 1500, 0); }

    /// <summary>For tests: all pieces with their place, from below to above.</summary>
    internal IEnumerable<Sheet> Sheets => new Sheet?[] { _edge, _dock }.Concat(_stages.SelectMany(s => s.Bar?.Sheets ?? [])).Concat([_launcher, _tagUp, _tagDown, _menuUp, _menuDown]).OfType<Sheet>();
    internal void Pretend(Glass glass) { Glass = glass; ForgetGlass(); Redraw(); }
    internal (Bar? Bar, Dock? Dock) Pieces => (_stages.Count > 0 ? _stages[0].Bar : null, _dock); internal Launcher? Launcher => _launcher; internal IReadOnlyList<Stage> Stages => _stages;
    public void Dispose() { if (_one != this) return; Clear(); Icons.Dispose(); Ink.Close(); DestroyWindow(_hwnd); _one = null; Queue.Clear(); }
}
