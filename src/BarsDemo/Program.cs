using System.Diagnostics;
using System.Runtime.InteropServices;
using JarvisDesktop.Bars;
using JarvisDesktop.Canvas;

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
        if (a.Contains("--time")) { var t = Stopwatch.StartNew(); void Lap(string what) { Console.WriteLine($"{t.ElapsedMilliseconds,6} ms  {what}"); t.Restart(); } Ready(); Lap("drawing"); Ink.Measure("17:32", new("Segoe UI Variable Display", 700, 28)); Lap("first text"); Glass.Take(); Lap("glass"); Apps.Pinned(); Lap("pinned apps"); var n = new Net(() => { }); Lap("network"); var d = new Desktops(() => { }); Lap("desktops"); var s = new Sound(() => { }); Lap("sound"); var m = new Media(() => { }); Lap("music"); Paper p; (p = new Paper(900, 60)).Draw(x => { foreach (string i in Icons.All.Keys) x.Icon(i, 5, 5, 25, 0xFFFFFFFF); }); Lap("all icons drawn"); return 0; }
        if (a.Contains("--icons")) return Bars.Helper(a[1], int.Parse(a[2]));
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
    static int Weigh()
    {
        nint me = Process.GetCurrentProcess().Handle; void Say(string what) => Console.WriteLine($"{what,-34}{Memory(),6} MB, {Process.GetCurrentProcess().Modules.Count} files loaded, drawing objects {GetGuiResources(me, 0)}");
        Say("start"); var windows = WindowList.Read(); Say("list of windows"); foreach (var w in windows) Apps.Of(w.Handle, w.Title); Say("programs of the windows"); var pins = Apps.Pinned(); Say("pinned apps");
        Ready(); Say("drawing ready"); using (var p = new Paper(900, 60)) { p.Draw(d => { d.Text("17:32", new("Segoe UI Variable Display", 700, 28), Box.At(0, 0, 200, 60), 0xFFFFFFFF); d.Icon("wifi", 300, 10, 25, 0xFFFFFFFF); }); } Say("one drawing with text");
        for (int r = 0; r < 3; r++) { foreach (var p in pins) for (int i = 0; i < 10; i++) Apps.IconPixels(p.Target, 49, out _, out _); Say("icons, round " + (r + 1)); }
        var g = Glass.Take(); Say("glass"); GC.Collect(); GC.WaitForPendingFinalizers(); Say("cleaned"); GC.KeepAlive(g); return 0;
    }
    static int Facts()
    {
        Console.WriteLine($"start: {Memory()} MB private"); int changes = 0, songs = 0; var t = Stopwatch.StartNew(); nint me = Process.GetCurrentProcess().Handle;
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

    [DllImport("user32.dll")] static extern nint SendMessage(nint h, uint m, nint w, nint l);
    /// <summary>A mouse message to one piece, at this part of its width and height.</summary>
    static void Poke(Sheet s, double x, double y, uint message) { SendMessage(s.Hwnd, 0x200, 0, At()); if (message != 0x200) SendMessage(s.Hwnd, message, 0, At()); nint At() => (int)(s.Place.Width * x) | (int)(s.Place.Height * y) << 16; }
    public static int Picture(string folder, string look, string? wall, string colors)
    {
        Directory.CreateDirectory(folder); var log = new List<string>(); using var bars = new Bars(new() { Folder = Path.Combine(Path.GetTempPath(), "jarvis-bars-test"), StartHelper = Helper, Hidden = true, Only = _ => false, Log = log.Add });
        var t = Stopwatch.StartNew(); bars.Show(Style(look, colors)); long built = t.ElapsedMilliseconds; Pump(300); while (bars.Pieces.Dock is { Ready: false } && t.ElapsedMilliseconds < 6000) Pump(100); long ready = t.ElapsedMilliseconds; var s = bars.Screen;
        using var all = new Paper(s.Width, s.Height); if (wall != null) { using var f = File.OpenRead(wall); f.Position = 54; var line = new byte[s.Width * 4]; for (int y = 0; y < s.Height; y++) { f.ReadExactly(line); line.CopyTo(all.Pixels[((s.Height - 1 - y) * s.Width * 4)..]); } bars.Pretend(new Glass(all.Pixels, s.Left, s.Top, s.Width, s.Height, 8)); Pump(50); }
        else { using var desk = new Paper(5120, 1440); PrintWindow(GetShellWindow(), desk.Dc, 2); BitBlt(all.Dc, 0, 0, s.Width, s.Height, desk.Dc, 2560, 0, 0xCC0020); }
        if (look.Contains("tips")) { var (b, d) = bars.Pieces; if (d != null) Poke(d, .3, .5, 0x200); if (b != null) Poke(b.Sheets.Last(), .75, .5, 0x200); Pump(900); } if (look.Contains("menu")) { var (b, d) = bars.Pieces; if (d != null) Poke(d, .5, .5, 0x205); if (b != null) Poke(b.Sheets.Last(), .97, .5, 0x202); Pump(500); foreach (var m in bars.Sheets.Where(x => x.GetType().Name == "Menu")) Poke(m, .5, .75, 0x200); Pump(100); }
        foreach (var x in bars.Sheets) if (x.Paper is { } p && x.In > .5) AlphaBlend(all.Dc, x.Place.Left - s.Left, x.Place.Top - s.Top, p.Width, p.Height, p.Dc, 0, 0, p.Width, p.Height, 0x01FF0000);
        Bmp.Save(all, Path.Combine(folder, look.Replace(' ', '-') + ".bmp")); Console.WriteLine($"{look}: built in {built} ms, icons after {ready} ms, " + string.Join(", ", bars.Sheets.Select(x => $"{x.GetType().Name} {x.Place.Width}x{x.Place.Height} in {x.In}"))); foreach (string l in log) Console.WriteLine("  " + l); return log.Count;
    }
}
