using System.Diagnostics;
using System.Runtime.InteropServices;
using JarvisDesktop.Bars;
using JarvisDesktop.Canvas;

// bars-demo --launcher dir [--type "text"] [--at 0.5]   the launcher as a picture, also in the middle of opening. Nothing is seen on the screen
// bars-demo --behave canvas-demo.exe       does the dock follow windows, does everything step aside and come back. Nothing is seen on the screen
// bars-demo --visible dir [--cover canvas-demo.exe]    12 seconds on the real screen. Stops when somebody uses the PC. Only bar and dock are photographed
// bars-demo --together file.bmp --windows canvas-demo.exe   everything on one picture: wallpaper, all windows, bar, dock
// bars-demo --all-icons file.bmp           the whole icon family on one picture
// bars-demo --cycle          the same things again and again: the memory must not grow
// bars-demo --facts          what the bar and the dock know about this PC. Only numbers and lengths, no names
// bars-demo --picture dir --look "island float" [--wall file.bmp] [--colors "accent on tint"]   bar and dock on a wallpaper, nothing is seen on the screen
static class Program
{
    [DllImport("user32.dll")] static extern int GetGuiResources(nint process, int kind);
    static double Memory() { using var p = Process.GetCurrentProcess(); return Math.Round(p.PrivateMemorySize64 / 1048576.0, 1); }
    [STAThread]
    static int Main(string[] a)
    {
        string? Opt(string n) { int i = Array.IndexOf(a, "--" + n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        if (a.Contains("--facts")) return Facts();
        if (a.Contains("--weigh")) return Weigh();
        if (a.Contains("--music")) return Music();
        if (Opt("cycle-bars") is { } times) return CycleBars(int.Parse(times));
        if (a.Contains("--cycle")) return Cycle();
        if (Opt("all-icons") is { } sheet) { var names = Icons.All.Keys.ToList(); using var p = new Paper(13 * 74, (names.Count + 12) / 13 * 74); p.Draw(d => { d.Fill(Box.At(0, 0, p.Width, p.Height), 0, 0xFF1E3712); for (int i = 0; i < names.Count; i++) d.Icon(names[i], i % 13 * 74 + 13, i / 13 * 74 + 13, 48, 0xFFF1F3F0); }); Bmp.Save(p, sheet); Console.WriteLine(string.Join(" ", names)); return 0; }
        if (a.Contains("--starts")) return Starts();
        if (Opt("together") is { } one) return Together.Run(one, Opt("look") ?? "island float", Opt("colors") ?? "9DBD94 10200C 182C0F", Opt("windows")!);
        if (Opt("behave") is { } windows) return Behave.Run(windows);
        if (Opt("visible") is { } shots) return Visible.Run(shots, Opt("look") ?? "island float", Opt("colors") ?? "9DBD94 10200C 182C0F", Opt("cover"));
        if (a.Contains("--time")) { var t = Stopwatch.StartNew(); void Lap(string what) { Console.WriteLine($"{t.ElapsedMilliseconds,6} ms  {what}"); t.Restart(); } Ready(); Lap("drawing"); Ink.Measure("17:32", new("Segoe UI Variable Display", 700, 28)); Lap("first text"); Glass.Take(); Lap("glass"); Apps.Pinned(); Lap("pinned apps"); var n = new Net(() => { }); Lap("network"); var d = new Desktops(() => { }); Lap("desktops"); var s = new Sound(() => { }); Lap("sound"); var m = new Media(() => { }); Lap("music"); Paper p; (p = new Paper(900, 60)).Draw(x => { foreach (string i in Icons.All.Keys) x.Icon(i, 5, 5, 25, 0xFFFFFFFF); }); Lap("all icons drawn"); return 0; }
        if (a.Contains("--icons")) return Bars.Helper(a[1], int.Parse(a[2]));
        if (a.Contains("--apps")) return Bars.ListPrograms(a[1], int.Parse(a[2]));
        if (Opt("launcher") is { } where) return Show.Launcher(where, Opt("wall"), Opt("colors") ?? "9DBD94 10200C 182C0F", Opt("type") ?? "", double.Parse(Opt("at") ?? "1", System.Globalization.CultureInfo.InvariantCulture));
        if (Opt("picture") is { } to) return Show.Picture(to, Opt("look") ?? "island float", Opt("wall"), Opt("colors") ?? "9DBD94 10200C 182C0F");
        return 1;
    }
    /// <summary>Follows the music for 14 seconds. Shows the text only of the test song.</summary>
    static int Music()
    {
        var t = Stopwatch.StartNew(); Media? m = null; string Safe(string s) => s.StartsWith("Test ") ? s : s.Length + " letters";
        void Say() { if (m == null) return; int size = 0; if (m.Cover is { } c) { using var p = Picture.Square(c, 34); size = p?.Width ?? -1; } Console.WriteLine($"{t.ElapsedMilliseconds,6} ms: playing {m.Playing}, title \"{Safe(m.Title)}\", artist \"{Safe(m.Artist)}\", cover {m.Cover?.Length ?? 0} bytes, drawn {size} px"); }
        m = new Media(Say); while (t.ElapsedMilliseconds < 14000) Thread.Sleep(100); Say(); var u = Stopwatch.StartNew(); m.Dispose(); Console.WriteLine($"closed in {u.ElapsedMilliseconds} ms"); return 0;
    }
    static unsafe void Ready() => _ = Ink.Target;
    /// <summary>Does the same things again and again: nothing may grow.</summary>
    static int Cycle()
    {
        void Round(string what, Action job) { var line = new List<double> { Memory() }; for (int i = 0; i < 5; i++) { job(); Show.Pump(30); GC.Collect(); GC.WaitForPendingFinalizers(); line.Add(Memory()); } Console.WriteLine($"{what,-22} {string.Join("  ", line)}"); }
        Round("pinned apps", () => Apps.Pinned()); Round("glass", () => Glass.Take()); Round("drawing", () => { using var p = new Paper(900, 60); p.Draw(d => { d.Text("17:32", new("Segoe UI Variable Display", 700, 28), Box.At(0, 0, 200, 60), 0xFFFFFFFF); d.Icon("wifi", 300, 10, 25, 0xFFFFFFFF); }); Ink.Close(); });
        Round("sound", () => { var s = new Sound(() => { }); Show.Pump(100); s.Dispose(); }); Round("music", () => { var s = new Media(() => { }); Show.Pump(200); s.Dispose(); }); Round("network", () => { var s = new Net(() => { }); Show.Pump(50); s.Dispose(); }); Round("desktops", () => { var s = new Desktops(() => { }); Show.Pump(30); s.Dispose(); });
        string Loaded(string n) => Process.GetCurrentProcess().Modules.Cast<ProcessModule>().Any(m => m.ModuleName.StartsWith(n, StringComparison.OrdinalIgnoreCase)) ? "yes" : "no"; void Who(string when) => Console.WriteLine($"   {when}: warp {Loaded("D3D10Warp")}, d3d11 {Loaded("d3d11")}, rivatuner {Loaded("RTSS")}, threads {Process.GetCurrentProcess().Threads.Count}, {Memory()} MB");
        Who("before pictures"); var dots = new byte[48 * 48 * 4]; Round("picture shown", () => { using var p = new Paper(900, 60); using var q = new Picture(dots, 48, 48); p.Draw(d => d.Show(q, Box.At(3, 3, 48, 48))); }); Who("after"); Round("picture as brush", () => { using var p = new Paper(900, 60); using var q = new Picture(dots, 48, 48); p.Draw(d => d.Fill(Box.At(3, 3, 400, 48), 20, q, Box.At(0, 0, 500, 60))); }); Who("after");
        Sheet.Hidden = true; Round("window", () => { using var e = new Edge(_ => { }); e.At(new() { Right = 400, Bottom = 2 }); }); Who("after");
        using var bars = new Bars(new() { Folder = Path.Combine(Path.GetTempPath(), "jarvis-bars-test"), StartHelper = Show.Helper, Hidden = true, Log = Console.WriteLine }); Who("bars made"); var on = Show.Style("island float", "9DBD94 10200C 182C0F"); Round("bar and dock", () => { bars.Show(on); Show.Pump(500); bars.Show(on with { Bar = "taskbar", Dock = "none" }); }); return 0;
    }
    /// <summary>The whole bar, dock and launcher again and again: after some rounds the memory has to stay where it is.</summary>
    static int CycleBars(int times)
    {
        using var bars = new Bars(new() { Folder = Path.Combine(Path.GetTempPath(), "jarvis-bars-test"), StartHelper = Show.Helper, Hidden = true, Only = _ => false, Log = Console.WriteLine }); var on = Show.Style("island float", "9DBD94 10200C 182C0F"); var line = new List<string>(); const nint me = -1;
        for (int i = 1; i <= times; i++) { bars.Show(on); Show.Pump(120); bars.Launch(bars.Stages[0]); Show.Pump(330); bars.Launch(bars.Stages[0]); Show.Pump(330); bars.Show(on with { Bar = "taskbar", Dock = "none" }); GC.Collect(); GC.WaitForPendingFinalizers(); if (i % 5 == 0) line.Add($"{i}: {Memory()} MB, {GetGuiResources(me, 0)} drawing objects, {Process.GetCurrentProcess().HandleCount} handles"); } Console.WriteLine(string.Join("\n", line)); return 0;
    }
    /// <summary>Builds the bar 60 times from zero and checks at random moments that nothing on it is missing.</summary>
    static int Starts()
    {
        int wrong = 0; var r = new Random(); using var bars = new Bars(new() { Folder = Path.Combine(Path.GetTempPath(), "jarvis-bars-test"), StartHelper = Show.Helper, Hidden = true, Only = _ => false, Log = t => { wrong++; Console.WriteLine(t); } }); string[] looks = ["island none", "corners none", "strip none solid"];
        for (int n = 0; n < 60; n++)
        {
            bars.Show(Show.Style(looks[n % 3], "9DBD94 10200C 182C0F")); for (int i = 0; i < 4; i++) { Show.Pump(r.Next(60)); foreach (var s in bars.Sheets.OfType<Strip>()) foreach (string m in s.Missing()) { wrong++; Console.WriteLine($"start {n}, look {looks[n % 3]}, moment {i}: {m}"); if (wrong < 3) Bmp.Save(s.Paper!, Path.Combine(Path.GetTempPath(), "jarvis-bars-test", $"missing-{Environment.ProcessId}-{wrong}.bmp")); } }
        }
        Console.WriteLine($"60 starts, {wrong} times something was missing"); return wrong;
    }
    static int Weigh()
    {
        const nint me = -1; void Say(string what) => Console.WriteLine($"{what,-34}{Memory(),6} MB, {Process.GetCurrentProcess().Modules.Count} files loaded, drawing objects {GetGuiResources(me, 0)}");
        Say("start"); var windows = WindowList.Read(); Say("list of windows"); foreach (var w in windows) Apps.Of(w.Handle, w.Title); Say("programs of the windows"); var pins = Apps.Pinned(); Say("pinned apps");
        Ready(); Say("drawing ready"); using (var p = new Paper(900, 60)) { p.Draw(d => { d.Text("17:32", new("Segoe UI Variable Display", 700, 28), Box.At(0, 0, 200, 60), 0xFFFFFFFF); d.Icon("wifi", 300, 10, 25, 0xFFFFFFFF); }); } Say("one drawing with text");
        for (int r = 0; r < 3; r++) { foreach (var p in pins) for (int i = 0; i < 10; i++) Apps.IconPixels(p.Target, 49, out _, out _); Say("icons, round " + (r + 1)); }
        var g = Glass.Take(); Say("glass"); GC.Collect(); GC.WaitForPendingFinalizers(); Say("cleaned"); GC.KeepAlive(g); return 0;
    }
    static int Facts()
    {
        Console.WriteLine($"start: {Memory()} MB private"); int changes = 0, songs = 0; var t = Stopwatch.StartNew(); const nint me = -1;
        using var sound = new Sound(() => changes++); using var media = new Media(() => songs++); using var net = new Net(() => { }); using var desks = new Desktops(() => { }); var load = new Load();
        Thread.Sleep(1500); load.Read(); Console.WriteLine($"sound: there {sound.Available}, volume {sound.Volume}, muted {sound.Muted}, news {changes}"); Console.WriteLine($"music: playing {media.Playing}, title {media.Title.Length} letters, artist {media.Artist.Length}, cover {media.Cover?.Length ?? 0} bytes, news {songs}");
        Console.WriteLine($"network: {net.Link}; desktops: {desks.Count}, in front {desks.Current}; processor {load.Percent}%   ({Memory()} MB)");
        t.Restart(); var pins = Apps.Pinned(); Console.WriteLine($"pinned: {pins.Count}, with program {pins.Count(p => p.Exe != null)}, with id {pins.Count(p => p.Id != null)}   ({t.ElapsedMilliseconds} ms)");
        t.Restart(); var windows = WindowList.Read(); var owners = windows.Select(w => Apps.Of(w.Handle, w.Title)).ToList(); Console.WriteLine($"windows: {windows.Count}, known {owners.Count(o => o != null)}, of pinned apps {owners.Count(o => o != null && pins.Any(p => Apps.Same(p, o)))}   ({t.ElapsedMilliseconds} ms)");
        t.Restart(); int good = 0, before = GetGuiResources(me, 0); foreach (var p in pins) for (int i = 0; i < 10; i++) { var icon = Apps.IconPixels(p.Target, 49, out _, out _); if (icon != null && i == 0) good++; } Console.WriteLine($"icons: {good} of {pins.Count}, {t.ElapsedMilliseconds / 10} ms for all, drawing objects {before} -> {GetGuiResources(me, 0)}   ({Memory()} MB)");
        t.Restart(); using (var glass = new Holder(Glass.Take())) Console.WriteLine($"glass: {(glass.It != null ? "there" : "missing")}, {t.ElapsedMilliseconds} ms   ({Memory()} MB)"); GC.Collect(); Console.WriteLine($"after cleaning: {Memory()} MB"); return 0;
    }
    sealed record Holder(Glass? It) : IDisposable { public void Dispose() { } }
}

static class Bmp
{
    public static void Save(Paper p, string file) { using var f = new BinaryWriter(File.Create(file)); f.Write((ushort)0x4D42); f.Write(54 + p.Pixels.Length); f.Write(0); f.Write(54); f.Write(40); f.Write(p.Width); f.Write(-p.Height); f.Write((ushort)1); f.Write((ushort)32); f.Write(0); f.Write(p.Pixels.Length); f.Write(0L); f.Write(0L); f.Write(p.Pixels); }
}

/// <summary>Bar and dock are built like in the real app, but invisible. Their papers are laid over a wallpaper and saved.</summary>
static class Show
{
    [DllImport("gdi32.dll")] static extern bool BitBlt(nint d, int x, int y, int w, int h, nint s, int sx, int sy, uint r); [DllImport("msimg32.dll")] static extern bool AlphaBlend(nint d, int x, int y, int w, int h, nint s, int sx, int sy, int sw, int sh, uint f);
    [DllImport("user32.dll")] static extern nint GetShellWindow(); [DllImport("user32.dll")] static extern bool PrintWindow(nint h, nint dc, uint how);
    public static void Pump(int ms) { for (var t = Stopwatch.StartNew(); t.ElapsedMilliseconds < ms; Thread.Sleep(3)) while (Native.PeekMessage(out var m, 0, 0, 0, 1)) { Native.TranslateMessage(ref m); Native.DispatchMessage(ref m); } }
    public static Process? Helper(string arguments) => Process.Start(new ProcessStartInfo(Environment.ProcessPath!, arguments) { CreateNoWindow = true });
    public static Style Style(string look, string colors) { var l = look.Split(' '); var c = colors.Split(' ').Select(x => Convert.ToUInt32(x, 16)).ToArray(); return new(l[0], l[1], !look.Contains("solid"), c[0], c[1], c[2], .16); }

    public static int Launcher(string folder, string? wall, string colors, string text, double at)
    {
        Directory.CreateDirectory(folder); var log = new List<string>(); using var bars = new Bars(new() { Folder = Path.Combine(Path.GetTempPath(), "jarvis-bars-test"), StartHelper = Helper, Hidden = true, Only = _ => false, Log = log.Add, Ground = _ => ([(new(300, 200, 1100, 760), true), (new(1500, 260, 900, 700), false), (new(-1300, 100, 1400, 900), false), (new(2700, -500, 1200, 1000), false), (new(500, 1300, 1600, 800), false)], new(0, 0, 2560, 1440)) }); bars.Show(Style("island float", colors), own: true); Pump(200); var l = bars.Launcher!; var t = Stopwatch.StartNew(); while (l.Busy && t.ElapsedMilliseconds < 45000) Pump(100); Console.WriteLine($"list of programs ready after {t.ElapsedMilliseconds} ms");
        var s = bars.Main.Screen; using var all = new Paper(s.Width, s.Height); if (wall != null) { using var f = File.OpenRead(wall); f.Position = 54; var line = new byte[s.Width * 4]; for (int y = 0; y < s.Height; y++) { f.ReadExactly(line); line.CopyTo(all.Pixels[((s.Height - 1 - y) * s.Width * 4)..]); } bars.Pretend(new Glass(all.Pixels, s.Left, s.Top, s.Width, s.Height, 8)); }
        t.Restart(); bars.Launch(bars.Stages[0]); long opened = t.ElapsedMilliseconds; Pump(700); t.Restart(); if (text.Length > 0) l.Try(text); long found = t.ElapsedMilliseconds; Pump(600); Console.WriteLine($"opened in {opened} ms, {l.Results.Count} lines, search took {found} ms: " + string.Join(", ", l.Results.Take(7).Select(r => text.StartsWith('/') ? r.Kind.ToString() : $"{r.Name} ({r.About})")));
        var p = l.Paper!; using var drop = new Paper(p.Width, p.Height); if (at < 1) { t.Restart(); for (int i = 0; i < 50; i++) Water.Fill(drop.Pixels, p.Pixels, p.Width, p.Height, p.Width * .5, p.Height * .8, at); Console.WriteLine($"one picture of the drop: {t.Elapsed.TotalMilliseconds / 50:0.00} ms for {p.Width} x {p.Height}"); }
        foreach (var x in bars.Sheets) if (x.Paper is { } q && x.In > .5) AlphaBlend(all.Dc, x.Place.Left - s.Left, x.Place.Top - s.Top, q.Width, q.Height, x == l && at < 1 ? drop.Dc : q.Dc, 0, 0, q.Width, q.Height, 0x01FF0000);
        Bmp.Save(all, Path.Combine(folder, "launcher.bmp")); l.Press(0x1B); Pump(500); Console.WriteLine($"closed: {!l.IsOpen}, dock back: {bars.Pieces.Dock!.In == 1}"); foreach (string x in log) Console.WriteLine("  " + x); return log.Count;
    }

    [DllImport("user32.dll")] static extern nint SendMessage(nint h, uint m, nint w, nint l);
    /// <summary>A mouse message to one piece, at this part of its width and height.</summary>
    static void Poke(Sheet s, double x, double y, uint message) { SendMessage(s.Hwnd, 0x200, 0, At()); if (message != 0x200) SendMessage(s.Hwnd, message, 0, At()); nint At() => (int)(s.Place.Width * x) | (int)(s.Place.Height * y) << 16; }
    public static int Picture(string folder, string look, string? wall, string colors)
    {
        Directory.CreateDirectory(folder); var log = new List<string>(); using var bars = new Bars(new() { Folder = Path.Combine(Path.GetTempPath(), "jarvis-bars-test"), StartHelper = Helper, Hidden = true, Only = _ => false, Log = log.Add, Ground = _ => ([(new(300, 200, 1100, 760), true), (new(1500, 260, 900, 700), false), (new(-1300, 100, 1400, 900), false), (new(2700, -500, 1200, 1000), false), (new(500, 1300, 1600, 800), false)], new(0, 0, 2560, 1440)) });
        var t = Stopwatch.StartNew(); bars.Show(Style(look, colors)); long built = t.ElapsedMilliseconds; Pump(300); while (bars.Pieces.Dock is { Ready: false } && t.ElapsedMilliseconds < 6000) Pump(100); long ready = t.ElapsedMilliseconds; var s = bars.Main.Screen;
        using var all = new Paper(s.Width, s.Height); if (wall != null) { using var f = File.OpenRead(wall); f.Position = 54; var line = new byte[s.Width * 4]; for (int y = 0; y < s.Height; y++) { f.ReadExactly(line); line.CopyTo(all.Pixels[((s.Height - 1 - y) * s.Width * 4)..]); } bars.Pretend(new Glass(all.Pixels, s.Left, s.Top, s.Width, s.Height, 8)); Pump(50); }
        else { using var desk = new Paper(5120, 1440); PrintWindow(GetShellWindow(), desk.Dc, 2); BitBlt(all.Dc, 0, 0, s.Width, s.Height, desk.Dc, 2560, 0, 0xCC0020); }
        if (look.Contains("tips")) { var (b, d) = bars.Pieces; if (d != null) Poke(d, .3, .5, 0x200); if (b != null) Poke(b.Sheets.Last(), .75, .5, 0x200); Pump(900); } if (look.Contains("menu")) { var (b, d) = bars.Pieces; if (d != null) Poke(d, .5, .5, 0x205); if (b != null) Poke(b.Sheets.Last(), .97, .5, 0x202); Pump(500); foreach (var m in bars.Sheets.Where(x => x.GetType().Name == "Menu")) Poke(m, .5, .75, 0x200); Pump(100); }
        foreach (var x in bars.Sheets) if (x.Paper is { } p && x.In > .5) AlphaBlend(all.Dc, x.Place.Left - s.Left, x.Place.Top - s.Top, p.Width, p.Height, p.Dc, 0, 0, p.Width, p.Height, 0x01FF0000);
        Bmp.Save(all, Path.Combine(folder, look.Replace(' ', '-') + ".bmp")); Console.WriteLine($"{look}: built in {built} ms, icons after {ready} ms, " + string.Join(", ", bars.Sheets.Select(x => $"{x.GetType().Name} {x.Place.Width}x{x.Place.Height} in {x.In}"))); foreach (string l in log) Console.WriteLine("  " + l); return log.Count;
    }
}

/// <summary>Bar and dock with invisible test windows: what is open, what covers the dock, menus by mouse and keyboard, no leftovers.</summary>
static class Behave
{
    [DllImport("user32.dll")] static extern nint SendMessage(nint h, uint m, nint w, nint l); [DllImport("user32.dll")] static extern int GetGuiResources(nint process, int kind);
    static int _wrong; static void Check(string what, bool ok) { Console.WriteLine($"  {(ok ? "ok   " : "WRONG")} {what}"); if (!ok) _wrong++; }

    public static int Run(string exe)
    {
        var log = new List<string>(); var ids = new HashSet<uint>(); int windowOpened = 0, canvas = 0; const nint me = -1; List<string>? chosen = null;
        (Process P, nint H) Window(int n, int x, int y, int w, int h) { var p = Process.Start(new ProcessStartInfo(exe, $"--window {n} {x} {y} {w} {h} --cloaked") { RedirectStandardOutput = true, RedirectStandardInput = true, CreateNoWindow = true })!; ids.Add((uint)p.Id); return (p, nint.Parse(p.StandardOutput.ReadLine()!)); }
        var bars = new Bars(new() { Folder = Path.Combine(Path.GetTempPath(), "jarvis-bars-test"), StartHelper = Show.Helper, Hidden = true, Only = ids.Contains, Log = log.Add, OpenWindow = () => windowOpened++, AllWindows = () => canvas++, AppsChosen = l => chosen = l }); var made = new List<Process>();
        void Look() { bars.Soon(5); Show.Pump(450); }
        try
        {
            bars.Show(Show.Style("island float", "9DBD94 10200C 182C0F")); Show.Pump(500); var (bar, dock) = bars.Pieces; int pins = dock!.Count; Check("bar and dock are in view", dock.In == 1 && bar!.Sheets.All(s => s.In == 1)); Check($"{pins} pinned apps, none of them open", pins > 0 && dock.Open == 0);
            var holes = new Dictionary<string, int>(); for (int i = 0; i < 300; i++) { foreach (var x in bar!.Sheets.Cast<Strip>()) { x.Refresh(); foreach (string h in x.Missing()) holes[h] = holes.GetValueOrDefault(h) + 1; } if (i % 10 == 0) Show.Pump(15); } Check("300 times drawn, every part can be seen" + string.Concat(holes.Select(h => $"; missing {h.Value} times: {h.Key}")), holes.Count == 0);
            var one = Window(1, 200, 200, 900, 600); made.Add(one.P); Look(); Check("a new window: one more app in the dock", dock.Count == pins + 1 && dock.Open == 1); Check("it does not touch the dock: the dock stays", dock.In == 1);
            var two = Window(2, 300, 250, 900, 600); made.Add(two.P); Look(); Check("a second window of the same program: no new icon", dock.Count == pins + 1 && dock.Open == 1);
            Native.SetWindowPos(one.H, 0, 700, 700, 1200, 740, 0x14); Look(); Check("a window covers the dock: the dock goes away", dock.In == 0); Check("the bar stays", bar!.Sheets.All(s => s.In == 1));
            bars.CanvasOpen = true; Show.Pump(400); Check("view of all windows: the dock is there", dock.In == 1); bars.CanvasOpen = false; Show.Pump(400); Check("and away again", dock.In == 0);
            Native.ShowWindow(one.H, 6); Look(); Check("the window is minimized: the dock comes back", dock.In == 1 && dock.Open == 1);
            // giving way, and the mouse at the edge
            var main = bars.Stages[0]; var screen = main.Screen; var middle = new Native.POINT { X = screen.Left + screen.Width / 2, Y = screen.Top }; Bars.Hand = new() { X = screen.Left + 600, Y = screen.Top + 700 }; void Touch(Sheet e) => SendMessage(e.Hwnd, 0x200, 0, 50); var wide = Window(3, screen.Left + 300, screen.Top + 10, 1900, 600); made.Add(wide.P); Look(); Check("a window lies below the bar: the bar makes room", bar!.Sheets.All(x => x.In == 0) && dock.In == 1); Check("now the upper edge notices the mouse", main.Above is { Wanted: true } && main.Below is { Wanted: false });
            Bars.Hand = middle; Touch(main.Above!); Show.Pump(120); Check("a short touch does nothing", bar.Sheets.All(x => x.In == 0)); Show.Pump(500); Check("the mouse stays there: the bar comes", bar.Sheets.All(x => x.In == 1)); Show.Pump(700); Check("it stays as long as the mouse is there", bar.Sheets.All(x => x.In == 1)); Bars.Hand = new() { X = screen.Left + 600, Y = screen.Top + 700 }; Show.Pump(900); Check("and goes again", bar.Sheets.All(x => x.In == 0));
            bars.Show(Show.Style("island float", "9DBD94 10200C 182C0F") with { BarShow = "always", DockShow = "edge" }); Show.Pump(500); (bar, dock) = bars.Pieces; Check("\"always\": the bar stays over every window, \"edge\": the dock is away", bar!.Sheets.All(x => x.In == 1) && dock!.In == 0 && bars.Stages[0].Above == null); Bars.Hand = middle with { Y = screen.Bottom - 1 }; Touch(bars.Stages[0].Below!); Show.Pump(700); Check("the mouse at the lower edge calls the dock", dock!.In == 1); Bars.Hand = new() { X = screen.Left + 600, Y = screen.Top + 700 }; Show.Pump(900); Check("without the mouse it goes", dock.In == 0); wide.P.Kill(); Show.Pump(300);
            // which apps, and on which screens
            bars.Show(Show.Style("island float", "9DBD94 10200C 182C0F") with { DockOn = "all" }); Show.Pump(500); Look(); (bar, dock) = bars.Pieces; Check("every screen has a dock with the same apps", bars.Stages.All(x => x.Dock is { In: 1 } k && k.Count == dock!.Count)); var first = bars.Chosen[0]; Check("an app is taken out", !bars.Toggle(first.Target) && bars.Stages.All(x => x.Dock!.Count == pins) && chosen?.Count == pins - 1); Check("and taken in again, now as the last one", bars.Toggle(first.Target) && bars.Chosen[^1].Target == first.Target && chosen!.Count == pins); bars.Show(Show.Style("island float", "9DBD94 10200C 182C0F") with { BarOn = "1", DockOn = "1" }); Show.Pump(300); Check("only on the left screen", bars.Stages.Count(x => x.Bar != null) == 1 && bars.Stages.MinBy(x => x.Screen.Left) is { Bar: not null, Dock: not null }); bars.Show(Show.Style("island float", "9DBD94 10200C 182C0F")); Show.Pump(500); Look(); (bar, dock) = bars.Pieces;
            var s = bar!.Sheets.First(); Poke(s, 25, 0x202); Show.Pump(50); Check("click on the left icon opens our window", windowOpened == 1); Check("a click on the dot of this desktop shows all windows", Dot(s) && canvas == 1); Poke(s, s.Place.Width - 30, 0x202); Show.Pump(400); Check("the power menu opens", bars.MenuOpen);
            foreach (int key in new[] { 0x28, 0x28, 0x28, 0x0D }) Key(key); Show.Pump(50); Check("one Enter on \"Sign out\" does nothing yet, it asks again", bars.MenuOpen); Key(0x1B); Show.Pump(400); Check("Esc closes the menu", !bars.MenuOpen);
            // every screen has its own bar, and a full-screen program only counts on its own screen
            foreach (var st in bars.Stages) { var b = st.Bar!.Sheets.Single(); Check($"{(st.Main ? "main" : "other")} screen: the bar hangs in the middle of its upper edge ({b.Place.Left}, {b.Place.Top}, {b.Place.Width} x {b.Place.Height})", b.Place.Top == st.Screen.Top && Math.Abs(b.Place.Left + b.Place.Right - st.Screen.Left - st.Screen.Right) <= 1 && b.In == 1); }
            if (bars.Stages.FirstOrDefault(s => !s.Main) is { } other) { var r = other.Screen; var big = Process.Start(new ProcessStartInfo(exe, $"--window 9 {r.Left} {r.Top} {r.Width} {r.Height} --full --cloaked") { RedirectStandardOutput = true, RedirectStandardInput = true, CreateNoWindow = true })!; ids.Add((uint)big.Id); made.Add(big); big.StandardOutput.ReadLine(); Look(); Check("a full-screen program on the other screen: only the bar there goes away", other.Bar!.Sheets.All(x => x.In == 0) && bars.Pieces.Bar!.Sheets.All(x => x.In == 1)); big.Kill(); Show.Pump(300); Look(); Check("and comes back", bars.Stages.First(s => !s.Main).Bar!.Sheets.All(x => x.In == 1)); bars.Show(Show.Style("island float", "9DBD94 10200C 182C0F") with { BarOn = "main" }); Show.Pump(300); Check("only on the main screen, when the user wants that", bars.Stages.Count(s => s.Bar != null) == 1); bars.Show(Show.Style("island float", "9DBD94 10200C 182C0F")); Show.Pump(400); (bar, dock) = bars.Pieces; }
            // the launcher
            var l = bars.Launcher!; bars.Launch(bars.Stages[0]); Show.Pump(700); Check($"the launcher is open with {l.Results.Count} programs, the dock makes room", l.IsOpen && l.In == 1 && l.Results.Count > 10 && bars.Pieces.Dock!.In == 0); foreach (char c in "show all") SendMessage(l.Hwnd, 0x102, c, 0); Check("typing finds the command", l.Results[0].Name == "Show all windows"); int was = canvas; l.Press(0x0D); Show.Pump(500); Check("Enter does it, the launcher closes, the dock is back", canvas == was + 1 && !l.IsOpen && bars.Pieces.Dock!.In == 1);
            bars.Launch(bars.Stages[0]); Show.Pump(400); l.Try("shut down"); l.Press(0x0D); Show.Pump(50); Check("\"Shut down\" asks once more", l.IsOpen); l.Press(0x28); l.Press(0x26); l.Press(0x1B); Show.Pump(500); Check("Esc closes it, its memory is free again", !l.IsOpen && l.Paper == null); Check("a program line is split into program and rest", Launcher.Split("\"C:\\a b\\c.exe\" -x 1") == (@"C:\a b\c.exe", "-x 1") && Launcher.Split("notepad a.txt") == ("notepad", "a.txt") && Launcher.Split(@"C:\Windows") == (@"C:\Windows", null));
            two.P.Kill(); one.P.Kill(); Show.Pump(300); Look(); Check("windows closed: only the pinned apps are left", dock!.Count == pins && dock.Open == 0);
            for (int i = 0; i < 3; i++) Cycle(); int gdi = GetGuiResources(me, 0), user = GetGuiResources(me, 1); for (int i = 0; i < 8; i++) Cycle(); int g2 = GetGuiResources(me, 0), u2 = GetGuiResources(me, 1); Check($"looks changed 8 times: no leftovers (drawing objects {gdi} -> {g2}, windows {user} -> {u2})", g2 <= gdi + 1 && u2 <= user + 1);
            bars.Show(Show.Style("taskbar none", "9DBD94 10200C 182C0F")); Show.Pump(100); Check("\"My Windows\": nothing of us is left", !bars.Sheets.Any());
        }
        finally { bars.Dispose(); foreach (var p in made) { try { p.Kill(); } catch (InvalidOperationException) { } } }
        foreach (string l in log) { Console.WriteLine("  " + l); _wrong++; } Console.WriteLine(_wrong == 0 ? "all fine" : _wrong + " wrong"); return _wrong == 0 ? 0 : 1;

        void Cycle() { foreach (string look in new[] { "strip side solid", "corners none", "island float" }) { bars.Show(Show.Style(look, "9DBD94 10200C 182C0F")); Show.Pump(60); if (look != "corners none") { bars.Launch(bars.Stages[0]); Show.Pump(40); } } }
        void Poke(Sheet s, int x, uint message) { nint at = x | s.Place.Height / 2 << 16; SendMessage(s.Hwnd, 0x200, 0, at); SendMessage(s.Hwnd, message, 0, at); }
        void Key(int key) { foreach (var m in bars.Sheets.OfType<Menu>()) SendMessage(m.Hwnd, 0x100, key, 0); }
        bool Dot(Sheet s) { for (int x = s.Place.Width / 5; x < s.Place.Width / 2 && canvas == 0; x += 4) { int before = canvas; if (((Strip)s).TipAt(x) == "All windows") Poke(s, x, 0x202); } Show.Pump(50); return true; }
    }
}

/// <summary>On the real screen: brightness, order above other windows, movement, full screen.</summary>
static class Visible
{
    [StructLayout(LayoutKind.Sequential)] struct LAST { public uint Size, Time; } [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LAST l); [DllImport("user32.dll")] static extern nint WindowFromPoint(Native.POINT p); [DllImport("user32.dll")] static extern nint GetDC(nint h); [DllImport("user32.dll")] static extern int ReleaseDC(nint h, nint dc);
    [DllImport("gdi32.dll")] static extern bool BitBlt(nint d, int x, int y, int w, int h, nint s, int sx, int sy, uint r); [DllImport("user32.dll")] static extern bool SetForegroundWindow(nint h);
    static uint Input() { var l = new LAST { Size = 8 }; GetLastInputInfo(ref l); return l.Time; }
    static void Shot(string file, int x, int y, int w, int h) { using var p = new Paper(w, h); var dc = GetDC(0); BitBlt(p.Dc, 0, 0, w, h, dc, x, y, 0xCC0020); ReleaseDC(0, dc); Bmp.Save(p, file); }

    public static int Run(string folder, string look, string colors, string? exe)
    {
        Directory.CreateDirectory(folder); uint before = Input(); bool Somebody() { if (Input() == before) return false; Console.WriteLine("Stopped: somebody uses the PC."); return true; } Console.WriteLine($"nobody has used the PC for {(Environment.TickCount - before) / 1000} s, front window: {Native.ClassOf(Native.GetForegroundWindow())}");
        using var bars = new Bars(new() { Folder = Path.Combine(Path.GetTempPath(), "jarvis-bars-test"), StartHelper = Show.Helper, Log = t => Console.WriteLine("  " + t) }); var steps = new List<(double T, double In)>(); var clock = Stopwatch.StartNew();
        bars.Present = true; bars.Show(Show.Style(look, colors)); var (bar, dock) = bars.Pieces; Func<double, bool> watch = _ => { if (dock != null) steps.Add((clock.Elapsed.TotalMilliseconds, dock.In)); return Frames.Busy && steps.Count < 2000 && steps[^1].In is > 0 and < 1 || steps.Count < 3; }; Frames.Add(watch); Show.Pump(1500);
        void State(string when) => Console.WriteLine($"{when}: " + string.Join(", ", bars.Sheets.Select(s => $"{s.GetType().Name} {s.In:0.##}"))); State("shown"); var gaps = steps.Zip(steps.Skip(1), (a, b) => b.T - a.T).ToList(); if (gaps.Count > 3) Console.WriteLine($"coming in: {steps.Count} pictures in {steps[^1].T - steps[0].T:0} ms, longest gap {gaps.Max():0.0} ms");
        var m = bars.Main.Screen; int w = (int)(1000 * bars.Main.Unit / 1.3333), x = m.Left + (m.Width - w) / 2; Shot(Path.Combine(folder, "screen-bar.bmp"), x, m.Top, w, 90); Shot(Path.Combine(folder, "screen-dock.bmp"), x, m.Bottom - 130, w, 130);
        string At(int px, int py) { var h = WindowFromPoint(new() { X = px, Y = py }); return bars.Sheets.FirstOrDefault(s => s.Hwnd == h)?.GetType().Name ?? Native.ClassOf(h); } Console.WriteLine($"under the lowest line of pixels: {At(m.Left + m.Width / 2, m.Bottom - 1)} (middle), {At(m.Left + 60, m.Bottom - 1)} (left)");
        if (exe != null && !Somebody())
        {
            var big = Process.Start(new ProcessStartInfo(exe, $"--window 7 {m.Left} {m.Top} {m.Width} {m.Height} --full") { RedirectStandardOutput = true, RedirectStandardInput = true, CreateNoWindow = true })!; nint h = nint.Parse(big.StandardOutput.ReadLine()!); SetForegroundWindow(h); Show.Pump(900); State("full screen in front " + (Native.GetForegroundWindow() == h ? "(yes)" : "(no)")); big.Kill(); Show.Pump(900); State("full screen gone");
        }
        if (dock != null) for (int i = 0; i < 2 && !Somebody(); i++) { steps.Clear(); Frames.Add(watch); bars.Present = i == 1; Show.Pump(700); gaps = steps.Zip(steps.Skip(1), (a, b) => b.T - a.T).ToList(); if (gaps.Count > 3) Console.WriteLine($"{(i == 0 ? "going out" : "coming in")}: {steps.Count} pictures in {steps[^1].T - steps[0].T:0} ms, longest gap {gaps.Max():0.0} ms, middle {gaps.Order().ElementAt(gaps.Count / 2):0.0} ms"); }
        for (int i = 0; i < 25 && !Somebody(); i++) Show.Pump(100); State("end"); return 0;
    }
}

/// <summary>One picture of everything together: wallpaper, the view of all windows, bar and dock. Nothing is seen on the screen.</summary>
static class Together
{
    [DllImport("user32.dll")] static extern bool PrintWindow(nint h, nint dc, uint how); [DllImport("gdi32.dll")] static extern bool BitBlt(nint d, int x, int y, int w, int h, nint s, int sx, int sy, uint r); [DllImport("msimg32.dll")] static extern bool AlphaBlend(nint d, int x, int y, int w, int h, nint s, int sx, int sy, int sw, int sh, uint f);
    public static int Run(string file, string look, string colors, string exe)
    {
        var ids = new HashSet<uint>(); var made = new List<Process>(); var view = new CanvasView(new CanvasOptions { Hidden = true, Only = ids.Contains, Log = Console.WriteLine }); using var bars = new Bars(new() { Folder = Path.Combine(Path.GetTempPath(), "jarvis-bars-test"), StartHelper = Show.Helper, Hidden = true, Only = ids.Contains, Log = Console.WriteLine });
        try
        {
            int n = 0; foreach (var (x, y, w, h) in new[] { (300, 160, 1300, 860), (900, 300, 1100, 700), (120, 90, 1700, 1100), (700, 420, 820, 560), (200, 200, 1500, 900) }) { var p = Process.Start(new ProcessStartInfo(exe, $"--window {++n} {x} {y} {w} {h} --cloaked") { RedirectStandardOutput = true, RedirectStandardInput = true, CreateNoWindow = true })!; p.StandardOutput.ReadLine(); ids.Add((uint)p.Id); made.Add(p); }
            view.Opened += () => bars.CanvasOpen = true; bars.Show(Show.Style(look, colors)); Show.Pump(900); view.Options = view.Options with { Room = bars.RoomOn }; view.Toggle(); Show.Pump(500); var s = bars.Main.Screen; using var all = new Paper(s.Width, s.Height); nint main = 0;
            Native.EnumWindows((h, _) => { Native.GetWindowThreadProcessId(h, out uint pid); if (pid == Environment.ProcessId && Native.ClassOf(h) == "JarvisDesktop.Canvas" && Native.GetWindowRect(h, out var r) && r.Left == s.Left) main = h; return true; }, 0); PrintWindow(main, all.Dc, 2);
            foreach (var x in bars.Sheets) if (x.Paper is { } p && x.In > .5) AlphaBlend(all.Dc, x.Place.Left - s.Left, x.Place.Top - s.Top, p.Width, p.Height, p.Dc, 0, 0, p.Width, p.Height, 0x01FF0000); Bmp.Save(all, file); Console.WriteLine($"room {bars.RoomOn(bars.Stages[0].Monitor)}, {view.Stats.Windows} windows, missing on the bar: " + string.Join(", ", bars.Sheets.OfType<Strip>().SelectMany(x => x.Missing())));
        }
        finally { view.Dispose(); foreach (var p in made) { try { p.Kill(); } catch (InvalidOperationException) { } } }
        return 0;
    }
}
