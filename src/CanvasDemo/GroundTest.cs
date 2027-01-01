using System.Diagnostics;
using System.Runtime.InteropServices;
using JarvisDesktop.Canvas;

/// <summary>
/// The endless ground with real windows of other programs (test windows that are cloaked, so nobody sees them). The mouse is played with the
/// same messages that Windows sends. Checked is where the real windows stand, not only what the view believes.
/// </summary>
static class GroundTest
{
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; } [DllImport("user32.dll")] static extern nint SendMessage(nint h, uint m, nint w, nint l); [DllImport("user32.dll")] static extern bool PostMessage(nint h, uint m, nint w, nint l); [DllImport("user32.dll")] static extern bool ShowWindow(nint h, int how); [DllImport("user32.dll")] static extern bool IsZoomed(nint h);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h, int what, out RECT r, int size); [DllImport("user32.dll")] static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int ht, uint how); [DllImport("user32.dll")] static extern int GetSystemMetrics(int i); [DllImport("user32.dll")] static extern int GetGuiResources(nint process, int kind);
    static int _wrong; static void Check(string what, bool ok, string? more = null) { Console.WriteLine($"  {(ok ? "ok   " : "WRONG")} {what}{(ok || more == null ? "" : ": " + more)}"); if (!ok) _wrong++; }

    static List<string> Lines(string file) { using var f = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)); return [.. f.ReadToEnd().Split('\n')]; }
    sealed record App(Process Process, nint Window);
    static readonly List<App> All = []; static int _n;
    static App Start(int x, int y, int w, int h, string more = "") { var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--window {++_n} {x} {y} {w} {h} --cloaked {more}") { RedirectStandardOutput = true, RedirectStandardInput = true })!; var a = new App(p, nint.Parse(p.StandardOutput.ReadLine()!)); All.Add(a); return a; }
    static (int X, int Y, int W, int H) At(App a) { DwmGetWindowAttribute(a.Window, 9, out var r, 16); return (r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top); }
    static string Text((int X, int Y, int W, int H) r) => $"{r.X},{r.Y} {r.W}x{r.H}";
    static void Wait(int ms) { for (var t = Stopwatch.StartNew(); t.ElapsedMilliseconds < ms; Thread.Sleep(3)) while (Program.PeekMessage(out var m, 0, 0, 0, 1)) { Program.TranslateMessage(ref m); Program.DispatchMessage(ref m); } }
    static nint Point(int x, int y) => (nint)((y & 0xFFFF) << 16 | x & 0xFFFF);
    static bool Outside((int X, int Y, int W, int H) r) { foreach (var (x, y, w, h) in Screen.All()) if (r.X < x + w && r.X + r.W > x && r.Y < y + h && r.Y + r.H > y) return false; return true; }

    /// <summary>Presses, moves in small steps and lets go, like a hand. "rest" = stands still before letting go, so nothing glides on.</summary>
    static void Drag(nint pane, int x, int y, int dx, int dy, bool rest = true)
    {
        PostMessage(pane, 0x201, 1, Point(x, y)); for (int i = 1; i <= 12; i++) { PostMessage(pane, 0x200, 1, Point(x + dx * i / 12, y + dy * i / 12)); if (i == 1) Wait(1); else Thread.Sleep(5); }
        if (rest) { var t = Stopwatch.StartNew(); while (t.ElapsedMilliseconds < 120) Wait(10); } PostMessage(pane, 0x202, 0, Point(x + dx, y + dy)); Wait(900);
    }

    public static int Where(IEnumerable<nint> windows) { foreach (nint h in windows) Console.WriteLine(Text(At(new(null!, h)))); return 0; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowEx(nint parent, nint after, string cls, string? title); [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] static extern int Attribute(nint h, int what, out int v, int size);
    /// <summary>Plays the mouse on the empty desktop of the app under test, on the main screen. Only on a cloaked one: never on the desktop the user works with.</summary>
    public static int DragPane(int[] d)
    {
        for (nint h = 0; (h = FindWindowEx(0, h, "JarvisDesktop.Ground", null)) != 0;)
        {
            if (At(new(null!, h)) is not (0, 0, _, _) || Attribute(h, 14, out int cloaked, 4) != 0 || cloaked == 0) continue; PostMessage(h, 0x201, 1, Point(d[0], d[1])); for (int i = 1; i <= 12; i++) { Thread.Sleep(15); PostMessage(h, 0x200, 1, Point(d[0] + d[2] * i / 12, d[1] + d[3] * i / 12)); } Thread.Sleep(200); PostMessage(h, 0x202, 0, Point(d[0] + d[2], d[1] + d[3])); Thread.Sleep(900); return 0;
        }
        Console.WriteLine("no pane"); return 1;
    }

    /// <summary>Pictures of the ground over one of our own wallpapers, for checking by eye and for the documentation. Nobody sees it.</summary>
    public static int Scene(string wall, string shots)
    {
        Directory.CreateDirectory(shots); JarvisDesktop.Log.Start(shots, "scene"); var (sx, sy, sw, sh) = Screen.All().First(s => s.X == 0 && s.Y == 0); int left = GetSystemMetrics(76), top = GetSystemMetrics(77); nint back = Wall.Show(wall, left, top, GetSystemMetrics(78), GetSystemMetrics(79), Screen.All()); var errors = new List<string>(); CanvasView? view = null;
        try
        {
            foreach (var (x, y, w, h) in new[] { (520, 210, 1500, 960), (900, 420, 1100, 720), (300, 300, 1240, 820), (1200, 160, 980, 1100), (700, 500, 1400, 760) }) Start(sx + x, sy + y, w, h); view = new CanvasView(new() { Endless = true, Only = pid => All.Any(a => a.Process.Id == pid), Hidden = true, Log = errors.Add, GroundBgr = 0x0A160A, Behind = back }); var g = view.World.Grounds.First(g => g.Area.Left == sx && g.Area.Top == sy); nint pane = view.Panes.First(p => p.Ground == g).Hwnd;
            void Shot(string name) { foreach (var k in view.Covers.Where(k => k.Ground == g)) Screen.SaveWindow(k.Hwnd, Path.Combine(shots, name + ".bmp")); }
            view.Toggle(); Wait(900); Shot("all"); var c = view.Covers.First(k => k.Ground == g); var i = c.Items[1]; SendMessage(c.Hwnd, 0x200, 0, Point((i.Shown.Left + i.Shown.Right) / 2, (i.Shown.Top + i.Shown.Bottom) / 2)); Wait(300); Shot("hover"); view.Toggle(); Wait(900);
            PostMessage(pane, 0x201, 1, Point(100, 1200)); for (int n = 1; n <= 10; n++) PostMessage(pane, 0x200, 1, Point(100 - 60 * n, 1200 - 20 * n)); Wait(700); Shot("drag"); PostMessage(pane, 0x202, 0, Point(-500, 1000)); Wait(900);
        }
        finally { view?.Dispose(); foreach (var x in All) { try { x.Process.Kill(); } catch (InvalidOperationException) { } } } foreach (string e in errors) Console.WriteLine(e); return errors.Count;
    }

    public static int Run(string? shots)
    {
        string folder = Path.Combine(Path.GetTempPath(), "ground-test-" + Environment.ProcessId); Directory.CreateDirectory(folder); JarvisDesktop.Log.Start(folder, "ground-test"); var screens = Screen.All(); var (sx, sy, sw, sh) = screens.First(s => s.X == 0 && s.Y == 0); var errors = new List<string>(); void Shot(CanvasView v, string name) { if (shots == null) return; Directory.CreateDirectory(shots); int i = 0; foreach (var h in Screen.OwnWindows("JarvisDesktop.Canvas")) Screen.SaveWindow(h, Path.Combine(shots, $"{name}-{++i}.bmp")); }
        CanvasOptions Options(bool on) => new() { Endless = on, Folder = folder, Only = pid => All.Any(a => !a.Process.HasExited && a.Process.Id == pid), Hidden = true, Log = errors.Add, GroundBgr = 0x0A160A };
        CanvasView? view = null; nint me = Process.GetCurrentProcess().Handle;
        try
        {
            var a = Start(sx + 300, sy + 200, 900, 600); var b = Start(sx + 1300, sy + 300, 800, 700); var c = Start(sx + 380, sy + 260, 700, 480); var home = All.ToDictionary(x => x, At); bool two = screens.Count > 1;
            view = new CanvasView(Options(true)); var g = view.World.Grounds.First(g => g.Area.Left == sx && g.Area.Top == sy); nint pane = view.Panes.First(p => p.Ground == g).Hwnd; Check("nothing moves when it begins", All.All(x => At(x) == home[x])); Check("every screen has its pane", view.Panes.Count == screens.Count);

            Console.WriteLine("dragging the empty desktop"); Drag(pane, 60, 900, 250, -80); Check("the real windows stand exactly where they were dragged", All.All(x => At(x) == (home[x].X + 250, home[x].Y - 80, home[x].W, home[x].H)), string.Join("; ", All.Select(x => Text(At(x))))); Check("the view is closed again", !view.IsOpen); Check("the ground knows it", g.X == -250 && g.Y == 80, $"{g.X},{g.Y}");
            Drag(pane, 1200, 900, 0, -2600); Check("far away, all windows wait outside", All.All(x => Outside(At(x))), string.Join("; ", All.Select(x => Text(At(x))))); Check("but never further than a screen", g.Y is > 900 and < 1900, $"{g.Y}"); Drag(pane, 1200, 300, (int)g.X, (int)g.Y); Check("dragged back, everything is where it was", All.All(x => At(x) == home[x]), string.Join("; ", All.Select(x => Text(At(x)))));
            Drag(pane, 200, 1000, 400, 0, rest: false); Check("a flick glides on", g.X < -420, $"{g.X}"); Drag(pane, 1200, 900, (int)g.X, (int)g.Y); Check("and back", All.All(x => At(x) == home[x]), string.Join("; ", All.Select(x => Text(At(x)))));
            if (two) { var other = view.World.Grounds.First(o => o != g); Drag(pane, 1500, 1000, other.Area.Left < sx ? -700 : 700, 0); int edge = g.Peeks.Count; Check("a window at the edge to the other screen waits outside, with its picture at the edge", edge > 0 && g.Peeks.All(p => Outside(At(All.First(x => x.Window == p.Spot.Key.Handle)))), $"{edge} pictures"); Drag(pane, 1500, 1000, other.Area.Left < sx ? 700 : -700, 0); Check("in the middle again, it is the real one", g.Peeks.Count == 0 && All.All(x => At(x) == home[x])); }

            Console.WriteLine("the wheel"); int free = sx + 1250; for (int i = 0; i < 5; i++) SendMessage(pane, 0x20A, (nint)(-120 << 16), Point(free, sy + 100)); Wait(700); var cover = view.Covers.FirstOrDefault(); Check("the view stays open from further away", cover != null && cover.Camera.Zoom is < .45 and > .35, $"{cover?.Camera.Zoom:0.00}"); Check("the window that was covered lies next to the others now", cover != null && !cover.Items.Any(i => cover.Items.Any(j => i != j && i.Place.Near(j.Place, 0)))); Shot(view, "zoom");
            for (int i = 0; i < 6; i++) SendMessage(cover!.Hwnd, 0x20A, (nint)(120 << 16), Point(free, sy + 100)); Wait(900); Check("back at real size the view closes", !view.IsOpen && g.X == 0 && g.Y == 0, $"{view.IsOpen} {g.X},{g.Y}"); Check("the two in front have not moved", At(b) == home[b] && (At(a) == home[a] || At(c) == home[c]));
            view.Toggle(); Wait(700); Check("all screens show all windows", view.IsOpen && view.Covers.Count == screens.Count); Shot(view, "all"); var hidden = view.Covers[0].Items.Count == 0 ? view.Covers[1] : view.Covers.First(k => k.Ground == g); var goal = hidden.Items.First(i => i.Window.Handle == a.Window); var mid = ((goal.Shown.Left + goal.Shown.Right) / 2, (goal.Shown.Top + goal.Shown.Bottom) / 2);
            PostMessage(hidden.Hwnd, 0x201, 1, Point(mid.Item1, mid.Item2)); PostMessage(hidden.Hwnd, 0x202, 0, Point(mid.Item1, mid.Item2)); Wait(1000); Check("a click goes to a window: it is real, completely in view", !view.IsOpen && !Outside(At(a)) && g.Seen(view.World.Find(a.Window)!.Value.Spot) == 1, Text(At(a)));
            view.Toggle(); Wait(600); view.Toggle(); Wait(900); Check("open and back: closed again", !view.IsOpen);

            Console.WriteLine("a new window"); var before = At(a); var d = Start(before.X + 60, before.Y + 50, 760, 560); var where = At(d); view.Tell(1, d.Window); Wait(1500); Check("it stays where it opened", At(d) == where, Text(At(d))); var spots = g.Present.Select(s => s.Place).ToList(); Check("the others have made room", !g.Present.Any(s => s.Key.Handle != d.Window && s.Place.Near(view.World.Find(d.Window)!.Value.Spot.Place, 60)), string.Join("; ", spots)); Check("the real ones too", At(a) != before, Text(At(a)));
            view.Tell(4, b.Window); Wait(1200); Check("a window that gets the focus comes into view", g.Seen(view.World.Find(b.Window)!.Value.Spot) >= .85, Text(At(b)));
            ShowWindow(b.Window, 6); Wait(300); view.World.Read(true); Drag(pane, 30, 1300, 0, -500); ShowWindow(b.Window, 4); view.Tell(4, b.Window); Wait(1500); Check("back from the dock: in view, on its own place", g.Seen(view.World.Find(b.Window)!.Value.Spot) >= .85 && !g.Present.Any(s => s.Key.Handle != b.Window && s.Place.Near(view.World.Find(b.Window)!.Value.Spot.Place, -2)), Text(At(b)));
            var big = Start(sx + 100, sy + 100, 1200, 800, "--max"); view.Tell(1, big.Window); Wait(1500); var bs = view.World.Find(big.Window)!.Value.Spot; Check("a maximized window gets a ground of its own", IsZoomed(big.Window) && !g.Present.Any(s => s != bs && s.Place.Near(bs.Place, 0)) && g.Present.Where(s => s != bs).All(s => g.Seen(s) == 0)); var full = At(big);
            Drag(pane, 1200, 600, -500, 0); Check("it can be dragged and stays maximized", IsZoomed(big.Window) && (At(big).X == full.X - 500 || two && g.Peeks.Count > 0), Text(At(big))); view.Tell(4, big.Window); Wait(1200); Check("in front again it lies exactly where Windows had put it", At(big) == full, Text(At(big)));
            Drag(pane, 1200, 600, 0, -2000); Check("the maximized one waits outside", Outside(At(big))); SetWindowPos(big.Window, 0, full.X - 8, full.Y - 8 + 56, full.W + 16, full.H + 16 - 56, 0x14); Wait(50); SendMessage(Screen.OwnWindows("JarvisDesktop.Watch")[0], 0x1A, 0x2F, 0); Wait(700); Check("Windows puts it back on the screen for a new free area: it goes outside again", Outside(At(big)) && At(big).H == full.H - 56, Text(At(big))); view.Tell(4, big.Window); Wait(1200);
            SetWindowPos(d.Window, 0, sx + 400, sy + 300, 0, 0, 0x15); Wait(100); view.World.Read(true); Check("moved by somebody else: the ground believes the real window", view.World.Find(d.Window)!.Value.Spot.Touched && !view.World.Find(d.Window)!.Value.Spot.Aside);

            Console.WriteLine("after a crash"); string note = File.ReadAllText(Path.Combine(folder, "ground.json")); var last = All.ToDictionary(x => x, At); double gx = g.X, gy = g.Y; view.Dispose(); File.WriteAllText(Path.Combine(folder, "ground.json"), note); foreach (var x in All) SetWindowPos(x.Window, 0, 0, 0, 0, 0, 0x3); foreach (var (x, r) in last) { DwmGetWindowAttribute(x.Window, 9, out var now, 16); SetWindowPos(x.Window, 0, r.X - 7 * (IsZoomed(x.Window) ? 0 : 1) - (IsZoomed(x.Window) ? 8 : 0), r.Y - (IsZoomed(x.Window) ? 8 : 0), 0, 0, 0x15); }
            Wait(200); view = new CanvasView(Options(true)); g = view.World.Grounds.First(g => g.Area.Left == sx && g.Area.Top == sy); Check("the next start finds the same ground again", g.X == gx && g.Y == gy, $"{g.X},{g.Y} instead of {gx},{gy}");
            Console.WriteLine("the way back"); view.Options = Options(false); Wait(300); Check("windows that nobody has moved are at home", At(a) == home[a] && At(c) == home[c], $"{Text(At(a))}, {Text(At(c))}"); Check("all others are on the screen", All.All(x => !Outside(At(x))), string.Join("; ", All.Select(x => Text(At(x))))); Check("nothing is left behind", !File.Exists(Path.Combine(folder, "ground.json")) && view.Panes.Count == 0 && Screen.OwnWindows("JarvisDesktop.Ground").Count + Screen.OwnWindows("JarvisDesktop.Peek").Count == 0);

            Console.WriteLine("many times"); view.Options = Options(true); g = view.World.Grounds.First(g => g.Area.Left == sx && g.Area.Top == sy); pane = view.Panes.First(p => p.Ground == g).Hwnd; var r2 = new Random(4); int gdi = 0, user = 0; for (int i = 0; i < 24; i++) { if (i % 3 == 0) { view.Toggle(); if (r2.Next(2) == 0) view.Toggle(); else view.Fly((Direction)r2.Next(4)); } else if (i % 3 == 1) view.Fly((Direction)r2.Next(4)); else { int dx = r2.Next(-900, 900); SendMessage(pane, 0x201, 1, Point(1200, 700)); SendMessage(pane, 0x200, 1, Point(1200 + dx, 720)); SendMessage(pane, 0x202, 0, Point(1200 + dx, 720)); } if (view.IsOpen) view.Toggle(); if (view.IsOpen) { Check("round " + i + " ends", false); view.Close(false); } if (i == 6) (gdi, user) = (GetGuiResources(me, 0), GetGuiResources(me, 1)); }
            int g2 = GetGuiResources(me, 0), u2 = GetGuiResources(me, 1); Check("no leftovers", g2 <= gdi + 3 && u2 <= user + 4, $"drawing objects {gdi} -> {g2}, windows {user} -> {u2}"); view.World.Read(true); Check("every window still has one place, on or off the screen", g.Present.Count + view.World.Grounds.Where(o => o != g).Sum(o => o.Present.Count) == All.Count);
            var process = Process.GetCurrentProcess(); var cpu = process.TotalProcessorTime; Wait(100); cpu = process.TotalProcessorTime; Thread.Sleep(3000); process.Refresh(); double rest = (process.TotalProcessorTime - cpu).TotalMilliseconds; Check($"at rest it costs nothing ({rest:0} ms in 3 s), slowest gap in a flight {view.Stats.WorstGapMs} ms, {view.Stats.PicturesPerSecond} pictures per second", rest < 20);
        }
        catch (Exception e) { Check("no error in the test itself", false, e.ToString()); }
        finally { try { view?.Dispose(); } catch (Exception e) { Console.WriteLine(e); } if (Environment.GetEnvironmentVariable("SHOW") != null) foreach (string l in Lines(Path.Combine(folder, "log.txt")).Where(l => l.Contains("first picture") || l.Contains(" X "))) Console.WriteLine(l); foreach (var x in All) { try { x.Process.Kill(); } catch (InvalidOperationException) { } } try { Directory.Delete(folder, true); } catch (IOException) { } }
        foreach (string e in errors) { Console.WriteLine("  WRONG " + e); _wrong++; } Console.WriteLine(_wrong == 0 ? "all fine" : _wrong + " wrong"); return _wrong == 0 ? 0 : 1;
    }
}
