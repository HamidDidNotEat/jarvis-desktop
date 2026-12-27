using System.Diagnostics;
using System.Runtime.InteropServices;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Canvas;

public enum Direction { Left, Right, Up, Down }

public sealed record CanvasOptions
{
    public uint AccentBgr { get; init; } = 0x94BD9D;
    /// <summary>1 = soft, 0.6 = quick, 0 = no movement.</summary>
    public double Speed { get; init; } = 1;
    public Action<string>? Log { get; init; }
    /// <summary>For tests: show only the windows of these programs.</summary>
    public Func<uint, bool>? Only { get; init; }
    /// <summary>For tests: everything happens, but nothing is seen and no window is brought to the front.</summary>
    public bool Hidden { get; init; }
    /// <summary>Called for every picture during a flight, with the seconds since the last one: so that others can move at the same time.</summary>
    public Action<double>? EachPicture { get; init; }
    /// <summary>Pixels at the edges of a screen that belong to the bar and the dock. The view of all windows leaves them free.</summary>
    public Func<nint, (int Left, int Top, int Bottom)> Room { get; init; } = _ => default;
}

/// <summary>The last movement: how many pictures per second, and the longest gap between two of them.</summary>
public sealed record CanvasStats(int Frames, double PicturesPerSecond, double WorstGapMs, int Windows);

/// <summary>
/// The canvas ("Jarvis" view): every open window as a live picture on a space bigger than the screen. It never moves, resizes or
/// changes a real window; it only looks at them, and brings one to the front when the user chooses it.
/// While it is closed it costs nothing. While it is open and still it only looks twice per second for new or closed windows.
/// </summary>
public sealed class CanvasView(CanvasOptions options) : IDisposable
{
    const string Class = "JarvisDesktop.Canvas";
    static readonly WndProc Proc = Dispatch; static CanvasView? _open; static bool _registered;
    readonly Dictionary<string, Layout> _layouts = [];
    readonly List<MonitorCanvas> _screens = []; readonly List<nint> _quiet = [];
    Plates? _plates; nint _previous; Item? _goal; bool _running, _leaving, _finishing, _redraw;
    long _openedAt, _actionAt; int _allFrames, _slowFrames, _actionFrames, _actionSlow; double _slowestFrame, _actionSlowest;
    (MonitorCanvas Screen, Item? Item, int X, int Y, bool Moved)? _down; readonly List<(double T, int X, int Y)> _trail = []; readonly Stopwatch _clock = Stopwatch.StartNew();

    public CanvasOptions Options { get; set; } = options;
    public CanvasStats Stats { get; private set; } = new(0, 0, 0, 0);
    public bool IsOpen => _screens.Count > 0;
    public event Action? Closed, Opened;
    public bool Flying => _running;
    double Flight => .30 * Options.Speed;
    static string Program(uint pid) => Reports.ScreenNow.ProgramOf(pid);

    public void Toggle()
    {
        if (!IsOpen) { if (Open()) ShowAll(); }
        else if (_leaving) { _leaving = false; _goal = null; ShowAll(); }     // changed their mind in the middle of the flight
        else Leave(null);
    }

    /// <summary>From the window in front straight to the next one in that direction.</summary>
    public void Fly(Direction d)
    {
        if (!IsOpen && !Open()) return;
        var screen = _screens.FirstOrDefault(s => _goal != null && s.Items.Contains(_goal)) ?? _screens.FirstOrDefault(s => s.Items.Any(i => i.Window.Handle == _previous)) ?? _screens[0];
        var from = _goal ?? screen.Selected ?? screen.Items.FirstOrDefault(i => i.Window.Handle == _previous) ?? screen.Front;
        if (screen.Next(from, d) is { } next) { Leave(next); return; }
        double k = 40 * screen.Scale; _leaving = true; _goal ??= from;                                 // nothing there: a short push and back
        screen.Camera.Nudge(d == Direction.Left ? -k : d == Direction.Right ? k : 0, d == Direction.Up ? -k : d == Direction.Down ? k : 0, Math.Max(.12, Flight * .7)); Run();
    }

    /// <summary>The user has chosen a window somewhere else (in the dock): fly to it. False when the view is closed or does not know it.</summary>
    public bool GoTo(nint window) { var i = _screens.SelectMany(s => s.Items).FirstOrDefault(i => i.Window.Handle == window); if (i == null) return false; Leave(i); return true; }

    public void Close(bool animated) { if (!IsOpen) return; if (animated) Leave(null); else CloseNow(); }

    bool Open()
    {
        if (!Options.Hidden && FullScreenAppInFront()) { Options.Log?.Invoke("A full-screen program is in front, the canvas stays closed"); return false; }
        try
        {
            var opening = Stopwatch.GetTimestamp(); if (!_registered) { var c = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = Proc, Instance = GetModuleHandle(0), Name = Class, Background = CreateSolidBrush(0x1A1816) }; Log.Ok(RegisterClassEx(ref c) != 0, "View: register canvas window class"); _registered = true; }
            _open = this; _openedAt = _clock.ElapsedMilliseconds; _actionAt = _openedAt; _allFrames = _slowFrames = _actionFrames = _actionSlow = 0; _slowestFrame = _actionSlowest = 0; _previous = GetForegroundWindow(); _goal = null; _leaving = _finishing = false; _plates = new(Options.AccentBgr);
            var windows = WindowList.Read(Options.Only); byte dim = Hdr.MinimizedOpacity();
            var monitors = new List<nint>(); EnumDisplayMonitors(0, 0, (m, _, _, _) => { monitors.Add(m); return true; }, 0);
            foreach (var m in monitors)
            {
                var i = new MONITORINFOEX { Size = 104 }; GetMonitorInfo(m, ref i); GetDpiForMonitor(m, 0, out uint dpi, out _);
                if (!_layouts.TryGetValue(i.Device, out var layout)) _layouts[i.Device] = layout = new();
                var onScreen = windows.Where(w => w.Monitor == m).ToList(); foreach (var w in onScreen) Log.Write($"View: window {Program(w.ProcessId)}, class {ClassOf(w.Handle)}, {w.Place.Width}x{w.Place.Height}, screen {i.Monitor.Left},{i.Monitor.Top} {i.Monitor.Width}x{i.Monitor.Height}, minimized {w.Minimized}"); _screens.Add(new(Class, i.Monitor, dpi / 96.0, layout, onScreen, _plates, dim) { Room = Options.Room(m) });
            }
            foreach (var s in _screens)
            {
                s.Draw(); ShowWindow(s.Hwnd, 4);
                Log.Ok(SetWindowPos(s.Hwnd, -1, 0, 0, 0, 0, 0x13), "View: place canvas above normal windows"); Log.Ok(SetWindowPos(s.Hwnd, -2, 0, 0, 0, 0, 0x13), "View: place canvas below top bars");   // above all normal windows, below bars that are always on top
            }
            DwmFlush(); DwmFlush(); if (!Options.Hidden) foreach (var s in _screens) Flag(s.Hwnd, 13, false);                       // everything is drawn: now show it, without a flicker
            if (!Options.Hidden) SetForegroundWindow((_screens.FirstOrDefault(s => MonitorHas(s, _previous)) ?? _screens[0]).Hwnd);
            SetTimer(_screens[0].Hwnd, 1, 500, 0); Opened?.Invoke();
            Log.Write($"View: opened, windows {windows.Count}, screens {_screens.Count}, first picture in {Stopwatch.GetElapsedTime(opening).TotalMilliseconds:0.0} ms"); return true;
        }
        catch (Exception e) { Fail(e); return false; }
    }
    static bool MonitorHas(MonitorCanvas s, nint h) => s.Items.Any(i => i.Window.Handle == h);

    void ShowAll() { _actionAt = _clock.ElapsedMilliseconds; _actionFrames = _allFrames; _actionSlow = _slowFrames; _actionSlowest = 0; foreach (var s in _screens) { var o = s.Overview(); s.Camera.FlyTo(o.X, o.Y, o.Zoom, Flight); } Run(); }

    /// <summary>Flies to a window (null: back to the one that was in front). At the end it is exactly at its real place, so the canvas can vanish unseen.</summary>
    void Leave(Item? to)
    {
        _actionAt = _clock.ElapsedMilliseconds; _actionFrames = _allFrames; _actionSlow = _slowFrames; _actionSlowest = 0; _leaving = true; _goal = to; _down = null; ReleaseCapture();
        if (to is { Window.Minimized: true })
        {
            Flag(to.Window.Handle, 3, true); _quiet.Add(to.Window.Handle); ShowWindowAsync(to.Window.Handle, 4);   // bring it back now, without Windows' own animation, so it is live on arrival
            to.Window = to.Window with { Minimized = false };
        }
        foreach (var s in _screens)
        {
            var target = to != null && s.Items.Contains(to) ? to : s.Items.FirstOrDefault(i => i.Window.Handle == _previous) ?? s.Front;
            if (target != null) s.ToTop(target); s.Hover = s.Selected = null; var r = s.Rest(target); s.Camera.FlyTo(r.X, r.Y, 1, Flight, .6);
        }
        Run();
    }

    /// <summary>One step for every new picture of the screen, and nothing at all once everything stands still.</summary>
    void Run()
    {
        _redraw = true; if (_running || !IsOpen) return;
        _running = true; int frames = 0, quick = 0, slow = 0; double last = -1, worst = 0, begin = _clock.Elapsed.TotalSeconds; foreach (var s in _screens) s.HideLabel();
        try
        {
            while (_redraw || _screens.Any(s => s.Camera.Moving))
            {
                double now = _clock.Elapsed.TotalSeconds, gap = last < 0 ? 1 / 120.0 : now - last; if (last >= 0) worst = Math.Max(worst, gap); _actionSlowest = Math.Max(_actionSlowest, gap * 1000); if (gap * 1000 > 20) slow++; last = now; _redraw = false;
                foreach (var s in _screens) { bool moved = s.Camera.Moving; s.Camera.Step(Math.Min(gap, .05)); s.Draw(); if (moved && !s.Camera.Moving && !_leaving && _down == null) s.ReturnIfLost(Math.Max(.2, Flight)); }
                Options.EachPicture?.Invoke(Math.Min(gap, .05)); DwmFlush(); frames++; quick = _clock.Elapsed.TotalSeconds - now < .001 ? quick + 1 : 0; if (quick > 12) Thread.Sleep(1);   // many at once: Windows does not draw now (screen off), so do not spin. A single quick answer is normal, and a pause there would be seen (Sleep takes up to 15 ms)
                while (PeekMessage(out var m, 0, 0, 0, 1)) { if (m.Message == 0x12) { PostQuitMessage((int)m.W); CloseNow(); return; } TranslateMessage(ref m); DispatchMessage(ref m); if (!IsOpen) return; }
            }
        }
        catch (Exception e) { Fail(e); return; }
        finally { _running = false; }
        double time = _clock.Elapsed.TotalSeconds - begin; if (frames > 5) Stats = new(frames, Math.Round(frames / time, 1), Math.Round(worst * 1000, 1), _screens.Sum(s => s.Items.Count)); _allFrames += frames; _slowFrames += slow; _slowestFrame = Math.Max(_slowestFrame, worst * 1000);
        if (_leaving) Finish(); else foreach (var s in _screens) s.ShowLabel();
    }

    /// <summary>The camera has arrived: bring the real window to the front, right on top of its picture, then take the canvas away.</summary>
    void Finish()
    {
        LogAction(_goal == null ? "back" : "fly to window"); _finishing = true; var target = _goal?.Window.Handle ?? _previous; if (!Options.Hidden && IsWindow(target) && !IsIconic(target)) SetForegroundWindow(target);
        for (int i = 0; i < 3; i++) DwmFlush();
        CloseNow();
    }

    void LogAction(string action) => Log.Write($"View: {action} ended, duration {_clock.ElapsedMilliseconds - _actionAt} ms, frames {_allFrames - _actionFrames}, slower than 20 ms {_slowFrames - _actionSlow}, slowest {_actionSlowest:0.0} ms");

    void CloseNow()
    {
        if (!IsOpen && _plates == null) return;
        Log.Write($"View: closed, {(_finishing ? _goal == null ? "back" : "choice" : "click outside, screen change, or direct close")}, open {_clock.ElapsedMilliseconds - _openedAt} ms, frames {_allFrames}, slower than 20 ms {_slowFrames}, slowest {_slowestFrame:0.0} ms"); var old = _screens.ToList(); _screens.Clear(); foreach (var s in old) s.Dispose();
        _plates?.Dispose(); _plates = null; _down = null; _goal = null; _leaving = _finishing = false; _open = null;
        foreach (var h in _quiet) Flag(h, 3, false); _quiet.Clear(); Closed?.Invoke();
    }

    /// <summary>Something went wrong: write it down and take the canvas away, so that nobody sits in front of a stuck screen.</summary>
    void Fail(Exception e) { Log.Error("View: canvas action failed", e); Options.Log?.Invoke("Closed after an error: " + e); try { CloseNow(); } catch (Exception x) { Log.Error("View: closing failed", x); Options.Log?.Invoke("Closing failed too: " + x.Message); } }

    /// <summary>Windows that were closed, opened or renamed while the canvas is open.</summary>
    void Refresh()
    {
        if (_down != null || _leaving || _running) return;
        var now = WindowList.Read(Options.Only); bool changed = false;
        foreach (var s in _screens)
        {
            foreach (var i in s.Items.ToList()) { var w = now.FirstOrDefault(n => n.Key == i.Window.Key); if (w == null) { Log.Write($"View: window closed, {Program(i.Window.ProcessId)}, class {ClassOf(i.Window.Handle)}"); s.Remove(i); s.Layout.KeepOnly(s.Items.Select(x => x.Window.Key)); changed = true; } else if (w != i.Window) { i.Window = w; changed = true; } }
            foreach (var w in now.Where(w => MonitorOf(s) == w.Monitor && !_screens.Any(x => x.Items.Any(i => i.Window.Key == w.Key)))) { Log.Write($"View: window appeared, {Program(w.ProcessId)}, class {ClassOf(w.Handle)}"); s.Connect(s.Add(w)); changed = true; }
        }
        if (changed) Run();
    }
    static nint MonitorOf(MonitorCanvas s) { var a = s.Area; return MonitorFromRect(ref a, 2); }

    static nint Dispatch(nint h, uint m, nint w, nint l)
    {
        var view = _open; var s = view?._screens.FirstOrDefault(x => x.Hwnd == h); if (view == null || s == null) return DefWindowProc(h, m, w, l);
        try { if (view.Handle(s, m, w, l) is { } done) return done; } catch (Exception e) { view.Fail(e); }
        return DefWindowProc(h, m, w, l);
    }

    nint? Handle(MonitorCanvas s, uint m, nint w, nint l)
    {
        int x = (short)(l & 0xFFFF), y = (short)(l >> 16 & 0xFFFF);
        switch (m)
        {
            case 0x06 when (w & 0xFFFF) == 0: if (!_finishing && !_screens.Any(c => c.Hwnd == l)) CloseNow(); return 0;   // another program took over
            case 0x7E or 0x10: CloseNow(); return 0;                                                                       // screens changed, or Windows wants it closed
            case 0x113: Refresh(); return 0;
            case 0x20: SetCursor(LoadCursor(0, _down is { Moved: true } ? 32646 : s.Hover != null ? 32649 : 32512)); return 1;
            case 0x200: Moved(s, x, y); return 0;
            case 0x2A3: if (_down == null && s.Hover != null) { s.Hover = null; Run(); } return 0;
            case 0x201: _actionAt = _clock.ElapsedMilliseconds; _actionFrames = _allFrames; _actionSlow = _slowFrames; _actionSlowest = 0; s.Camera.Hold(); _leaving = false; _trail.Clear(); _down = (s, s.At(x, y), x, y, false); SetCapture(s.Hwnd); return 0;
            case 0x202: Released(s, x, y); return 0;
            case 0x215: _down = null; return 0;
            case 0x208: if (s.At(x, y) is { } gone) PostMessage(gone.Window.Handle, 0x10, 0, 0); return 0;                 // middle click: ask the program to close this window
            case 0x20A:
                GetCursorPos(out var p); var under = _screens.FirstOrDefault(c => p.X >= c.Area.Left && p.X < c.Area.Right && p.Y >= c.Area.Top && p.Y < c.Area.Bottom) ?? s;
                _leaving = false; under.Camera.Wheel(p.X - under.Area.Left, p.Y - under.Area.Top, Math.Pow(1.2, (short)(w >> 16) / 120.0), .22 * Options.Speed); Run(); return 0;
            case 0x100: return Key(s, (int)w);
        }
        return null;
    }

    void Moved(MonitorCanvas s, int x, int y)
    {
        if (_down is not { } d)
        {
            var i = s.At(x, y); if (i == s.Hover) return;
            foreach (var o in _screens) o.Hover = null; s.Hover = i; var t = new TRACKMOUSEEVENT { Size = 24, Flags = 2, Hwnd = s.Hwnd }; TrackMouseEvent(ref t); Run(); return;
        }
        _trail.Add((_clock.Elapsed.TotalSeconds, x, y)); if (!d.Moved && Math.Abs(x - d.X) + Math.Abs(y - d.Y) < 6 * s.Scale) return;
        if (!d.Moved && d.Item != null) s.ToTop(d.Item);
        if (d.Item == null) s.Camera.Drag(x - d.X, y - d.Y); else d.Item.Place = d.Item.Place.At(d.Item.Place.X + (x - d.X) / s.Camera.Zoom, d.Item.Place.Y + (y - d.Y) / s.Camera.Zoom);
        _down = d with { X = x, Y = y, Moved = true }; Run();
    }

    void Released(MonitorCanvas s, int x, int y)
    {
        if (_down is not { } d) return; _down = null; ReleaseCapture();
        if (!d.Moved) { if (d.Item != null) Leave(d.Item); else Run(); return; }
        if (d.Item != null) { s.Layout.Move(d.Item.Window.Key, d.Item.Place); Run(); LogAction("window drag"); return; }
        double now = _clock.Elapsed.TotalSeconds; var recent = _trail.Where(t => now - t.T < .08).ToList();                 // the speed of the last moment decides how far it glides
        if (recent.Count > 1 && now - recent[0].T > .004 && Options.Speed > 0) s.Camera.Release((x - recent[0].X) / (now - recent[0].T), (y - recent[0].Y) / (now - recent[0].T));
        if (!s.Camera.Moving) s.ReturnIfLost(Math.Max(.2, Flight)); Run(); LogAction("view drag");
    }

    nint? Key(MonitorCanvas s, int key)
    {
        switch (key)
        {
            case 0x1B: Leave(null); return 0;
            case 0x0D or 0x20: if ((s.Selected ?? s.Hover) is { } chosen) Leave(chosen); return 0;
            case 0x30 or 0x60 or 0x24: _leaving = false; ShowAll(); return 0;
            case 0x25 or 0x26 or 0x27 or 0x28:
                var d = key switch { 0x25 => Direction.Left, 0x26 => Direction.Up, 0x27 => Direction.Right, _ => Direction.Down };
                if (s.Next(s.Selected ?? s.Front, d) is { } next) { s.Hover = null; s.Selected = next; s.ToTop(next); Reveal(s, next); }
                return 0;
        }
        return null;
    }

    /// <summary>Moves the camera only as far as needed to see the selected window completely.</summary>
    void Reveal(MonitorCanvas s, Item i)
    {
        double z = s.Camera.TargetZoom, w = s.Area.Width / 2.0 / z, h = s.Area.Height / 2.0 / z, m = 50 * s.Scale / z, x = s.Camera.TargetX, y = s.Camera.TargetY;
        x = i.Place.Width + 2 * m > 2 * w ? i.Place.CenterX : Math.Clamp(x, i.Place.Right + m - w, i.Place.X - m + w); y = i.Place.Height + 2 * m > 2 * h ? i.Place.CenterY : Math.Clamp(y, i.Place.Bottom + m - h, i.Place.Y - m + h);
        if (Math.Abs(x - s.Camera.X) > 1 || Math.Abs(y - s.Camera.Y) > 1) s.Camera.FlyTo(x, y, z, Flight); Run();
    }

    public void Dispose() => CloseNow();
}
