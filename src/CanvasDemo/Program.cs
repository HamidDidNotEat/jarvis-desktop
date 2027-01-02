using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using JarvisDesktop.Canvas;

// canvas-demo --self-test                          tests places and camera, without any window
// canvas-demo --auto [--windows 8] [--shots dir]   shows the canvas for a few seconds, only with its own test windows
// canvas-demo --hidden                             the same without anything on the screen, 25 times, and looks for leftovers
// canvas-demo --ground [--shots dir]               the endless ground with test windows: drag, zoom, new windows, crash, way back. Nothing is seen
// canvas-demo --scene <wallpaper> --shots dir     pictures of the ground over this wallpaper. Nothing is seen
// canvas-demo --where <windows>, --drag x y dx dy  for ui\tests\ground.mjs: where windows stand, and a drag over the (cloaked) empty desktop of the app under test
// canvas-demo --cells                              where the desktop icons are (only read)
// canvas-demo --list                               which windows would lie on the ground (only read, no titles)
// canvas-demo --real                               the same with your real windows, only numbers: nothing is seen, nothing is saved
// canvas-demo --picture dir                        a picture of the canvas on every screen, without anything on the screen
// canvas-demo                                      Ctrl+Alt+J shows your real windows, Ctrl+Alt+Win+arrows fly. Ctrl+C ends it
static class Program
{
    [STAThread]
    static int Main(string[] a)
    {
        SetProcessDpiAwarenessContext(-4); string? Opt(string n) { int i = Array.IndexOf(a, "--" + n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        if (a.Contains("--self-test")) return SelfTest.Run();
        if (a.Contains("--window")) return TestWindow.Run(a);
        if (a.Contains("--hidden")) return Auto.Hidden();
        if (a.Contains("--where")) return GroundTest.Where(a.SkipWhile(x => x != "--where").Skip(1).Select(nint.Parse)); if (a.Contains("--drag")) return GroundTest.DragPane([.. a.SkipWhile(x => x != "--drag").Skip(1).Take(4).Select(int.Parse)]);
        if (a.Contains("--list")) { foreach (var w in WindowList.Read()) Console.WriteLine($"{JarvisDesktop.Reports.ScreenNow.ProgramOf(w.ProcessId)} [{Native.ClassOf(w.Handle)}] {w.Place.Left},{w.Place.Top} {w.Place.Width}x{w.Place.Height}{(w.Minimized ? " minimized" : "")}{((Native.GetWindowLongPtr(w.Handle, -20) & 8) != 0 ? " always on top" : "")}{(Native.FillsScreen(w.Handle) ? " fills the screen" : "")}{(w.Owned.Count > 0 ? $" with {w.Owned.Count} dialogs" : "")}"); return 0; }
        if (a.Contains("--cells"))
        {
            long Mb() { using var p = Process.GetCurrentProcess(); return p.PrivateMemorySize64 / 1024; } long before = Mb(); var t = Stopwatch.StartNew(); var cells = JarvisDesktop.Settings.IconPlaces.Cells(); double ms = t.Elapsed.TotalMilliseconds; long after = Mb(); t.Restart(); JarvisDesktop.Settings.IconPlaces.Cells(); Console.WriteLine($"{cells.Count} icons in {ms:0} ms, again {t.Elapsed.TotalMilliseconds:0} ms, memory {before} -> {after} -> {Mb()} KB"); foreach (var c in cells) Console.Write($"{c.Left},{c.Top}-{c.Right},{c.Bottom}  "); Console.WriteLine(); return 0;
        }
        if (Opt("real-use") is { } use) return RealUse.Run(use, Opt("browser")!, Opt("page")!, int.Parse(Opt("idle") ?? "90"));
        if (Opt("scene") is { } wall) return GroundTest.Scene(wall, Opt("shots") ?? ".");
        if (a.Contains("--ground")) return GroundTest.Run(Opt("shots")); if (a.Contains("--shared")) return GroundTest.Shared(Opt("shots"));
        if (a.Contains("--real")) return Auto.Real();
        if (Opt("picture") is { } folder) return Auto.Picture(folder);
        if (a.Contains("--auto")) return Auto.Run(int.Parse(Opt("windows") ?? "8"), Opt("shots"));
        var view = new CanvasView(new CanvasOptions { Log = Console.WriteLine }); RegisterHotKey(0, 1, 0x4003, 'J'); int[] arrows = [0x25, 0x27, 0x26, 0x28]; for (int i = 0; i < 4; i++) RegisterHotKey(0, 2 + i, 0x400B, (uint)arrows[i]);
        Console.WriteLine("Ctrl+Alt+J: all windows. Ctrl+Alt+Win+arrows: fly. Ctrl+C: end.");
        while (GetMessage(out var m, 0, 0, 0) > 0) { if (m.Message == 0x312) { if (m.W == 1) view.Toggle(); else view.Fly((Direction)((int)m.W - 2)); } TranslateMessage(ref m); DispatchMessage(ref m); }
        return 0;
    }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public nint Hwnd; public uint Message; public nint W, L; public uint Time; public int X, Y; }
    [DllImport("user32.dll")] public static extern int GetMessage(out MSG m, nint h, uint a, uint b);
    [DllImport("user32.dll")] public static extern bool PeekMessage(out MSG m, nint h, uint a, uint b, uint r);
    [DllImport("user32.dll")] public static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32.dll")] public static extern nint DispatchMessage(ref MSG m);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(nint h, int id, uint mods, uint key);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(nint v);
}

static class SelfTest
{
    static int _wrong; static void Check(string what, bool ok) { Console.WriteLine($"  {(ok ? "ok   " : "WRONG")} {what}"); if (!ok) _wrong++; }

    public static int Run()
    {
        bool apart = true, same = true, near = true; for (int n = 1; n <= 40; n++)
        {
            var one = Make(n, new Random(n)); var two = Make(n, new Random(n)); if (!one.SequenceEqual(two)) same = false; for (int i = 0; i < n; i++) for (int j = 0; j < i; j++) if (one[i].Near(one[j], -2)) apart = false;
            var wish = one[n / 2]; var place = Layout.Room(wish, one, 64); if (one.Any(o => o.Near(place, 62))) near = false;
        }
        Check("1 to 40 windows never overlap", apart); Check("same windows, same places", same); Check("a new window keeps its distance", near);
        var left = new Layout.Rect(0, 0, 1280, 1400); Check("two windows side by side stay side by side", Layout.Room(new(1280, 0, 1280, 1400), [left], 64) == new Layout.Rect(1280, 0, 1280, 1400));
        Check("a small window over a big one goes straight to the side", Layout.Room(new(900, 300, 500, 400), [new(0, 0, 1600, 900)], 64) is { X: 1664, Y: 300 }); Check("a second maximized window goes to the right", Layout.Room(new(0, 0, 2560, 1384), [new(0, 0, 2560, 1384)], 64) is { X: 2624, Y: 0 });
        Check("what lies below others counts as covered", Layout.Covered(new(100, 100, 400, 300), [new(0, 0, 1000, 1000)]) == 1 && Layout.Covered(new(100, 100, 400, 300), [new(300, 0, 1000, 1000)]) is > .4 and < .6 && Layout.Covered(new(0, 0, 10, 10), []) == 0);

        var c = new Camera(2560, 1440); c.Jump(0, 0, 1); c.FlyTo(3000, -900, .3, .3); double far = 0; int steps = 0; while (c.Moving && steps++ < 2000) { c.Step(1 / 280.0); far = Math.Max(far, c.X); }
        Check($"a flight arrives ({steps / 280.0:0.00} s) and never goes too far", !c.Moving && Math.Abs(c.X - 3000) < .01 && Math.Abs(c.Zoom - .3) < .0001 && far <= 3000.001);
        c.Jump(0, 0, 1); c.FlyTo(3000, 0, 1, .3); double t90 = 0; while (c.X < 2700) { c.Step(1 / 280.0); t90 += 1 / 280.0; } Check($"90% of the way after {t90:0.00} s", t90 is > .1 and < .25);
        c.Jump(0, 0, 1); c.FlyTo(3000, 0, 1, .3); for (int i = 0; i < 20; i++) c.Step(1 / 280.0); var speed = c.Speed; c.FlyTo(-500, 200, .5, .3); c.Step(1e-6); Check("a new target in the middle keeps the speed", Math.Abs(c.Speed.X - speed.X) < 5);
        double x1, x2; c.Jump(0, 0, 1); c.FlyTo(1000, 0, 1, .3); for (int i = 0; i < 30; i++) c.Step(.004); x1 = c.X; c.Jump(0, 0, 1); c.FlyTo(1000, 0, 1, .3); for (int i = 0; i < 10; i++) c.Step(.012); x2 = c.X; Check("same movement at any number of pictures per second", Math.Abs(x1 - x2) < .01);
        c.Jump(500, 300, 1); var p = c.ToCanvas(400, 1000); c.Wheel(400, 1000, .5, .2); double off = 0; while (c.Moving) { c.Step(1 / 280.0); var q = c.ToScreen(p.X, p.Y); off = Math.Max(off, Math.Abs(q.X - 400) + Math.Abs(q.Y - 1000)); } Check("the wheel keeps the point under the pointer", off < .001 && Math.Abs(c.Zoom - .5) < .001);
        c.Wheel(400, 1000, .5, .2); c.Wheel(400, 1000, .5, .2); while (c.Moving) c.Step(1 / 280.0); Check("fast wheel turns add up", Math.Abs(c.Zoom - .125) < .001);
        var s = c.ToScreen(123, 456); var back = c.ToCanvas(s.X, s.Y); Check("there and back again", Math.Abs(back.X - 123) + Math.Abs(back.Y - 456) < 1e-6);
        c.Jump(0, 0, .5); c.Release(-2000, 0); double glide = 0; while (c.Moving && glide < 5) { c.Step(1 / 280.0); glide += 1 / 280.0; } Check($"a flick glides on and stops ({glide:0.0} s)", c.X > 800 && glide < 3);
        Console.WriteLine(_wrong == 0 ? "all fine" : $"{_wrong} wrong"); return _wrong == 0 ? 0 : 1;
    }
    static List<Layout.Rect> Make(int n, Random r) { var l = new List<Layout.Rect> { new(0, 0, 2560, 1400) }; for (int i = 1; i < n; i++) { bool big = r.Next(3) == 0; l.Add(Layout.Room(new(r.Next(1200), r.Next(700), big ? 2560 : r.Next(400, 1800), big ? 1400 : r.Next(300, 1200)), l, 64)); } return l; }
}

/// <summary>Shows the canvas with test windows only and flies around. Stops at once when somebody uses the PC.</summary>
static class Auto
{
    [StructLayout(LayoutKind.Sequential)] struct LAST { public uint Size, Time; }
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LAST l);
    static uint Input() { var l = new LAST { Size = 8 }; GetLastInputInfo(ref l); return l.Time; }

    [DllImport("user32.dll")] static extern int GetGuiResources(nint process, int kind);

    /// <summary>Opens, flies, redirects and closes many times, with hidden windows. Every flight must end and nothing may be left behind.</summary>
    public static int Hidden()
    {
        var apps = Enumerable.Range(0, 6).Select(i => Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--window {i + 1} {i * 90} {i * 60} {900 + i * 200} {700 + i * 90} --cloaked") { RedirectStandardOutput = true, RedirectStandardInput = true })!).ToList();
        foreach (var p in apps) p.StandardOutput.ReadLine();
        var ids = apps.Select(p => (uint)p.Id).ToHashSet(); int errors = 0, closed = 0, open = 0; double slowest = 0; var worst = new List<double>(); nint me = Process.GetCurrentProcess().Handle;
        var view = new CanvasView(new CanvasOptions { Log = t => { errors++; Console.WriteLine("  " + t); }, Only = ids.Contains, Hidden = true }); view.Closed += () => closed++;
        int gdi = 0, user = 0; var r = new Random(5);
        try
        {
            for (int n = 0; n < 25; n++)
            {
                var t = Stopwatch.StartNew(); view.Toggle(); if (!view.IsOpen) { errors++; Console.WriteLine("  did not open"); } else open++; if (view.Stats.Windows != 6) { errors++; Console.WriteLine($"  shows {view.Stats.Windows} windows instead of 6"); } worst.Add(view.Stats.WorstGapMs);
                if (r.Next(2) == 0) view.Toggle(); else view.Fly((Direction)r.Next(4)); if (view.IsOpen) { errors++; Console.WriteLine("  did not close"); view.Close(false); } slowest = Math.Max(slowest, t.Elapsed.TotalSeconds);
                view.Fly((Direction)r.Next(4)); if (view.IsOpen) { errors++; Console.WriteLine("  a flight did not end"); view.Close(false); } open++;
                if (n == 4) (gdi, user) = (GetGuiResources(me, 0), GetGuiResources(me, 1));
            }
            int g2 = GetGuiResources(me, 0), u2 = GetGuiResources(me, 1); if (g2 > gdi + 2 || u2 > user + 2) { errors++; Console.WriteLine($"  leftovers: drawing objects {gdi} -> {g2}, windows {user} -> {u2}"); }
            if (closed != open) { errors++; Console.WriteLine($"  opened {open} times, closed {closed} times"); }
            var process = Process.GetCurrentProcess(); var cpu = process.TotalProcessorTime; Thread.Sleep(3000); process.Refresh(); double rest = (process.TotalProcessorTime - cpu).TotalMilliseconds;
            Console.WriteLine($"opened and closed {open} times, slowest there and back {slowest:0.00} s, longest gap between two pictures {worst.Max()} ms (middle {worst.Order().ElementAt(12)} ms), processor time in 3 s at rest: {rest:0} ms");
        }
        finally { view.Dispose(); foreach (var p in apps) { try { p.Kill(); } catch (InvalidOperationException) { } } }
        Console.WriteLine(errors == 0 ? "all fine" : errors + " wrong"); return errors == 0 ? 0 : 1;
    }

    /// <summary>The real windows on the real screens, without showing the canvas and without bringing any window to the front.</summary>
    public static int Real()
    {
        int errors = 0; using var view = new CanvasView(new CanvasOptions { Log = t => { errors++; Console.WriteLine("  " + t); }, Hidden = true });
        for (int n = 0; n < 6; n++)
        {
            var t = Stopwatch.StartNew(); view.Toggle(); long there = t.ElapsedMilliseconds; var s = view.Stats; t.Restart(); if (n % 2 == 0) view.Toggle(); else view.Fly((Direction)(n % 4)); if (view.IsOpen) { errors++; view.Close(false); }
            Console.WriteLine($"{s.Windows} windows: open and zoomed out in {there} ms, {s.PicturesPerSecond} pictures per second, longest gap {s.WorstGapMs} ms; back in {t.ElapsedMilliseconds} ms, {view.Stats.PicturesPerSecond} per second, longest gap {view.Stats.WorstGapMs} ms");
        }
        return errors;
    }

    /// <summary>Windows prints even a hidden window completely, with all live pictures in it. So the canvas can be checked by eye while nobody sees it.</summary>
    public static int Picture(string folder)
    {
        Directory.CreateDirectory(folder); var screens = Screen.All(); var apps = new List<Process>(); int n = 0;
        foreach (var (x, y, w, h) in screens) foreach (var (a, b, c, d) in new[] { (300, 160, 1300, 860), (900, 300, 1100, 700), (120, 90, 1700, 1100), (700, 420, 820, 560) }) apps.Add(Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--window {++n} {x + a} {y + b} {c} {d} --cloaked") { RedirectStandardOutput = true, RedirectStandardInput = true })!);
        foreach (var p in apps) p.StandardOutput.ReadLine();
        var ids = apps.Select(p => (uint)p.Id).ToHashSet(); using var view = new CanvasView(new CanvasOptions { Log = Console.WriteLine, Only = ids.Contains, Hidden = true });
        try { view.Toggle(); Thread.Sleep(200); int i = 0; foreach (var h in Screen.OwnWindows("JarvisDesktop.Canvas")) Screen.SaveWindow(h, Path.Combine(folder, $"canvas-{++i}.bmp")); Console.WriteLine($"{i} pictures of {screens.Count} screens"); }
        finally { view.Close(false); foreach (var p in apps) { try { p.Kill(); } catch (InvalidOperationException) { } } }
        return 0;
    }

    public static int Run(int count, string? shots)
    {
        uint before = Input(); bool Somebody() => Input() != before;
        var places = new[] { (0, 0, 2560, 1400), (300, 160, 1300, 860), (0, 0, 2560, 1400), (900, 300, 1100, 700), (120, 90, 1700, 1100), (700, 420, 820, 560), (200, 200, 1500, 900), (1000, 100, 1300, 1000) };
        var apps = Enumerable.Range(0, count).Select(i => { var (x, y, w, h) = places[i % places.Length]; return Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--window {i + 1} {x + i / places.Length * 60} {y} {w} {h}") { RedirectStandardOutput = true, RedirectStandardInput = true })!; }).ToList();
        foreach (var p in apps) p.StandardOutput.ReadLine();
        var ids = apps.Select(p => (uint)p.Id).ToHashSet(); var results = new List<object>();
        var view = new CanvasView(new CanvasOptions { Log = Console.WriteLine, Only = ids.Contains });
        void Wait(int ms) { for (var t = Stopwatch.StartNew(); t.ElapsedMilliseconds < ms; Thread.Sleep(5)) while (Program.PeekMessage(out var m, 0, 0, 0, 1)) { Program.TranslateMessage(ref m); Program.DispatchMessage(ref m); } }
        try
        {
            foreach (var (name, act) in new (string, Action)[] { ("all windows", view.Toggle), ("back", view.Toggle), ("fly right", () => view.Fly(Direction.Right)), ("fly down", () => view.Fly(Direction.Down)), ("fly left", () => view.Fly(Direction.Left)), ("all windows again", view.Toggle) })
            {
                if (Somebody()) { Console.WriteLine("Stopped: somebody uses the PC."); break; }
                act(); var s = view.Stats; results.Add(new { name, s.Frames, s.PicturesPerSecond, s.WorstGapMs, s.Windows, open = view.IsOpen });
                Wait(500); if (shots != null && view.IsOpen) { Directory.CreateDirectory(shots); Screen.Save(Path.Combine(shots, name.Replace(' ', '-') + ".bmp")); } Wait(300);
            }
        }
        finally { view.Dispose(); foreach (var p in apps) { try { p.Kill(); } catch (InvalidOperationException) { } } }
        Console.WriteLine(JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true })); return 0;
    }
}
