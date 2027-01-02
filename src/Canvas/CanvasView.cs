using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Canvas;

public enum Direction { Left, Right, Up, Down }

public sealed record CanvasOptions
{
    /// <summary>True: the desktop itself is an endless ground on which the windows lie. False: only the view of all windows, the real windows never move.</summary>
    public bool Endless { get; init; }
    /// <summary>All screens look at one ground, like one big window. False: every screen has a ground of its own.</summary>
    public bool Together { get; init; } = true;
    /// <summary>A new window lies next to the others instead of on top of them.</summary>
    public bool Beside { get; init; } = true;
    /// <summary>Dots on the ground while it moves.</summary>
    public bool Dots { get; init; }
    /// <summary>The desktop icons lie on the ground too and move with it.</summary>
    public bool Icons { get; init; }
    /// <summary>Down to this size (0.5 = half) a window can be used, not only looked at. 1 = only at real size.</summary>
    public double Range { get; init; } = .5;
    /// <summary>There is no graphics card (a virtual machine, a remote session): draw as little as possible.</summary>
    public bool Simple { get; init; }
    /// <summary>Here the places of the windows are noted, so that a crash never leaves one out of sight.</summary>
    public string? Folder { get; init; }
    public uint AccentBgr { get; init; } = 0x94BD9D;
    /// <summary>The color behind the wallpaper. It shines through when one looks from far away.</summary>
    public uint GroundBgr { get; init; } = 0x1A1816;
    /// <summary>1 = soft, 0.6 = quick, 0 = no movement.</summary>
    public double Speed { get; init; } = 1;
    public Action<string>? Log { get; init; }
    /// <summary>For tests: only the windows of these programs exist.</summary>
    public Func<uint, bool>? Only { get; init; }
    /// <summary>For tests: everything happens, but nothing is seen and no window is brought to the front.</summary>
    public bool Hidden { get; init; }
    /// <summary>For tests: this window is shown as the desktop.</summary>
    public nint Behind { get; init; }
    /// <summary>Called for every picture during a flight, with the seconds since the last one: so that others can move at the same time.</summary>
    public Action<double>? EachPicture { get; init; }
    /// <summary>Pixels at the edges of a screen that belong to the bar and the dock. The view of all windows leaves them free.</summary>
    public Func<nint, (int Left, int Top, int Bottom)> Room { get; init; } = _ => default;
}

/// <summary>The last movement: how many pictures per second, and the longest gap between two of them.</summary>
public sealed record CanvasStats(int Frames, double PicturesPerSecond, double WorstGapMs, int Windows);

/// <summary>
/// The desktop as an endless ground. Every screen looks at its own ground, on which the open windows lie side by side. The empty desktop can
/// be dragged, the wheel zooms, and a window that comes to the front comes into view. At real size every window is the real one. While
/// something moves or is small, live pictures of the windows cover the screen, exactly in the same place, and afterwards the real windows
/// stand where their pictures were. At rest all this costs nothing: Windows tells us when a window comes, goes or gets the focus.
/// Without the endless ground there is still the view of all windows. It moves no real window.
/// </summary>
public sealed class CanvasView : IDisposable
{
    const string CoverClass = "JarvisDesktop.Canvas", PaneClass = "JarvisDesktop.Ground", PeekClass = "JarvisDesktop.Peek", WatchClass = "JarvisDesktop.Watch"; const uint Jobs = 0x8001;
    const nuint RefreshTimer = 1, ArriveTimer = 2, FollowTimer = 3, BreatheTimer = 4, ScreensTimer = 5, DragTimer = 6, AreaTimer = 7;
    Reach? _reach; IconLayer? _icons; bool _armed, _picking, _fanRight, _mixed; POINT _still;
    static readonly WndProc Proc = Dispatch; static readonly uint ShellMessage = RegisterWindowMessage("SHELLHOOK"); static CanvasView? _one; static bool _registered;

    sealed class Press(Ground ground, nint window, Item? item, Peek? peek, int x, int y, bool middle) { public readonly Ground Ground = ground; public readonly nint Window = window; public readonly Item? Item = item; public readonly Peek? Peek = peek; public readonly bool Middle = middle; public int X = x, Y = y; public bool Moved; }

    CanvasOptions _o; readonly World _world; readonly nint _watch; readonly List<Cover> _open = []; readonly List<Pane> _panes = []; readonly List<nint> _quiet = []; readonly HashSet<Cover> _wide = [], _returning = []; Plates? _plates;
    readonly Dictionary<nint, (RECT Place, long Since)> _arriving = []; readonly ConcurrentQueue<Action> _jobs = new(); bool _live, _running, _redraw, _said, _iconsBusy; nint _previous, _wanted; Press? _down; (Pane Pane, long At)? _over; long _iconsAt, _mapAt;
    long _openedAt, _actionAt; int _allFrames, _slowFrames, _actionFrames, _actionSlow; double _slowestFrame, _actionSlowest; readonly List<(double T, int X, int Y)> _trail = []; readonly Stopwatch _clock = Stopwatch.StartNew(); readonly int _thread = Environment.CurrentManagedThreadId;

    public CanvasStats Stats { get; private set; } = new(0, 0, 0, 0);
    public bool IsOpen => _open.Count > 0;
    /// <summary>The windows are shown from further away, or that has ended.</summary>
    public event Action? Opened, Closed;
    /// <summary>The view rests again, maybe over another part of the ground.</summary>
    public event Action? Landed;
    public bool Flying => _running;
    /// <summary>Counts the movements. The app waits in them, so they are no sign that it hangs.</summary>
    public long Flights { get; private set; }
    public bool Endless => _live;
    double Flight => .30 * _o.Speed;

    public CanvasView(CanvasOptions options)
    {
        _one = this; _o = options with { Endless = false }; if (!_registered)
        {
            foreach (string name in new[] { CoverClass, PaneClass, PeekClass, WatchClass }) { var c = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Style = 8, Proc = Proc, Instance = GetModuleHandle(0), Name = name }; Log.Ok(RegisterClassEx(ref c) != 0, "View: register window class " + name); } _registered = true;      // 8: tell about double clicks
        }
        _watch = CreateWindowEx(ToolWindow | NoActivate, WatchClass, "", Popup, 0, 0, 0, 0, 0, 0, GetModuleHandle(0), 0); _world = new(options.Folder, options.Only); _world.Screens(); Options = options;
    }

    public CanvasOptions Options
    {
        get => _o;
        set
        {
            bool color = value.AccentBgr != _o.AccentBgr, other = value.Together != _o.Together && _live && value.Endless; if (value.Range != _o.Range) _reach?.Free(); _o = value; if (color && !IsOpen) { _plates?.Dispose(); _plates = null; if (_live && value.Endless) Warm(); }
            if (other) Stop(); if (value.Endless != _live) { if (value.Endless) Start(); else Stop(); } Layer();
        }
    }

    // ---- the endless ground: beginning and end

    void Start()
    {
        CloseNow(); _live = true; _world.Together = _o.Together; _world.Screens(); bool known = _world.Load(); _world.Read(true); Calm(); if (!_o.Hidden) IconLayer.Home();
        foreach (var g in _world.Grounds) { _panes.Add(new(PaneClass, g, _o.Hidden, Dragged)); if (known) Settle(g); }
        RegisterShellHookWindow(_watch); Warm(); _iconsAt = 0; if (!_o.Hidden) Icons(); Log.Write($"Ground: the desktop has no edges any more, {_world.Grounds.Sum(g => g.Present.Count)} windows on {_world.Areas.Count} screens{(_world.Areas.Count > 1 ? _o.Together ? ", one ground for all" : ", each with its own ground" : "")}{(_o.Simple ? ", drawn simply" : "")}{(known ? ", places of the last run" : "")}");
    }
    void Stop()
    {
        CloseNow(); foreach (nuint t in new[] { ArriveTimer, FollowTimer, BreatheTimer, DragTimer, AreaTimer }) KillTimer(_watch, t); _arriving.Clear(); DeregisterShellHookWindow(_watch); foreach (var p in _panes) p.Dispose(); _panes.Clear(); _over = null;
        _icons?.Dispose(); _icons = null; _world.Read(true); int n = _world.Gather(); _live = false; _plates?.Dispose(); _plates = null; _world.Grounds.Clear(); _world.Together = false; _world.Screens(); Log.Write($"Ground: the desktop is as large as the screen again, {n} windows moved back"); Landed?.Invoke();
    }
    /// <summary>Everything that takes time is made now, so that the next drag begins at once.</summary>
    void Warm() { _plates ??= new(_o.AccentBgr); _plates.Rest(_o.Simple ? [] : _world.Grounds.SelectMany(g => g.Present).Select(s => s.Place), _o.Dots); }
    List<Spot> Settle(Ground g) => g.Settle(_world.Beside(g), MakePeek);
    /// <summary>The desktop icons begin to move with the ground, or stay on the screen again. They belong to the ground of the main screen.</summary>
    void Layer()
    {
        bool want = _live && _o.Icons && (_o.Hidden || IconLayer.There); if (want == (_icons != null)) return; if (!want) { _icons!.Dispose(); _icons = null; } else if (Main is { } g) _icons = new(g, _o.Hidden); _iconsAt = 0; if (!_o.Hidden) Icons(); Log.Write($"Ground: the desktop icons {(_icons != null ? "move with it" : "stay on the screen")}");
    }
    Ground? Main => _world.At(0, 0);
    /// <summary>Windows is about to end: programs note where their window stands, so all of them come onto the screen first.</summary>
    public void SessionEnds() { if (_live) { CloseNow(); if (!_o.Hidden) IconLayer.Home(); _world.Read(true); _world.Gather(); } }
    /// <summary>Explorer has started again, with a new desktop.</summary>
    public void ExplorerBack() { foreach (var p in _panes) p.Down(); _iconsAt = 0; if (_icons != null && Main is { } g) _icons.Rest(g); }
    /// <summary>New windows without a place lie where they are. The view of all windows puts them side by side.</summary>
    void Calm()
    {
        foreach (var g in _world.Grounds)
        {
            if (_live) { foreach (var s in g.Present.Where(s => s.Fresh)) { s.Place = g.OnGround(s.Real); if (s.Minimized) s.Place = g.Room(s.Place, s); s.Fresh = false; } continue; }
            var front = g.Present.Find(s => !s.Minimized) ?? g.Present.FirstOrDefault(); if (front == null) continue; if (front.Fresh) { if (!g.Free(front.Place, front)) front.Place = g.Room(front.Place, front); front.Fresh = false; } var real = g.OnGround(front.Real); double dx = front.Place.X - real.X, dy = front.Place.Y - real.Y;
            foreach (var s in g.Present.Where(s => s.Fresh)) { s.Place = g.Room(s.Place.At(s.Place.X + dx, s.Place.Y + dy), s); s.Fresh = false; }
        }
    }
    Peek? MakePeek(Spot s, RECT part) { var g = _world.Grounds.Find(g => g.Present.Contains(s)); return g == null || part.Width < 4 || part.Height < 4 ? null : new(PeekClass, g, s, part, _o.Hidden); }

    // ---- what the user and the other parts of the app can ask for

    Cover? Of(Ground g) => _open.Find(s => s.Ground == g);
    /// <summary>A video or a presentation fills this screen.</summary>
    static Spot? Filling(Ground g, Part p) => g.Present.Find(s => !s.Minimized && !s.Under && s.Real.Meets(p.Area)) is { } top && FillsScreen(top.Key.Handle) ? top : null;
    static bool Filled(Ground g) => g.Parts.TrueForAll(p => Filling(g, p) != null);
    bool Blocked()
    {
        if (_o.Hidden) return false; nint front = GetForegroundWindow(); bool fills = FillsScreen(front); if (!fills && !FullScreenAppInFront()) return false;
        GetWindowThreadProcessId(front, out uint pid); _o.Log?.Invoke($"A full-screen program is in front, the canvas stays closed ({(fills ? "" : "Windows says so, in front is ")}{Reports.ScreenNow.ProgramOf(pid)}, {ClassOf(front)})"); return true;
    }
    /// <summary>The screen with the mouse, when it belongs to this ground.</summary>
    Part Here(Ground g) { if (!_o.Hidden && GetCursorPos(out var p) && _world.At(p.X, p.Y) == g) return g.On(p.X, p.Y); return g.Parts.Find(p => p.Area is { Left: 0, Top: 0 }) ?? g.Parts[0]; }

    public void Toggle()
    {
        if (_open.Exists(s => _wide.Contains(s) && !_returning.Contains(s) && s.Goal == null)) Back(); else if (IsOpen || !Blocked()) Overview();
    }
    /// <summary>Every screen shows all its windows.</summary>
    void Overview()
    {
        Look(); Mark(); _picking = true; foreach (var g in _world.Grounds.ToList()) { if (Of(g) == null && !_o.Hidden && Filled(g)) continue; if ((Of(g) ?? Begin(g)) is not { } s) return; s.Goal = null; _returning.Remove(s); Wide(s); var o = s.Overview(Here(g)); s.Camera.FlyTo(o.X, o.Y, o.Zoom, Flight); } Keys(); Run();
    }
    /// <summary>Back to real size, where we were before.</summary>
    void Back() { Mark(); foreach (var s in _open) Return(s); _down = null; Run(); }
    void Return(Cover s)
    {
        s.Goal = null; s.Hover = s.Selected = null; _returning.Add(s); Item? front = null; if (!_live) { front = s.Items.Find(i => i.Window.Handle == _previous) ?? s.Front; if (front != null) s.ToTop(front); } var r = s.Rest(front); s.Camera.FlyTo(r.X, r.Y, 1, Flight, .6);
    }

    /// <summary>From the window in front straight to the next one in that direction.</summary>
    public void Fly(Direction d)
    {
        if (!IsOpen && Blocked()) return; nint front = IsOpen ? _previous : GetForegroundWindow(); var s = _open.Find(c => c.Goal != null) ?? _open.Find(c => (c.Selected ?? c.Hover) != null) ?? _open.Find(c => c.Items.Exists(i => i.Window.Handle == front)) ?? _open.Find(c => c.Items.Count > 0);
        if (s == null) { Look(); var g = _world.Find(front)?.Ground ?? _world.Grounds.Find(g => g.Present.Exists(p => !p.Minimized)) ?? _world.Grounds.FirstOrDefault(); if (g == null) return; s = Of(g) ?? Begin(g); if (s == null) return; }
        Mark(); var from = s.Goal ?? s.Selected ?? s.Items.Find(i => i.Window.Handle == front) ?? s.Front; if (s.Next(from, d) is { } next) { Go(s, next, true); return; }
        double k = 40 * s.Scale / s.Camera.Zoom; if (!_wide.Contains(s)) s.Goal ??= from;                                                     // nothing there: a short push and back
        s.Camera.Nudge(d == Direction.Left ? -k : d == Direction.Right ? k : 0, d == Direction.Up ? -k : d == Direction.Down ? k : 0, Math.Max(.12, Flight * .7)); Run();
    }

    /// <summary>The user has chosen a window somewhere else (in the dock): fly to it. False when the view is closed or does not know it.</summary>
    public bool GoTo(nint window) { foreach (var s in _open) if (s.Items.Find(i => i.Window.Handle == window) is { } i) { Go(s, i); return true; } return false; }

    public void Close(bool animated) { if (!IsOpen) return; if (animated) Back(); else CloseNow(); }

    /// <param name="middle">True: it comes to the middle of the screen. False: if it was in view before, everything goes back to how it was.</param>
    void Go(Cover s, Item to, bool middle = false)
    {
        Mark(); _down = null; if (!_o.Hidden) ReleaseCapture(); _returning.Remove(s); s.Hover = s.Selected = null; if (to.Window.Minimized) Wake(to); s.ToTop(to); s.Goal = to; var g = s.Ground; (double X, double Y) r;
        if (!_live) r = s.Rest(to);
        else { var there = g.OnScreen(to.Spot.Place); var w = g.On(there).Work; var at = !middle && there.Left >= w.Left - 2 && there.Top >= w.Top - 2 && there.Right <= w.Right + 2 && there.Bottom <= w.Bottom + 2 ? (g.X, g.Y) : g.Show(to.Spot, true); r = (at.Item1 + g.Area.Width / 2.0, at.Item2 + g.Area.Height / 2.0); }
        s.Camera.FlyTo(r.X, r.Y, 1, Flight, .6); foreach (var o in _open) if (o != s) Return(o); Run();
    }
    /// <summary>A minimized window comes back now, without Windows' own animation, so that its picture is live when we arrive.</summary>
    void Wake(Item to)
    {
        Flag(to.Window.Handle, 3, true); _quiet.Add(to.Window.Handle); ShowWindowAsync(to.Window.Handle, 4); var old = to.Window; var awake = old with { Minimized = false }; awake.Owned.AddRange(old.Owned); to.Spot.Window = awake; to.Spot.Aside = false;
    }

    // ---- a screen gets its cover

    /// <summary>Reads the windows. New ones get a place at once.</summary>
    void Look() { _world.Read(_live); Calm(); }
    void Mark() { _actionAt = _clock.ElapsedMilliseconds; _actionFrames = _allFrames; _actionSlow = _slowFrames; _actionSlowest = 0; }

    /// <param name="above">A new window that lies above the cover.</param>
    /// <param name="prepare">Called before the first picture.</param>
    Cover? Begin(Ground g, nint above = 0, Action<Cover>? prepare = null)
    {
        try
        {
            long start = Stopwatch.GetTimestamp(); bool first = _open.Count == 0; if (first) { _openedAt = _clock.ElapsedMilliseconds; Mark(); _allFrames = _slowFrames = _actionFrames = _actionSlow = 0; _slowestFrame = 0; _previous = GetForegroundWindow(); }
            double Ms() => Stopwatch.GetElapsedTime(start).TotalMilliseconds; Look(); double read = Ms(); _plates ??= new(_o.AccentBgr); _plates.Ground(_o.GroundBgr); byte dim = Dim(); double plates = Ms(); var s = new Cover(CoverClass, g, _plates, dim, _live, above, _o.Behind, _o.Dots, _o.Simple, _o.GroundBgr, _icons != null && g == Main ? _icons : null) { Room = _o.Room }; double made = Ms(); _open.Add(s); prepare?.Invoke(s); s.Draw(); ShowWindow(s.Hwnd, 4); double drawn = Ms();
            if (above != 0) Log.Ok(SetWindowPos(s.Hwnd, above, 0, 0, 0, 0, 0x13), "View: place canvas below the new window"); else if (_live && !Filling(s)) s.High(); else { Log.Ok(SetWindowPos(s.Hwnd, -1, 0, 0, 0, 0, 0x13), "View: place canvas above normal windows"); Log.Ok(SetWindowPos(s.Hwnd, -2, 0, 0, 0, 0, 0x13), "View: place canvas below top bars"); }   // above all normal windows, below bars that are always on top
            if (_live) foreach (var p in g.Parts) if (Filling(g, p) is { } video) SetWindowPos(video.Key.Handle, 0, 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x200 | 0x4000);             // a video on another screen stays above the cover
            double placed = Ms(); DwmFlush(); if (!_o.Simple) DwmFlush(); if (!_o.Hidden) Flag(s.Hwnd, 13, false);                                                                     // everything is drawn: now show it, without a flicker
            if (!_live) { foreach (var i in s.Items) Log.Write($"View: window {Reports.ScreenNow.ProgramOf(i.Window.ProcessId)}, class {ClassOf(i.Window.Handle)}, {i.Window.Place.Width}x{i.Window.Place.Height}, screen {g.Area.Left},{g.Area.Top} {g.Area.Width}x{g.Area.Height}, minimized {i.Window.Minimized}"); Wide(s); }
            Log.Write($"View: screen {g.Area.Left},{g.Area.Top} covered, {s.Items.Count} windows, first picture in {Ms():0.0} ms (windows read {read:0.0}, plates {plates:0.0}, made {made:0.0}, drawn {drawn:0.0}, placed {placed:0.0}){(above != 0 ? ", below a new window" : "")}"); return s;
        }
        catch (Exception e) { Fail(e); return null; }
    }

    bool Filling(Cover s) => s.Ground.Parts.Exists(p => Filling(s.Ground, p) != null);
    byte _dim; long _dimAt = -60000;
    /// <summary>How bright a minimized window has to be drawn. Windows takes its time for the answer and it hardly ever changes, so it is asked once a minute.</summary>
    byte Dim() { if (_clock.ElapsedMilliseconds - _dimAt > 60000) { _dim = Hdr.MinimizedOpacity(); _dimAt = _clock.ElapsedMilliseconds; } return _dim; }

    /// <summary>From now on this screen is looked at from further away, until it comes back to real size.</summary>
    void Wide(Cover s)
    {
        if (!_wide.Add(s)) return; s.MoreDots(); if (_live) s.Spread(); if (!_live) Keys();
        if (_said) return; _said = true; SetTimer(_watch, RefreshTimer, 500, 0); Opened?.Invoke();
    }

    /// <summary>From further away the keys belong to the view: arrows, Enter and Esc. As long as the windows can be used, they belong to the window.</summary>
    void Keys() { if (_o.Hidden || _open.Count == 0 || _open.Exists(c => c.Hwnd == GetForegroundWindow())) return; SetForegroundWindow((_open.Find(c => c.Items.Exists(i => i.Window.Handle == _previous)) ?? _open[0]).Hwnd); }

    /// <summary>It stands still at real size and nobody holds it: the real windows can take over.</summary>
    bool Ready(Cover s) => !s.Busy && _down?.Ground != s.Ground && s.Camera.Zoom > .9995;

    /// <summary>One step for every new picture of the screen, and nothing at all once everything stands still.</summary>
    void Run()
    {
        _redraw = true; if (_running || !IsOpen) return; if (_reach is { Active: true }) _reach.Free();
        _running = true; Flights++; bool travelled = false; int frames = 0, quick = 0, slow = 0, windows = 0; double last = -1, worst = 0, begin = _clock.Elapsed.TotalSeconds; foreach (var s in _open) s.HideLabel();
        try
        {
            while (IsOpen && (_redraw || _open.Exists(s => s.Busy || Ready(s))))
            {
                double now = _clock.Elapsed.TotalSeconds, gap = last < 0 ? 1 / 120.0 : now - last; if (last >= 0) worst = Math.Max(worst, gap); _actionSlowest = Math.Max(_actionSlowest, gap * 1000); if (gap * 1000 > 20) slow++; last = now; _redraw = false; travelled |= _open.Exists(s => s.Camera.Moving) || _down is { Moved: true }; windows = Math.Max(windows, _open.Sum(s => s.Items.Count));
                foreach (var s in _open.ToList())
                {
                    bool held = _down is { Moved: true } d && d.Ground == s.Ground; s.Step(Math.Min(gap, .05), held); s.Draw();
                    if (s.JustStopped && !held && s.Goal == null && !_returning.Contains(s) && s.Above == 0) s.ReturnIfLost(Math.Max(.2, Flight));
                }
                if (_live) foreach (var s in _open.Where(Ready).ToList()) { Land(s); last = _clock.Elapsed.TotalSeconds; } else if (_open.TrueForAll(Ready)) foreach (var s in _open.ToList()) Land(s);
                _o.EachPicture?.Invoke(Math.Min(gap, .05)); DwmFlush(); frames++; quick = _clock.Elapsed.TotalSeconds - now < .001 ? quick + 1 : 0; if (quick > 12) Thread.Sleep(1);   // many at once: Windows does not draw now (screen off), so do not spin. A single quick answer is normal, and a pause there would be seen (Sleep takes up to 15 ms)
                while (PeekMessage(out var m, 0, 0, 0, 1)) { if (m.Message == 0x12) { PostQuitMessage((int)m.W); CloseNow(); return; } TranslateMessage(ref m); DispatchMessage(ref m); }
            }
        }
        catch (Exception e) { Fail(e); return; }
        finally { _running = false; }
        double time = _clock.Elapsed.TotalSeconds - begin; if (frames > 5) Stats = new(frames, Math.Round(frames / time, 1), Math.Round(worst * 1000, 1), windows); _allFrames += frames; _slowFrames += slow; _slowestFrame = Math.Max(_slowestFrame, worst * 1000);
        foreach (var s in _open) s.ShowLabel(); if (IsOpen && _live) { SetTimer(_watch, BreatheTimer, 300, 0); if (travelled) { _armed = false; GetCursorPos(out _still); } if (_open.Exists(s => _wide.Contains(s) && s.Camera.Zoom < Math.Max(_o.Range, .01) - .001)) Keys(); } if (!IsOpen) LogView();
    }

    /// <summary>The picture has arrived: the real windows go exactly there, the chosen one to the front, and the cover vanishes unseen.</summary>
    void Land(Cover s)
    {
        var g = s.Ground; nint goal = s.Goal?.Window.Handle ?? 0; int moved = 0; double waited = 0;
        if (_live)
        {
            (g.X, g.Y) = s.Corner; if (s.Goal is { } to && _quiet.Contains(goal) && DwmGetWindowRect(goal, 9, out var now, 16) == 0) { to.Spot.Real = now; to.Spot.Place = to.Spot.Place with { Width = now.Width, Height = now.Height }; }
            if (_mixed) Restack(s); var list = Settle(g); moved = list.Count; if (_icons != null && g == Main) Holes(_icons.Rest(g)); if (goal != 0) Front(goal); waited = World.Arrived(list); if (goal == 0) Focus(g, GetForegroundWindow() == s.Hwnd);
        }
        else Front(goal != 0 ? goal : _previous);
        for (int i = _o.Simple ? 1 : 0; i < 3; i++) DwmFlush(); Remove(s); s.Dispose(); if (_live) Log.Write($"Ground: rests at {g.X:0},{g.Y:0} on screen {g.Area.Left},{g.Area.Top}, {moved} windows moved, waited {waited:0.0} ms, {g.Peeks.Count} at the edge{(goal != 0 ? ", with a window chosen" : "")}"); if (!IsOpen) Done();
    }
    void Front(nint h) { if (!_o.Hidden && IsWindow(h) && !IsIconic(h)) SetForegroundWindow(h); }
    /// <summary>The window with the keyboard must be one that can be seen. If the view has left it behind, another one gets it.</summary>
    void Focus(Ground g, bool ours)
    {
        if (_o.Hidden || _open.Count > 1) return; var active = _world.Find(GetForegroundWindow()); if (!ours && (active is not { } a || a.Ground != g || g.Seen(a.Spot) > .15)) return;
        if (_world.Find(_previous) is { } before && before.Ground.Seen(before.Spot) > .3) { Front(_previous); return; } var best = g.Present.Find(s => g.Seen(s) > .4); if (best != null) Front(best.Key.Handle); else SetForegroundWindow(GetShellWindow());
    }
    /// <summary>While somebody worked in small windows, these came to the front. Now the order is that of the pictures again.</summary>
    void Restack(Cover s) { _mixed = false; nint after = LowestOnTop(); if (_o.Hidden) return; foreach (var i in Enumerable.Reverse(s.Items)) if (!i.Window.Minimized && !i.Spot.Stuck) { SetWindowPos(i.Window.Handle, after, 0, 0, 0, 0, 0x1 | 0x2 | 0x10 | 0x4000); after = i.Window.Handle; } }
    void Remove(Cover s) { _open.Remove(s); _wide.Remove(s); _returning.Remove(s); }

    /// <summary>All screens rest again.</summary>
    void Done()
    {
        _reach?.Dispose(); _reach = null; _picking = _mixed = false; if (_live) Warm(); else { _plates?.Dispose(); _plates = null; } _down = null; KillTimer(_watch, RefreshTimer); KillTimer(_watch, BreatheTimer); foreach (var h in _quiet) Flag(h, 3, false); _quiet.Clear();
        if (_live) _world.Save(); if (_said) { _said = false; Closed?.Invoke(); } Landed?.Invoke();
    }
    void LogAction(string action) => Log.Write($"View: {action} ended, duration {_clock.ElapsedMilliseconds - _actionAt} ms, frames {_allFrames - _actionFrames}, slower than 20 ms {_slowFrames - _actionSlow}, slowest {_actionSlowest:0.0} ms");
    void LogView() => Log.Write($"View: closed after {_clock.ElapsedMilliseconds - _openedAt} ms, frames {_allFrames}, slower than 20 ms {_slowFrames}, slowest {_slowestFrame:0.0} ms");

    /// <summary>Without a flight: the covers go, and the real windows stand where the view rested before.</summary>
    void CloseNow()
    {
        if (!IsOpen) return; var old = _open.ToList(); _reach?.Free(); if (_live) foreach (var s in old) if (_world.Grounds.Contains(s.Ground)) { World.Arrived(Settle(s.Ground), 120); if (_icons != null && s.Ground == Main) Holes(_icons.Rest(s.Ground)); }
        _open.Clear(); _wide.Clear(); _returning.Clear(); foreach (var s in old) s.Dispose(); Log.Write("View: closed at once"); Done();
    }

    /// <summary>Something went wrong: write it down and take the canvas away, so that nobody sits in front of a stuck screen.</summary>
    void Fail(Exception e) { Log.Error("View: canvas action failed", e); _o.Log?.Invoke("Closed after an error: " + e); try { CloseNow(); } catch (Exception x) { Log.Error("View: closing failed", x); _o.Log?.Invoke("Closing failed too: " + x.Message); foreach (var s in _open.ToList()) { Remove(s); s.Dispose(); } } }

    /// <summary>Windows that were closed, opened or renamed while the view is open.</summary>
    void Refresh()
    {
        if (_down != null || _running || _reach is { Busy: true } || _open.Exists(s => s.Goal != null || _returning.Contains(s))) return; if (_reach?.Spot is { } used && FillsScreen(used.Key.Handle)) { CloseNow(); return; } Fan(); _world.Read(_live); if (!_live) Calm(); bool changed = false; foreach (var s in _open) { changed |= s.Sync(); s.Draw(); } if (changed) { _reach?.Free(); Run(); }
    }
    /// <summary>From further away all windows shall stay alive. A browser stops drawing when its window is off the screen or fully covered. So, unseen below the cover, all real windows stand like a fan: of each one a little can be seen.</summary>
    void Breathe() { KillTimer(_watch, BreatheTimer); if (!_live || _running) return; foreach (var s in _open) if (_wide.Contains(s) && s.Goal == null && !_returning.Contains(s) && s.Ground.Fan(_fanRight = false, _reach?.Spot) is > 0 and var n) Log.Write($"Ground: {n} windows below the cover, so that their pictures stay live"); Fan(); }
    /// <summary>The window in use may cover the fan. Then the fan moves to the other edge.</summary>
    void Fan()
    {
        if (_reach?.Spot is not { } s || _world.Find(s.Key.Handle) is not { } f || !GetWindowRect(s.Key.Handle, out var r)) return; int l = f.Ground.Parts.Min(p => p.Area.Left), right = f.Ground.Parts.Max(p => p.Area.Right); bool left = r.Left <= l + 8 && r.Right > l + 40, other = r.Right >= right - 8 && r.Left < right - 40;
        if (_fanRight ? other && !left : left && !other) { _fanRight = !_fanRight; f.Ground.Fan(_fanRight, s); }
    }

    // ---- what Windows tells us

    static nint Dispatch(nint h, uint m, nint w, nint l)
    {
        if (_one is { } v) try { if (v.Handle(h, m, w, l) is { } done) return done; } catch (Exception e) { v.Fail(e); }
        return DefWindowProc(h, m, w, l);
    }
    nint? Handle(nint h, uint m, nint w, nint l)
    {
        if (h == _watch) return OnWatch(m, w, l); if (_open.Find(c => c.Hwnd == h) is { } s) return OnCover(s, m, w, l); if (_panes.Find(p => p.Hwnd == h) is { } pane) return OnPane(pane, m, w, l);
        if (m is 0x21 or 0x20 or >= 0x200 and <= 0x20A) foreach (var g in _world.Grounds) if (g.Peeks.Find(p => p.Hwnd == h) is { } peek) return OnPeek(peek, m, w, l); return null;
    }

    nint? OnWatch(uint m, nint w, nint l)
    {
        if (m == ShellMessage && _live) { switch ((int)w & 0xFFFF) { case 1: Expect(l); break; case 4 or 0x8004: if (l != 0) { _wanted = l; SetTimer(_watch, FollowTimer, 30, 0); } break; } return 0; }
        switch (m)
        {
            case Jobs: while (_jobs.TryDequeue(out var job)) job(); return 0;
            case Reach.Left: _reach?.Free(); return 0;
            case Reach.Above: if (_reach?.Spot is { } at && !_reach.Ask() && _open.Find(c => c.Items.Exists(i => i.Spot == at)) is { } c && GetCursorPos(out var q)) Moved(c.Ground, q.X - c.Area.Left, q.Y - c.Area.Top); return 0;
            case Reach.Pressed: { int px = (int)w, py = (int)l; if (_reach == null || _reach.Press(px, py) || _open.Find(c => px >= c.Area.Left && px < c.Area.Right && py >= c.Area.Top && py < c.Area.Bottom) is not { } k) return 0; OnCover(k, 0x201, 1, (py - k.Area.Top & 0xFFFF) << 16 | px - k.Area.Left & 0xFFFF); if (GetAsyncKeyState(1) >= 0) Released(px - k.Area.Left, py - k.Area.Top); return 0; }
            case 0x1A when w == 0x2F && _live: SetTimer(_watch, AreaTimer, 400, 0); return null;                                           // the free area of a screen is another one
            case 0x7E: CloseNow(); SetTimer(_watch, ScreensTimer, 1200, 0); return 0;                                                          // other screens: Windows moves windows around now, look again when it has finished
            case 0x113:
                switch ((nuint)w)
                {
                    case RefreshTimer: Refresh(); break; case ArriveTimer: Arriving(); break; case FollowTimer: Follow(); break; case BreatheTimer: Breathe(); break; case ScreensTimer: NewScreens(); break; case DragTimer: Dropped(); break; case AreaTimer: NewArea(); break;
                }
                return 0;
        }
        return null;
    }
    /// <summary>The strip of our bar has come or gone, or the taskbar. Windows fits every maximized window into the free area then, also those that wait outside. They go to their places again.</summary>
    void NewArea()
    {
        KillTimer(_watch, AreaTimer); if (!_live) return; if (IsOpen || _down != null) { SetTimer(_watch, AreaTimer, 400, 0); return; } _world.Read(true); if (!_world.Untidy) return; _world.Untidy = false; int n = 0; foreach (var g in _world.Grounds) { var moved = Settle(g); n += moved.Count; World.Arrived(moved, 120); } if (_icons != null && Main is { } m) Holes(_icons.Rest(m));
        Log.Write($"Ground: another free area of the screen, {n} windows back to their places"); _world.Save(); Landed?.Invoke();
    }
    void NewScreens()
    {
        KillTimer(_watch, ScreensTimer); CloseNow(); foreach (var p in _panes) p.Dispose(); _panes.Clear(); _over = null; _world.Screens(); if (!_live) return; Look();
        foreach (var g in _world.Grounds) { _panes.Add(new(PaneClass, g, _o.Hidden, Dragged)); Settle(g); } _iconsAt = 0; if (_icons != null && Main is { } m) Holes(_icons.Rest(m)); Log.Write($"Ground: other screens, now {string.Join(" and ", _world.Areas.Select(a => $"{a.Width}x{a.Height} at {a.Left},{a.Top}"))}"); _world.Save(); Landed?.Invoke();
    }

    // ---- a window comes to the front, or a new one opens

    /// <summary>The window that has the keyboard now has to be in view. If only a corner of it can be seen, or nothing, the ground glides there.</summary>
    void Follow()
    {
        KillTimer(_watch, FollowTimer); nint h = _wanted; if (!_live || h == 0 || !_o.Hidden && h != GetForegroundWindow() || FillsScreen(h)) return;
        if (_down != null || !_o.Hidden && (GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0)) { SetTimer(_watch, FollowTimer, 60, 0); return; }                 // first the click has to end, or the window would run away under the mouse
        if (_reach?.Holds(h) == true) { _wanted = 0; foreach (var c in _open) if (c.Items.Find(i => i.Window.Handle == h) is { } used) { c.ToTop(used); c.Draw(); } return; } _wanted = 0; _world.Read(true); if (_world.Find(h) is not { } f) return; if (f.Spot.Fresh) { if (!_arriving.ContainsKey(h)) Expect(h); return; }
        if (Of(f.Ground) is { } s) { if (s.Goal?.Window.Handle != h && s.Items.Find(i => i.Spot == f.Spot) is { } i) Go(s, i); return; } double seen = f.Ground.Seen(f.Spot); if (seen >= .85) return;
        var to = f.Ground.Show(f.Spot, seen < .3); if (to.X == f.Ground.X && to.Y == f.Ground.Y) return; Log.Write($"Ground: the window in front ({Reports.ScreenNow.ProgramOf(f.Spot.Key.ProcessId)}) is {seen:0%} in view, gliding there"); Glide(f.Ground, to.X, to.Y, 0);
    }

    /// <summary>A window has opened. Programs often move it once more in the first moment, so it gets its place when it stands still.</summary>
    void Expect(nint h) { _arriving[h] = (default, _clock.ElapsedMilliseconds); SetTimer(_watch, ArriveTimer, 60, 0); }
    void Arriving()
    {
        foreach (var (h, a) in _arriving.ToList())
        {
            if (!IsWindow(h) || _clock.ElapsedMilliseconds - a.Since > 3000) { _arriving.Remove(h); continue; } if (!IsWindowVisible(h) || _o.Only == null && DwmGetWindowAttribute(h, 14, out int cloaked, 4) == 0 && cloaked != 0 || DwmGetWindowRect(h, 9, out var r, 16) != 0) continue;
            if (!r.Equals(a.Place) || _down != null) { _arriving[h] = (r, a.Since); continue; } _arriving.Remove(h); Arrive(h);
        }
        if (_arriving.Count == 0) KillTimer(_watch, ArriveTimer);
    }
    /// <summary>
    /// A new window stays where it has opened, and the ground glides below it until there is a free place for it: so the others make room. A
    /// window from the dock comes back to its old place in the same way. Small ones that cannot change their size (questions, tools) stay on top.
    /// </summary>
    void Arrive(nint h)
    {
        _world.Read(true); if (_world.Find(h) is not { } f || !f.Spot.Fresh) return; var (g, s) = f; var real = g.OnGround(s.Real); var old = s.Place with { Width = real.Width, Height = real.Height }; bool stays = !_o.Beside || (GetWindowLongPtr(h, -16) & 0x50000) == 0 || Filling(g, g.On(s.Real)) != null || old.Equals(real) && s.Back, several = g.Parts.Count > 1;
        double x = g.X, y = g.Y, dx = 0, dy = 0; List<Spot> group = []; if (stays || several) s.Place = real; else { s.Place = g.Free(old, s) ? old : g.Room(real, s); x += s.Place.X - real.X; y += s.Place.Y - real.Y; } s.Fresh = s.Back = false; if (several && !stays) (group, dx, dy) = Aside(g, s);
        Log.Write($"Ground: new window {Reports.ScreenNow.ProgramOf(s.Key.ProcessId)}, class {ClassOf(h)}, {s.Real.Width}x{s.Real.Height}, {(stays ? "stays on top" : group.Count > 0 ? $"{group.Count} windows on its screen make room: {dx:0},{dy:0}" : x == g.X && y == g.Y ? "has a free place" : $"the ground makes room: {x - g.X:0},{y - g.Y:0}")}");
        void Glides(Cover c) { foreach (var i in c.Items) if (group.Contains(i.Spot)) { i.OffX -= dx; i.OffY -= dy; } }
        if (Of(g) is { } c) { _picking = false; c.Sync(); Glides(c); c.Above = h; if (c.Items.Find(i => i.Spot == s) is { } me) me.Put(default, false, false, 0, 0, 1); if (!_o.Hidden) SetWindowPos(c.Hwnd, h, 0, 0, 0, 0, 0x13); foreach (var o in _open) if (o != c) Return(o); c.Goal = null; _returning.Add(c); c.Camera.FlyTo(x + g.Area.Width / 2.0, y + g.Area.Height / 2.0, 1, Flight); Run(); return; }
        if (x != g.X || y != g.Y) { Glide(g, x, y, h); return; } if (group.Count == 0) { if (!_o.Simple) _plates?.Shade((int)s.Place.Width, (int)s.Place.Height); return; }
        if (_o.Speed > 0 && Begin(g, h, Glides) != null) { Run(); return; } World.Arrived(Settle(g), 60); _world.Save(); Landed?.Invoke();
    }
    /// <summary>
    /// Several screens look at this ground. When the whole ground glided for a new window, the other screens would move too, although nothing
    /// has happened there. So only the windows that are in view on its own screen make room, all together, and keep their order among each other.
    /// </summary>
    static (List<Spot> Group, double X, double Y) Aside(Ground g, Spot s)
    {
        nint on = g.On(s.Real).Monitor; var group = g.Present.Where(o => o != s && !o.Minimized && !o.Fixed && !o.Stuck && !o.Fresh && g.OnScreen(o.Place) is var r && g.Meets(r) && g.On(r).Monitor == on).ToList(); if (!group.Exists(o => o.Place.Near(s.Place, -2))) return ([], 0, 0);
        var all = group.Select(o => o.Place).ToList(); double l = all.Min(r => r.X), t = all.Min(r => r.Y); var box = new Layout.Rect(l, t, all.Max(r => r.Right) - l, all.Max(r => r.Bottom) - t); var to = Layout.Room(box, [.. g.Present.Where(o => o != s && !group.Contains(o) && !o.Fixed && !o.Fresh).Select(o => o.Place), s.Place], Layout.Gap * g.Scale);
        foreach (var o in group) o.Place = o.Place.At(o.Place.X + to.X - l, o.Place.Y + to.Y - t); return (group, to.X - l, to.Y - t);
    }
    /// <summary>The view goes to another part of the ground, at real size.</summary>
    void Glide(Ground g, double x, double y, nint above)
    {
        bool unseen = _o.Speed <= 0 || above != 0 && DwmGetWindowRect(above, 9, out var r, 16) == 0 && g.Parts.TrueForAll(p => r.Left <= p.Work.Left && r.Top <= p.Work.Top && r.Right >= p.Work.Right && r.Bottom >= p.Work.Bottom);
        if (unseen || Begin(g, above) is not { } s) { (g.X, g.Y) = (x, y); World.Arrived(Settle(g), 60); if (_icons != null && g == Main) Holes(_icons.Rest(g)); _world.Save(); Landed?.Invoke(); return; }
        s.Camera.FlyTo(x + g.Area.Width / 2.0, y + g.Area.Height / 2.0, 1, Flight * 1.15); Run();
    }

    // ---- the mouse. The empty desktop (pane) and the cover are equally large, so both speak of the same points

    nint? OnPane(Pane p, uint m, nint w, nint l)
    {
        int x = (short)(l & 0xFFFF), y = (short)(l >> 16 & 0xFFFF);
        switch (m)
        {
            case 0x46: Pane.KeepLow(l); return 0;
            case 0x21: return 3;                                                                                                               // a click does not make it the active window
            case 0x20: SetCursor(LoadCursor(0, _down is { Moved: true } ? 32646 : 32512)); return 1;
            case 0x200: if (_down == null && !_o.Hidden) Over(p); Moved(p.Ground, x, y); return 0;
            case 0x2A3: _over = null; return 0;
            case 0x201 or 0x207: Hold(p.Ground, p.Hwnd, null, null, x, y, m == 0x207); return 0;
            case 0x202 or 0x208: Released(x, y); return 0;
            case 0x203: Overview(); return 0;
            case 0x204: return 0; case 0x205: Desktop(p.Ground, x, y, true); return 0;
            case 0x215: if (_down?.Window == p.Hwnd) Released(_down.X, _down.Y); return 0;
            case 0x20A: Wheel(p.Ground, w, l); return 0;
        }
        return null;
    }
    nint? OnPeek(Peek p, uint m, nint w, nint l)
    {
        int x = (short)(l & 0xFFFF) + p.Part.Left - p.Ground.Area.Left, y = (short)(l >> 16 & 0xFFFF) + p.Part.Top - p.Ground.Area.Top;
        switch (m) { case 0x21: return 3; case 0x20: SetCursor(LoadCursor(0, _down is { Moved: true } ? 32646 : 32649)); return 1; case 0x200: Moved(p.Ground, x, y); return 0; case 0x201 or 0x203 or 0x207: Hold(p.Ground, p.Hwnd, null, p, x, y, m == 0x207); return 0; case 0x202 or 0x208: Released(x, y); return 0; case 0x20A: Wheel(p.Ground, w, l); return 0; }
        return null;
    }
    nint? OnCover(Cover s, uint m, nint w, nint l)
    {
        int x = (short)(l & 0xFFFF), y = (short)(l >> 16 & 0xFFFF);
        switch (m)
        {
            case 0x06 when (w & 0xFFFF) == 0 && !_live: if (!_running && !_open.Exists(c => c.Hwnd == l)) CloseNow(); return 0;                 // another program took over
            case 0x10: CloseNow(); return 0;                                                                                                   // Windows wants it closed
            case 0x14: var all = new RECT { Right = s.Area.Width, Bottom = s.Area.Height }; nint brush = CreateSolidBrush(_o.GroundBgr); FillRect(w, ref all, brush); DeleteObject(brush); return 1;
            case 0x20: SetCursor(LoadCursor(0, _down is { Moved: true } ? 32646 : s.Hover != null && _wide.Contains(s) ? 32649 : 32512)); return 1;
            case 0x21 when _live: return 3;
            case 0x200: Moved(s.Ground, x, y); return 0;
            case 0x2A3: if (_down == null && s.Hover != null) { s.Hover = null; Run(); } return 0;
            case 0x203 when s.At(x, y) == null && _wide.Contains(s): var at = s.Camera.ToCanvas(x, y); Mark(); s.Goal = null; _returning.Add(s); if (_live) s.Camera.FlyTo(at.X - x + s.Area.Width / 2.0, at.Y - y + s.Area.Height / 2.0, 1, Flight, .6); else Return(s); foreach (var o in _open) if (o != s) Return(o); Run(); return 0;   // this place, at real size
            case 0x201 or 0x203 when s.At(x, y) is { } small && Into(s, small, x, y): return 0;
            case 0x201 or 0x203 or 0x207 when m != 0x207 || s.At(x, y) == null: Mark(); s.Camera.Hold(); s.Goal = null; _returning.Remove(s); Hold(s.Ground, s.Hwnd, _wide.Contains(s) ? s.At(x, y) : null, null, x, y, m == 0x207); return 0;
            case 0x202: Released(x, y); return 0;
            case 0x208: if (_down is { Middle: true }) Released(x, y); else if (_wide.Contains(s) && s.At(x, y) is { } gone) PostMessage(gone.Window.Handle, 0x10, 0, 0); return 0;   // middle click: ask the program to close this window
            case 0x215: if (_down?.Window == s.Hwnd) { if (_down.Moved) Released(_down.X, _down.Y); else _down = null; } return 0;
            case 0x20A: Wheel(s.Ground, w, l); return 0;
            case 0x100: return Key(s, (int)w);
        }
        return null;
    }

    void Hold(Ground g, nint window, Item? item, Peek? peek, int x, int y, bool middle) { _trail.Clear(); _down = new(g, window, item, peek, x, y, middle); if (!_o.Hidden) SetCapture(window); }

    void Moved(Ground g, int x, int y)
    {
        if (_down is not { } d)
        {
            if (Of(g) is not { } at || !_wide.Contains(at)) return; if (!_armed) _armed = Math.Abs(x + at.Area.Left - _still.X) + Math.Abs(y + at.Area.Top - _still.Y) > 4; var i = at.At(x, y); if (i != null && Use(at, i, x, y)) return; if (i == at.Hover) return;
            foreach (var o in _open) o.Hover = null; at.Hover = i; var t = new TRACKMOUSEEVENT { Size = 24, Flags = 2, Hwnd = at.Hwnd }; if (!_o.Hidden) TrackMouseEvent(ref t); Run(); return;
        }
        _trail.Add((GetMessageTime() / 1000.0, x, y)); if (!d.Moved && Math.Abs(x - d.X) + Math.Abs(y - d.Y) < 5 * d.Ground.Scale) return;
        if ((Of(d.Ground) ?? Begin(d.Ground)) is not { } s) { _down = null; return; }                                                          // the first movement: the cover comes, unseen
        if (!d.Moved && d.Item != null) s.ToTop(d.Item);
        if (d.Item == null) s.Camera.Drag(x - d.X, y - d.Y); else { var p = d.Item.Place; d.Item.Spot.Place = p.At(p.X + (x - d.X) / s.Camera.Zoom, p.Y + (y - d.Y) / s.Camera.Zoom); d.Item.Spot.Touched = true; }
        (d.X, d.Y, d.Moved) = (x, y, true); Run();
    }

    /// <summary>The mouse is over a window that is not too small: from now on it belongs to this window. Not right after a flight, when the mouse has not moved yet, or turning the wheel would end in the first window that comes by. And not while all windows are shown to choose one.</summary>
    readonly Dictionary<nint, long> _slow = [];                                                                                        // a program that hardly answers is not asked again with every movement of the mouse
    bool Use(Cover s, Item i, int x, int y)
    {
        double z = s.Camera.Zoom; if (!_live || _running || _picking || !_armed || z < _o.Range - .001 || z > .9995 || i.Window.Minimized || i.Spot.Stuck || i.Gliding || s.Goal != null || s.Above != 0 || _returning.Contains(s) || Filling(s) || s.Ground.Parts.Exists(p => p.Scale != s.Scale)) return false;
        if (_slow.TryGetValue(i.Window.Handle, out long until) && _clock.ElapsedMilliseconds < until) return false; bool first = _reach == null; _reach ??= new(_watch, _o.Hidden); long began = _clock.ElapsedMilliseconds; bool taken = _reach.Take(s, i, x + s.Area.Left, y + s.Area.Top); if (_clock.ElapsedMilliseconds - began > 45) _slow[i.Window.Handle] = _clock.ElapsedMilliseconds + 3000; if (!taken) return false; _mixed = true; if (s.Hover != null) { s.Hover = null; s.Draw(); } s.HideLabel(); Fan(); if (first) Log.Write($"Ground: {Reports.ScreenNow.ProgramOf(i.Window.ProcessId)} can be used at {z:0%}"); return true;
    }

    /// <summary>A click right after a flight, before the mouse has moved: it is meant for the window below it too.</summary>
    bool Into(Cover s, Item i, int x, int y) { if (_armed) return false; _armed = true; return Use(s, i, x, y) && _reach!.Press(x + s.Area.Left, y + s.Area.Top); }

    void Released(int x, int y)
    {
        if (_down is not { } d) return; _down = null; if (!_o.Hidden) ReleaseCapture(); var s = Of(d.Ground);
        if (!d.Moved)
        {
            if (s != null) { if (d.Item != null) Go(s, d.Item); else Run(); return; } if (d.Peek is { } p) { var to = d.Ground.Show(p.Spot, false); _wanted = 0; Front(p.Spot.Key.Handle); Glide(d.Ground, to.X, to.Y, 0); return; }
            if (!d.Middle) Desktop(d.Ground, x, y, false); return;
        }
        if (s == null) return; if (d.Item != null) { if (_live) Carry(s, d.Item, x, y); Run(); LogAction("window drag"); return; }
        double now = GetMessageTime() / 1000.0; var recent = _trail.Where(t => now - t.T < .09).ToList();                                       // the speed of the last moment decides how far it glides. The time of the message counts, not of our answer: while the cover comes, messages have to wait
        if (recent.Count > 1 && now - recent[0].T > .004 && _o.Speed > 0) s.Camera.Release((x - recent[0].X) / (now - recent[0].T), (y - recent[0].Y) / (now - recent[0].T));
        if (!s.Camera.Moving) s.ReturnIfLost(Math.Max(.2, Flight)); Run(); if (_said) LogAction("view drag");
    }
    /// <summary>A window was dropped over another screen: from now on it lies on the ground there.</summary>
    void Carry(Cover from, Item i, int x, int y)
    {
        int px = from.Area.Left + x, py = from.Area.Top + y; var to = _open.Find(c => c != from && px >= c.Area.Left && px < c.Area.Right && py >= c.Area.Top && py < c.Area.Bottom); if (to == null) return; var hand = from.Camera.ToCanvas(x, y); var at = to.Camera.ToCanvas(px - to.Area.Left, py - to.Area.Top); var s = i.Spot;
        s.Place = s.Place.At(at.X - (hand.X - s.Place.X), at.Y - (hand.Y - s.Place.Y)); from.Ground.Spots.Remove(s.Key); from.Ground.Present.Remove(s); to.Ground.Spots[s.Key] = s; to.Ground.Present.Insert(0, s); (s.X, s.Y) = (to.Ground.X, to.Ground.Y); from.Sync(); to.Sync(); Log.Write("Ground: a window went to another screen");
    }

    void Wheel(Ground g, nint w, nint l)
    {
        int turn = (short)(w >> 16), px = (short)(l & 0xFFFF), py = (short)(l >> 16 & 0xFFFF); g = _world.At(px, py) ?? g; _picking = false; var s = Of(g); if (s == null) { if (turn > 0 || !_live) return; s = Begin(g); if (s == null) return; }
        if (turn < 0) Wide(s); s.Goal = null; _returning.Remove(s); s.Camera.Wheel(px - g.Area.Left, py - g.Area.Top, Math.Pow(1.2, turn / 120.0), .22 * _o.Speed); Run();
    }

    /// <summary>The wheel over the bar zooms too. So one can look from further away also when a maximized window leaves no empty desktop.</summary>
    public void Zoom(int steps)
    {
        if (!_live) { if (steps < 0 && !IsOpen) Toggle(); return; } GetCursorPos(out var p); var g = _world.At(p.X, p.Y); if (g == null || Of(g) == null && Filled(g)) return;
        var on = g.On(p.X, p.Y).Area; int x = on.Left + on.Width / 2, y = on.Top + on.Height / 2; Wheel(g, steps * 120 << 16, (y & 0xFFFF) << 16 | x & 0xFFFF);
    }

    nint? Key(Cover s, int key)
    {
        switch (key)
        {
            case 0x1B: Back(); return 0;
            case 0x0D or 0x20: foreach (var c in _open) if ((c.Selected ?? c.Hover) is { } chosen) { Go(c, chosen); break; } return 0;
            case 0x30 or 0x60 or 0x24: Overview(); return 0;
            case 0x25 or 0x26 or 0x27 or 0x28:
                var d = key switch { 0x25 => Direction.Left, 0x26 => Direction.Up, 0x27 => Direction.Right, _ => Direction.Down };
                if (s.Next(s.Selected ?? s.Front, d) is { } next) { s.Hover = null; s.Selected = next; s.ToTop(next); Reveal(s, next); }
                return 0;
        }
        return null;
    }
    /// <summary>Moves the camera only as far as needed to see the selected window completely.</summary>
    void Reveal(Cover s, Item i)
    {
        double z = s.Camera.TargetZoom, w = s.Area.Width / 2.0 / z, h = s.Area.Height / 2.0 / z, m = 50 * s.Scale / z, x = s.Camera.TargetX, y = s.Camera.TargetY;
        x = i.Place.Width + 2 * m > 2 * w ? i.Place.CenterX : Math.Clamp(x, i.Place.Right + m - w, i.Place.X - m + w); y = i.Place.Height + 2 * m > 2 * h ? i.Place.CenterY : Math.Clamp(y, i.Place.Bottom + m - h, i.Place.Y - m + h);
        if (Math.Abs(x - s.Camera.X) > 1 || Math.Abs(y - s.Camera.Y) > 1) s.Camera.FlyTo(x, y, z, Flight); Run();
    }

    // ---- Explorer's own desktop below the pane

    /// <summary>A click on the empty desktop means what it always means: no window is active any more, no icon is chosen, or the menu of the desktop opens.</summary>
    void Desktop(Ground g, int x, int y, bool right)
    {
        if (_o.Hidden) return; nint shell = GetShellWindow(), view = FindWindowEx(shell, 0, "SHELLDLL_DefView", null); for (nint h = 0; view == 0 && (h = FindWindowEx(0, h, "WorkerW", null)) != 0;) view = FindWindowEx(h, 0, "SHELLDLL_DefView", null);
        nint list = view == 0 ? 0 : FindWindowEx(view, 0, "SysListView32", null); if (list == 0) { Log.Warn("Ground: the desktop of Explorer was not found"); return; } SetForegroundWindow(GetAncestor(view, 2));
        var p = new POINT { X = g.Area.Left + x, Y = g.Area.Top + y }; ScreenToClient(list, ref p); nint at = (p.Y & 0xFFFF) << 16 | p.X & 0xFFFF; PostMessage(list, right ? 0x204u : 0x201u, right ? 2 : 1, at); PostMessage(list, right ? 0x205u : 0x202u, 0, at); if (right) _iconsAt = 0;
    }

    /// <summary>The mouse has come to the empty desktop: a good moment to look where the icons are now.</summary>
    void Over(Pane p) { if (_over is { } o && o.Pane == p) return; _over = (p, _clock.ElapsedMilliseconds); var t = new TRACKMOUSEEVENT { Size = 24, Flags = 2, Hwnd = p.Hwnd }; TrackMouseEvent(ref t); if (_iconsAt == 0 || _clock.ElapsedMilliseconds - _iconsAt > 1500) Icons(); }
    /// <summary>Explorer is asked on a thread of its own, because it may take its time.</summary>
    void Icons()
    {
        if (_iconsBusy) return; _iconsBusy = true; bool layer = _icons != null && !IsOpen; _iconsAt = Math.Max(1, _clock.ElapsedMilliseconds); var t = new Thread(() =>
        {
            List<RECT>? found = null; IconLayer.Shot? shot = null; try { found = [.. Settings.IconPlaces.Cells().Select(c => new RECT { Left = c.Left, Top = c.Top, Right = c.Right, Bottom = c.Bottom })]; if (layer) shot = IconLayer.Take(found); } catch (Exception e) { Log.Error("Ground: where are the icons", e); }
            _jobs.Enqueue(() => { _iconsBusy = false; if (found != null && !IsOpen) Holes(found); if (layer && !IsOpen) _icons?.Use(shot); }); PostMessage(_watch, Jobs, 0, 0);
        }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
    }
    void Holes(List<RECT>? icons) { if (icons != null) foreach (var p in _panes) p.Holes(icons); }
    void Dragged(Pane p) { Log.Write("Ground: something is dragged over the desktop, the pane steps aside"); p.Gone = true; SetTimer(_watch, DragTimer, 150, 0); }
    void Dropped() { if (GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0) return; KillTimer(_watch, DragTimer); foreach (var p in _panes) p.Gone = false; _iconsAt = 0; _over = null; }

    /// <summary>Only newer versions of Windows 11 keep the icons on a layer of their own.</summary>
    public static bool IconsCanMove => IconLayer.There; public static void IconsHome() => IconLayer.Home();

    // ---- for the bar and for tests

    /// <summary>The windows of a screen on its ground, and the part that is in view, all in the same pixels. For the small map in the bar.</summary>
    public (List<(Layout.Rect Place, bool Front)> Windows, Layout.Rect View)? Map(nint monitor)
    {
        if (!_live) return null; if (!_running && _down == null && _clock.ElapsedMilliseconds - _mapAt > 50) { _world.Read(true); _mapAt = _clock.ElapsedMilliseconds; } if (_world.Grounds.Find(g => g.Has(monitor)) is not { } g) return null; nint front = GetForegroundWindow(); return ([.. g.Present.Where(s => !s.Minimized && !s.Fresh).Select(s => (s.Place, s.Key.Handle == front))], new(g.X, g.Y, g.Area.Width, g.Area.Height));
    }
    /// <summary>For the report: where each screen looks, and how many windows wait outside.</summary>
    public string Said => !_live ? "off" : string.Join(" and ", _world.Grounds.Select(g => $"screen {g.Area.Left},{g.Area.Top} rests at {g.X:0},{g.Y:0} with {g.Present.Count} windows, {g.Present.Count(s => s.Aside)} outside, {g.Peeks.Count} at the edge"));
    internal World World => _world; internal IReadOnlyList<Pane> Panes => _panes; internal IReadOnlyList<Cover> Covers => _open; internal Reach? Hand => _reach; internal IconLayer? Layer0 => _icons;
    internal void Tell(int what, nint window) => SendShell(what, window); void SendShell(int what, nint window) { if (what == 1) Expect(window); else { _wanted = window; SetTimer(_watch, FollowTimer, 30, 0); } }

    public void Dispose()
    {
        if (_live) Stop(); else CloseNow(); foreach (var g in _world.Grounds) { foreach (var p in g.Peeks) p.Dispose(); g.Peeks.Clear(); } DestroyWindow(_watch); if (_one == this) _one = null;
    }
}
