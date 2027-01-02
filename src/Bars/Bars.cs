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
    /// <summary>The apps the user has chosen for the dock, as Windows can start them. Null = still those of the Windows taskbar.</summary>
    public Func<List<string>?> Apps { get; init; } = () => null; public Action<List<string>> AppsChosen { get; init; } = _ => { };
    /// <summary>Opens the window of the app on one of its pages.</summary>
    public Action<string> OpenPage { get; init; } = _ => { };
    /// <summary>True: a full-screen program is in front. The hotkeys sleep then, so that no game loses a key.</summary>
    public Action<bool> FullScreen { get; init; } = _ => { };
    /// <summary>For tests: only the windows of these programs count.</summary>
    public Func<uint, bool>? Only { get; init; }
    /// <summary>For tests: everything is drawn and works, but nobody sees it and nothing is started.</summary>
    public bool Hidden { get; init; }
}

/// <summary>
/// Our own bar, dock and launcher. They live inside the background part and disappear with it. Each screen can have its own. Windows tells us
/// when something changes (windows, sound, network, music), so nearly nothing runs in between. With the look "My Windows" nothing of this
/// exists. They step aside for full-screen programs, and, when the user wants it so, for every window that needs their place.
/// </summary>
public sealed class Bars : IDisposable
{
    delegate void Event(nint hook, uint what, nint h, int thing, int child, uint thread, uint time);
    [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(nint h); [DllImport("user32.dll")] static extern bool DeregisterShellHookWindow(nint h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string s); [DllImport("user32.dll")] static extern bool LockWorkStation(); [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
    [DllImport("user32.dll")] static extern nint SetWinEventHook(uint from, uint to, nint module, Event e, uint process, uint thread, uint flags); [DllImport("user32.dll")] static extern bool UnhookWinEvent(nint hook); [DllImport("user32.dll")] static extern bool IsZoomed(nint h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindow(string cls, string? title);
    const string Class = "JarvisDesktop.Bars"; const uint Run = 0x8001, Jobs = 0x8002; const nuint TickTimer = 1, LookTimer = 2, FollowTimer = 3, ScreenTimer = 4, TagTimer = 5, GlassTimer = 6, AreaTimer = 7, TouchTimer = 8, TrayTimer = 9;
    static Bars? _one; static readonly WndProc Proc = Dispatch; static readonly ConcurrentQueue<Action> Queue = new(); static readonly uint ShellMessage = RegisterWindowMessage("SHELLHOOK");

    readonly BarsOptions _o; readonly nint _hwnd; readonly Event _event; readonly List<nint> _hooks = []; nint _moves, _trayMoves; uint _movesOf; List<Stage> _stages = []; Shared? _facts; Taskbars? _taskbars; List<AppEntry> _chosen = []; (Stage At, bool Low)? _touch; readonly Dictionary<nint, (int Tries, long At)> _grown = []; Tag? _tagUp, _tagDown; Menu? _menuUp, _menuDown; Launcher? _launcher; Style? _style;
    bool _canvas, _present, _own, _space, _full; long _soon = long.MaxValue; (Stage At, string Text, POINT Place)? _later;

    internal Style Style => _style!; internal Glass? Glass { get; private set; } internal IconStore Icons { get; } internal Stage Main => _stages.Count > 0 ? _stages[0] : Stage.All()[0];
    IEnumerable<Dock> Docks => _stages.Select(s => s.Dock).OfType<Dock>(); void Renew() { foreach (var d in Docks) d.Refresh(); }
    internal bool MenuOpen => _menuUp?.IsOpen == true || _menuDown?.IsOpen == true;
    /// <summary>The Windows taskbar hides itself because of us: the lower edge of the screen belongs to the dock.</summary>
    internal bool OwnEdge => _own;

    public Bars(BarsOptions o)
    {
        if (_one != null) throw new InvalidOperationException("There is only one bar"); _one = this; _o = o; Sheet.Hidden = o.Hidden; Icons = new(Path.Combine(o.Folder, "icons"), o.StartHelper, Renew); _event = Happened;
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
    internal void OpenWindow() => _o.OpenWindow(); internal void OpenPage(string page) => _o.OpenPage(page); internal void AllWindows() => _o.AllWindows(); internal void Zoom(int steps) => _o.Zoom(steps); internal (List<(Layout.Rect Place, bool Front)> Windows, Layout.Rect View)? Map(nint monitor) => _o.Ground(monitor); internal bool FlyTo(nint window) => _o.FlyTo(window);
    /// <summary>The view of all windows is open: then nothing covers the dock.</summary>
    public bool CanvasOpen { set { if (_canvas == value) return; _canvas = value; if (_style != null) Look(); } }
    /// <summary>The ground has moved below the screen, other windows are in view now.</summary>
    public void Again() { if (_style != null) Soon(15); }
    /// <summary>True while the user is asked "Keep this look?": then bar and dock are in view above everything, so that there is something to judge.</summary>
    public bool Present { set { if (_present == value) return; _present = value; if (_style != null) Look(); } }
    public bool Any => _style != null;

    // ---- the apps in the dock

    /// <summary>In the order of the dock.</summary>
    internal List<AppEntry> Chosen => _chosen;
    void ReadChosen() => _chosen = _o.Apps() is { } own ? [.. own.Select(global::JarvisDesktop.Bars.Apps.Entry).OfType<AppEntry>()] : global::JarvisDesktop.Bars.Apps.Pinned();
    internal void Choose(List<AppEntry> apps) { _chosen = [.. apps.Where((a, i) => a.Target.Length > 0 && !apps.Take(i).Any(b => global::JarvisDesktop.Bars.Apps.Same(a, b)))]; Log.Write($"Dock: {_chosen.Count} apps chosen"); _o.AppsChosen([.. _chosen.Select(a => a.Target)]); foreach (var d in Docks) d.Pins(_chosen); Look(); }
    /// <summary>Takes an app into the dock, or out of it. True: it is in it now.</summary>
    internal bool Toggle(string target) { if (global::JarvisDesktop.Bars.Apps.Entry(target) is not { } app) return false; bool there = _chosen.Exists(a => global::JarvisDesktop.Bars.Apps.Same(a, app)); Choose(there ? [.. _chosen.Where(a => !global::JarvisDesktop.Bars.Apps.Same(a, app))] : [.. _chosen, app]); return !there; }
    internal bool Has(string target) => _chosen.Exists(a => a.Target.Equals(target, StringComparison.OrdinalIgnoreCase));
    /// <summary>For the window: name, what Windows can start, and the file with the icon (in the folder "icons").</summary>
    public List<(string Name, string Target, string Icon)> Shown() { if (_chosen.Count == 0) ReadChosen(); int size = (int)MathF.Round((float)(37 * Main.Unit)); foreach (var a in _chosen) Icons.Get(a.Target, size); Icons.Fetch(); return [.. _chosen.Select(a => (a.Name, a.Target, Path.GetFileName(IconStore.FileOf("", a.Target, size))))]; }
    /// <summary>All programs of this PC, those used most first, from the list of the launcher (icons in the folder "launcher"). "old": it has to be made, or made again, see MakePrograms.</summary>
    public static (List<(string Name, string Target, string About, string Icon)> All, bool Old) Programs(string folder)
    {
        string launcher = Path.Combine(folder, "launcher"); int size = ProgramIcon; var list = new AppList(launcher); list.Load(); var all = list.Find("").Select(f => (f.Name, f.Target, f.About, Path.GetFileName(IconStore.FileOf("", f.Target, size)))).ToList(); return (all, list.Old);
    }
    static int ProgramIcon => (int)MathF.Round((float)(28 * Stage.All()[0].Unit)); public static string MakePrograms(string folder) => $"--apps \"{Path.Combine(folder, "launcher")}\" {ProgramIcon}";
    /// <summary>The window of the app has changed the list.</summary>
    public void AppsAgain() { ReadChosen(); foreach (var d in Docks) d.Pins(_chosen); if (_style != null) Look(); }

    /// <param name="own">The Windows taskbar hides itself for this look: the dock gets the lower edge of the screen for itself.</param>
    /// <param name="space">Bar and side dock get their own strip of the screen, maximized windows end next to it.</param>
    public void Show(Style style, bool own = false, bool space = false)
    {
        if (style == _style && own == _own && space == _space) return; var old = _style; bool same = old != null && own == _own && space == _space && old.Bar == style.Bar && old.Dock == style.Dock && old.Glass == style.Glass && (old.BarOn, old.DockOn, old.BarShow, old.DockShow) == (style.BarOn, style.DockOn, style.BarShow, style.DockShow); Log.Write($"Bar: style {(old == null ? "none" : old.Bar + "/" + old.Dock)} -> {style.Bar}/{style.Dock}, screens {Stage.All().Count}, own edge {own}, strips {space}, bar on {style.BarOn} {style.BarShow}, dock on {style.DockOn} {style.DockShow}"); (_style, _own, _space) = (style, own, space); Sheet.Response = style.Response;
        if (same) { if (style.Tint != old!.Tint) ForgetGlass(); Redraw(); return; }
        Build();
    }
    void ForgetGlass() { foreach (var s in _stages) { s.Bar?.ForgetGlass(); s.Dock?.ForgetGlass(); } }
    void Redraw() { foreach (var s in _stages) { s.Bar?.Refresh(); s.Dock?.Refresh(); } }

    /// <summary>Pixels at the edges of a screen that bar and dock need. The view of all windows leaves them free.</summary>
    public (int Left, int Top, int Bottom) RoomOn(nint monitor)
    {
        if (_stages.FirstOrDefault(s => s.Monitor == monitor) is not { } at) return default; var dock = _style?.DockShow == "edge" ? null : at.Dock; var bar = _style?.BarShow == "edge" ? null : at.Bar; bool side = _style?.Dock == "side";
        return (dock != null && side ? dock.Place.Right - at.Screen.Left : 0, bar == null ? 0 : bar.Sheets.Max(s => s.Place.Bottom) - at.Screen.Top, dock != null && !side ? at.Screen.Bottom - dock.Place.Top : 0);
    }

    void Build()
    {
        var started = Stopwatch.GetTimestamp(); Clear(); if (_style is not { Empty: false } style) { _style = null; Ink.Close(); GC.Collect(); Log.Write($"Bar: style removed, elapsed {Stopwatch.GetElapsedTime(started).TotalMilliseconds:0.0} ms"); return; }
        try
        {
            _stages = Stage.All(); if (style.Glass) Glass = Glass.Take(); RegisterShellHookWindow(_hwnd); foreach (var (from, to) in new[] { (3u, 3u), (0xAu, 0xBu), (0x16u, 0x17u) }) _hooks.Add(SetWinEventHook(from, to, 0, _event, 0, 0, 2));
            if (style.Dock == "float" && FindWindow("Shell_TrayWnd", null) is var tray && tray != 0) { uint thread = GetWindowThreadProcessId(tray, out uint pid); _trayMoves = SetWinEventHook(0x800B, 0x800B, 0, _event, pid, thread, 2); }
            ReadChosen(); if (style.Bar != "taskbar") { _facts = new(style.Bar, Redraw); _facts.Tick(); foreach (var s in _stages) if (Style.Here(style.BarOn, s, _stages)) s.Bar = new(this, s, _facts); SetTimer(_hwnd, TickTimer, _facts.Next, 0); }
            if (style.Dock != "none") foreach (var s in _stages) if (Style.Here(style.DockOn, s, _stages)) { s.Dock = new(this, s, style.Dock == "side"); s.Dock.Pins(_chosen); }
            foreach (var s in _stages) { if (s.Bar != null && style.BarShow != "always") s.Above = new(on => Touched(s, false, on)); if (s.Dock != null && style.DockShow != "always") s.Below = new(on => Touched(s, true, on)); }
            _launcher = new(this, _o.Folder, _o.StartHelper); if (_own && !_o.Hidden) (_taskbars ??= new()).Hide(); Look(); if (_space && !_o.Hidden) Reserve(); Log.Write($"Bar: style ready {style.Bar}/{style.Dock}, screens {_stages.Count}, elapsed {Stopwatch.GetElapsedTime(started).TotalMilliseconds:0.0} ms");
        }
        catch (Exception e) { Log.Error("Bar: style could not be shown", e); Clear(); _style = null; }
    }
    /// <summary>
    /// The bar gets a strip of its own at the top, the dock one at the left side: so they cover no desktop icon, and new windows open next to
    /// them. What is only there while the mouse is at the edge needs none. A dock at the bottom needs one only when it always stays.
    /// </summary>
    void Reserve()
    {
        foreach (var s in _stages)
        {
            if (s.Bar != null && _style!.BarShow != "edge") s.Top = new(s.Screen, 1, (int)MathF.Round((float)((_style!.Bar switch { "strip" => 34, "corners" => 52, _ => 42 }) * s.Unit)), () => Soon(30));
            if (s.Dock != null && _style!.Dock == "side" && _style.DockShow != "edge") s.Side = new(s.Screen, 0, (int)(60 * s.Unit), () => Soon(30));
            if (s.Dock != null && _style!.Dock == "float" && _style.DockShow == "always") { s.Foot = new(s.Screen, 3, (int)(88 * s.Unit), () => Soon(30)); s.Dock.Refresh(); }
        }
    }
    /// <summary>
    /// "Full screen" shall mean the whole screen: a maximized window also gets the strips of bar and dock, which leave at the same moment. Windows
    /// itself ends it next to them. A program that does not want that keeps its size, and then the bar stays too.
    /// </summary>
    bool Grow(Stage s, DesktopWindow w)
    {
        if (!IsZoomed(w.Handle)) { _grown.Remove(w.Handle); return false; } bool up = s.Top != null && _style!.BarShow == "room", left = s.Side != null && _style!.DockShow == "room"; if (!up && !left) return false; var k = s.Work; int l = left ? s.Screen.Left : k.Left, t = up ? s.Screen.Top : k.Top; if (l == k.Left && t == k.Top || !w.Place.Like(k) || !GetWindowRect(w.Handle, out var r)) return false;
        var (tries, at) = _grown.GetValueOrDefault(w.Handle); if (Environment.TickCount64 - at > 10000) tries = 0; if (tries >= 3) return false; _grown[w.Handle] = (tries + 1, Environment.TickCount64); bool ok = SetWindowPos(w.Handle, 0, r.Left + l - k.Left, r.Top + t - k.Top, r.Width + k.Left - l, r.Height + k.Top - t, 0x4 | 0x10 | 0x200 | 0x4000);
        if (tries == 0) Log.Write($"Bar: {Reports.ScreenNow.ProgramOf(w.ProcessId)} is maximized and gets the whole screen{(ok ? "" : ", but Windows does not allow it")}"); Soon(120); return ok;
    }
    /// <summary>Another free area of the screen (a taskbar, our own strip). Only when the screens themselves have changed, everything is built again.</summary>
    void Area()
    {
        var now = Stage.All(); if (now.Count != _stages.Count || now.Zip(_stages).Any(p => p.First.Monitor != p.Second.Monitor || !p.First.Screen.Equals(p.Second.Screen))) { Log.Write($"Bar: screens changed, screens {_stages.Count} -> {now.Count}, rebuilding bars"); Build(); return; }
        foreach (var (a, b) in now.Zip(_stages)) b.Work = a.Work; Renew(); Look();
    }
    void Clear()
    {
        foreach (nuint t in new[] { TickTimer, LookTimer, FollowTimer, TagTimer, GlassTimer, AreaTimer, TouchTimer, TrayTimer }) KillTimer(_hwnd, t); _soon = long.MaxValue; DeregisterShellHookWindow(_hwnd); foreach (nint h in _hooks) UnhookWinEvent(h); _hooks.Clear(); if (_moves != 0) UnhookWinEvent(_moves); if (_trayMoves != 0) UnhookWinEvent(_trayMoves); _moves = _trayMoves = 0; _movesOf = 0;
        foreach (var s in _stages) s.Clear(); _facts?.Dispose(); _tagUp?.Dispose(); _tagDown?.Dispose(); _menuUp?.Dispose(); _menuDown?.Dispose(); _launcher?.Dispose(); (_facts, _tagUp, _tagDown, _menuUp, _menuDown, _launcher, Glass, _touch) = (null, null, null, null, null, null, null, null); _stages = []; _grown.Clear(); if (_taskbars != null && (!_own || _style is not { Empty: false })) { _taskbars.Dispose(); _taskbars = null; } Icons.Clear(); Game(false);
    }

    /// <summary>Who is in front, what is open, what is covered. Afterwards bar and dock are where they belong.</summary>
    void Look()
    {
        KillTimer(_hwnd, LookTimer); _soon = long.MaxValue; if (_style == null || _stages.Count == 0) return;
        nint front = GetForegroundWindow(); if (_o.Only is { } only) { GetWindowThreadProcessId(front, out uint pid); if (!only(pid)) front = 0; } nint home = front == 0 ? 0 : MonitorFromWindow(front, 0); var windows = WindowList.Read(_o.Only); Follow(front);
        GetCursorPos(out var mouse); if (Hand is { } hand) mouse = hand; bool low = _style.Dock == "float", shown = _canvas || _present; foreach (var s in _stages)
        {
            var mine = windows.Where(w => !w.Minimized && w.Place.Meets(s.Screen)).ToList(); var top = mine.Find(w => w.Monitor == s.Monitor); s.Full = home == s.Monitor && FullScreen(s, front) || top != null && FullScreen(s, top.Handle); bool grows = !s.Full && !_o.Hidden && !_canvas && top != null && Grow(s, top);
            bool Covered(RECT p) => grows || mine.Exists(w => w.Place.Left < p.Right - 3 && w.Place.Right > p.Left + 3 && w.Place.Top < p.Bottom - 3 && w.Place.Bottom > p.Top + 3); bool Stays(string how, RECT p) => how switch { "always" => true, "edge" => _present, _ => shown || !Covered(p) };
            if (s.Bar is { } bar)
            {
                bool menu = _menuDown is { IsOpen: true } && _menuDown.On == s; if (s.BarCalled && !menu && !bar.Sheets.Any(x => Near(x.Place, mouse, s, 1))) s.BarCalled = false; if (s.BarCalled) Soon(300);
                foreach (var x in bar.Sheets) x.Come(!s.Full && (s.BarCalled || menu || x.MouseInside || Stays(_style.BarShow, x.Place))); bar.Title(top?.Title ?? ""); bar.Look(); if (s.Above is { } e) { e.At(new() { Left = s.Screen.Left, Top = s.Screen.Top, Right = s.Screen.Right, Bottom = s.Screen.Top + 1 }); e.Back(); e.Come(!s.Full && bar.Sheets.Any(x => !x.Wanted)); if (e.Passing) Soon(150); }
            }
            if (s.Dock is { } dock)
            {
                dock.Update(windows, front); var d = dock.Place; bool menu = _menuUp is { IsOpen: true } && _menuUp.On == s, launch = low && _launcher is { IsOpen: true } l && l.At == s; if (s.DockCalled && !menu && !Near(d, mouse, s, low ? 2 : 0)) s.DockCalled = false; if (s.DockCalled) Soon(300);
                dock.Come(!s.Full && !launch && !(s.Main && Taskbar(s)) && (s.DockCalled || menu || dock.MouseInside || Stays(_style.DockShow, d)));
                if (s.Below is { } e) { e.At(low ? new() { Left = _own ? s.Screen.Left : d.Left, Top = s.Screen.Bottom - 1, Right = _own ? s.Screen.Right : d.Right, Bottom = s.Screen.Bottom } : new() { Left = s.Screen.Left, Top = d.Top, Right = s.Screen.Left + 1, Bottom = d.Bottom }); e.Back(); e.Come(!s.Full && !dock.Wanted); if (e.Passing) Soon(150); }
            }
        }
        Game(_stages.Any(s => s.Full && s.Monitor == home), front);
    }
    /// <summary>The mouse has come to an edge. Only when it stays there for a moment, something appears: whoever closes a window in the corner does not want the bar.</summary>
    void Touched(Stage s, bool low, bool on) { if (!on) { if (_touch is { } t && t.At == s && t.Low == low) { _touch = null; KillTimer(_hwnd, TouchTimer); } return; } if (_touch is { } now && now.At == s && now.Low == low) return; _touch = (s, low); SetTimer(_hwnd, TouchTimer, 250, 0); }
    void Call() { KillTimer(_hwnd, TouchTimer); if (_touch is not { } t || !_stages.Contains(t.At)) return; _touch = null; if (t.Low) t.At.DockCalled = true; else t.At.BarCalled = true; Look(); }
    /// <summary>The user wants the small icons of Windows: for them its own taskbar comes up, and goes again afterwards.</summary>
    internal void TrayIcons() { if (_taskbars != null) { _taskbars.Once(); SetTimer(_hwnd, TrayTimer, 400, 0); } Keys.Press(0x5B, 'B'); }
    void Game(bool on, nint h = 0) { if (_full == on) return; _full = on; if (h != 0 && GetWindowRect(h, out var r)) { GetWindowThreadProcessId(h, out uint pid); string program = Reports.ScreenNow.ProgramOf(pid); Log.Write($"Bar: full-screen window {(on ? "came to front" : "left")}, {program}, class {ClassOf(h)}, {r.Left},{r.Top} {r.Width}x{r.Height}"); } else Log.Write($"Bar: full-screen window {(on ? "came to front" : "left")}, rectangle unavailable"); _o.FullScreen(on); }
    /// <summary>The Windows taskbar hides itself on this PC and has just come up (Win key, or the mouse at the lower edge): two docks at once are one too many.</summary>
    bool Taskbar(Stage s) => _trayMoves != 0 && s.Work.Bottom == s.Screen.Bottom && FindWindow("Shell_TrayWnd", null) is var t && t != 0 && IsWindowVisible(t) && GetWindowRect(t, out var r) && r.Top > s.Screen.Top + 100 && r.Top < s.Screen.Bottom - 12;
    /// <summary>The mouse is on this piece, or between it and its edge of the screen (0 = left, 1 = top, 2 = bottom).</summary>
    static bool Near(RECT d, POINT p, Stage s, int edge)
    {
        int more = (int)(20 * s.Unit); return p.X >= (edge == 0 ? Math.Min(d.Left, s.Screen.Left) : d.Left) - more && p.X < d.Right + more && p.Y >= (edge == 1 ? Math.Min(d.Top, s.Screen.Top) : d.Top) - more && p.Y < (edge == 2 ? Math.Max(d.Bottom, s.Screen.Bottom) : d.Bottom) + more || edge != 0 && p.X >= s.Screen.Left && p.X < s.Screen.Right && (edge == 1 ? p.Y >= s.Screen.Top && p.Y <= s.Screen.Top + 2 : p.Y >= s.Screen.Bottom - 3 && p.Y < s.Screen.Bottom);
    }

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
        switch (what) { case 0x800B: if (hook == _trayMoves) { if (ClassOf(h) == "Shell_TrayWnd") Soon(60); } else if (h == GetForegroundWindow()) Soon(IsZoomed(h) ? 20u : 130u); break; case 0xA: SetTimer(_hwnd, FollowTimer, 110, 0); break; case 0xB: KillTimer(_hwnd, FollowTimer); Soon(20); break; default: Soon(40); break; }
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
            switch ((int)w & 0xFFFF) { case 4 or 0x8004: Soon(20); break; case 1 or 2 or 13 or 16: Soon(60); break; case 5: Soon(220); break; case 6: if (_style?.Bar == "strip" && l == GetForegroundWindow()) Soon(150); break; case 0x8006: foreach (var d in Docks) d.Call(l); break; }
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
                    case TouchTimer: Call(); break; case TrayTimer: if (_taskbars is not { Out: true }) { KillTimer(_hwnd, TrayTimer); _taskbars?.Hide(); } break;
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

    /// <summary>For tests: here the mouse is.</summary>
    internal static POINT? Hand;
    /// <summary>For tests: all pieces with their place, from below to above.</summary>
    internal IEnumerable<Sheet> Sheets => _stages.SelectMany(s => new Sheet?[] { s.Above, s.Below, s.Dock }).Concat(_stages.SelectMany(s => s.Bar?.Sheets ?? [])).Concat([_launcher, _tagUp, _tagDown, _menuUp, _menuDown]).OfType<Sheet>();
    internal void Pretend(Glass glass) { Glass = glass; ForgetGlass(); Redraw(); }
    internal (Bar? Bar, Dock? Dock) Pieces => (_stages.Count > 0 ? _stages[0].Bar : null, _stages.Count > 0 ? _stages[0].Dock : null); internal Launcher? Launcher => _launcher; internal IReadOnlyList<Stage> Stages => _stages;
    public void Dispose() { if (_one != this) return; _own = false; Clear(); Icons.Dispose(); Ink.Close(); DestroyWindow(_hwnd); _one = null; Queue.Clear(); }
}
