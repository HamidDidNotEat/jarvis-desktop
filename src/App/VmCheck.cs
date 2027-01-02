using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using JarvisDesktop.Canvas;
using JarvisDesktop.Settings;
using Microsoft.Win32;

namespace JarvisDesktop.App;

/// <summary>
/// "Test everything", only for a virtual machine: uses every look for real, looks at what Windows did, takes pictures, puts everything back
/// and compares each value with the beginning. The result is a folder on the desktop, and its text is also in the clipboard.
/// It drives the real app from outside, with the same messages as the window.
/// </summary>
static class VmCheck
{
    [DllImport("user32.dll")] static extern nint GetDC(nint h); [DllImport("user32.dll")] static extern int ReleaseDC(nint h, nint dc); [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint dc); [DllImport("gdi32.dll")] static extern bool DeleteDC(nint dc); [DllImport("gdi32.dll")] static extern nint SelectObject(nint dc, nint o); [DllImport("gdi32.dll")] static extern bool DeleteObject(nint o); [DllImport("gdi32.dll")] static extern bool BitBlt(nint d, int x, int y, int w, int h, nint s, int sx, int sy, uint r); [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint dc, byte[] head, uint use, out nint bits, nint section, uint offset);
    static readonly string[] Keys = [@"Software\Microsoft\Windows\DWM", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", @"Software\Microsoft\Windows\CurrentVersion\Themes\History\Colors", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers", @"Software\Microsoft\Windows\CurrentVersion\DesktopSpotlight\Settings", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", @"Software\Microsoft\Windows\CurrentVersion\Explorer\StuckRects3", @"Software\Microsoft\Windows\CurrentVersion\Run", @"Control Panel\Desktop", @"Control Panel\Desktop\WindowMetrics", @"Control Panel\Colors"];

    public static bool IsVm { get { using var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS"); return k?.GetValue("SystemProductName") as string == "Virtual Machine"; } }

    /// <summary>For the test of this test: everything runs against the pretend Windows, nothing is seen, no pictures, no boxes, the clipboard stays as it is.</summary>
    static readonly string? Fake =
#if DEBUG
        Environment.GetEnvironmentVariable("JARVIS_PRETEND");
#else
        null;
#endif
    static int Box(string text, string title, uint kind) => Fake != null ? 6 : Win32.MessageBox(0, text, title, kind);
    static StringBuilder _text = new(); static string _folder = ""; static readonly List<string> Bad = [];
    static void Say(string line) { _text.AppendLine(line); File.WriteAllText(Path.Combine(_folder, "report.txt"), _text.ToString()); Log.Write("Check: " + line); }
    static void Check(string what, bool good, string? more = null) { Say($"  {(good ? "ok   " : "WRONG")} {what}{(more == null ? "" : ": " + more)}"); if (!good) Bad.Add(what); }

    public static int Run()
    {
        if (!IsVm && Fake == null) { Win32.MessageBox(0, "This test really changes Windows, so it only runs in the virtual machine.\n\nNothing was changed.", "Jarvis Desktop", 0x30); return 2; }
        if (Box("This tries every look for real, takes pictures and then puts everything back. It takes about three minutes, and the mouse moves by itself.\n\nPlease do not touch mouse and keyboard during that time. Start?", "Jarvis Desktop: test in the virtual machine", 0x24) != 6) return 0;
        _folder = Fake != null ? Path.Combine(Fake, "report") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Jarvis report"); Directory.CreateDirectory(_folder); foreach (string f in Directory.GetFiles(_folder)) File.Delete(f);
        string data = Path.Combine(Path.GetTempPath(), "Jarvis check"); if (Directory.Exists(data)) Directory.Delete(data, true); Directory.CreateDirectory(data); Log.Start(data, "check");
        if (Hub.Tell(Hub.Background, "quit")) Thread.Sleep(2500);
        if (Fake == null && new SettingsEngine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Jarvis Desktop")).Originals.Count > 0) { Win32.MessageBox(0, "A look is in use. Please put everything back in the app first (page \"Go back\"), then start this test again.", "Jarvis Desktop", 0x30); return 3; }
        using var hub = new Hub(Hub.Window); SynchronizationContext.SetSynchronizationContext(hub); var done = All(hub, data); done.ContinueWith(_ => hub.Post(_ => Win32.PostQuitMessage(0), null), TaskScheduler.Default); Hub.Loop();
        if (done.Exception is { } e) { Bad.Add("stopped"); Say("STOPPED BY AN ERROR: " + e.InnerException); }
        Say(""); Say(Bad.Count == 0 ? "RESULT: all fine." : $"RESULT: {Bad.Count} wrong: " + string.Join("; ", Bad)); Say(""); try { _text.AppendLine(Report.Text(data)); File.WriteAllText(Path.Combine(_folder, "report.txt"), _text.ToString()); File.Copy(Path.Combine(data, "log.txt"), Path.Combine(_folder, "log.txt"), true); } catch (IOException oops) { Log.Quiet(oops); }
        bool copied = Fake == null && Report.Copy(_text.ToString()); Box((Bad.Count == 0 ? "All fine." : $"{Bad.Count} things are not right yet.") + "\n\nThe folder \"Jarvis report\" is on this desktop, with pictures.\n" + (copied ? "The text of the report is in the clipboard: you can paste it into the chat with Claude right now." : "Please open report.txt in it, copy everything and paste it into the chat with Claude."), "Jarvis Desktop: the test is done", 0x40); return Bad.Count == 0 ? 0 : 1;
    }

    static async Task All(Hub hub, string data)
    {
        JsonElement state = default; int told = 0; hub.OnText = t => { if (!t.StartsWith('{')) return; using var d = JsonDocument.Parse(t); state = d.RootElement.Clone(); told++; };
        Process? app = null; void Start() => app = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--background --data \"{data}\"" + (Fake != null ? " --test-port 9555" : "")));
        async Task Ask(object what, int wait) { int before = told; Hub.Tell(Hub.Background, JsonSerializer.Serialize(what)); for (int i = 0; i < 100 && told == before; i++) await Task.Delay(50); for (int i = 0; i < 100 && state.ValueKind == JsonValueKind.Object && state.GetProperty("state").TryGetProperty("changing", out var c) && c.GetBoolean(); i++) await Task.Delay(100); await Task.Delay(wait); }
        using (var v = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion")!) Say($"Jarvis Desktop {typeof(VmCheck).Assembly.GetName().Version?.ToString(3)}, {DateTime.Now:yyyy-MM-dd HH:mm}, Windows {v.GetValue("CurrentBuild")}.{v.GetValue("UBR")}, {CultureInfo.InstalledUICulture.Name}, remote session {GetSystemMetrics(0x1000) != 0}");
        bool icon = Fake == null && Shortcut.On; string? autostart = Fake != null ? null : OwnLine(); var places = Places(); var start = Everything(); var icons = IconPlaces.Read(); string area = Screens(); Say($"{start.Count} values noted, {icons.Count} icons on the desktop, screens: {Screens()}"); Shot("0-before"); int? alone = await Snip("without our app"); Say("");

        Start(); await Task.Delay(3500); Hub.Tell(Hub.Background, "{\"cmd\":\"ready\"}"); await Task.Delay(800); Check("the background part runs", told > 0); var engine = new SettingsEngine(data); var store = new Store(data); string walls = Path.Combine(AppContext.BaseDirectory, "walls"); int n = 0;
        foreach (var look in Looks.All)
        {
            n++; string name = look.Id + (look.Variant == null ? "" : " " + look.Variant); Say($"{n}. {name}"); var chosen = new Chosen(look.Id, look.Variant, []); await Ask(new { cmd = "apply", look = new { id = look.Id, variant = look.Variant, tunes = new { } }, real = true }, 2600); if (n == 1) Shot("1-question"); await Ask(new { cmd = "keep", title = name }, 900);
            store.Load(engine); var left = engine.Plan(Catalogue.Wanted(Looks.Of(chosen), true, w => Path.Combine(walls, w + ".jpg"))); Check("Windows took over every setting", left.Count == 0, left.Count == 0 ? null : string.Join("; ", left.Select(c => $"{c.Wanted.Id} is {Catalogue.Say(c.Now)}, should be {Catalogue.Say(c.Wanted)}")));
            var said = state.TryGetProperty("facts", out var f) && f.ValueKind == JsonValueKind.Object ? f.GetProperty("refused").EnumerateArray().Select(x => x.GetString()).ToList() : []; if (said.Count > 0) Say("        refused: " + string.Join(", ", said)); Say($"        free area of the screens: {Screens()}; Windows taskbar at {Tray()}"); Shot(n + "-" + name.Replace(' ', '-'));
            if (n == 1) { Say($"        memory of the background part: {Memory(app!):0.0} MB"); Hub.Tell(Hub.Background, "launcher"); await Task.Delay(1500); Shot("1-launcher"); Hub.Tell(Hub.Background, "launcher"); await Task.Delay(700); Hub.Tell(Hub.Background, "canvas"); await Task.Delay(1500); Shot("1-all-windows"); Hub.Tell(Hub.Background, "canvas"); await Task.Delay(900); await Ground(data); await Edges(); int? with = await Snip("with our app"); if (alone is { } a && with is { } b) { if (a < Across - 12) Say("        so the tool of this Windows stops at the edge of the screen by itself, our app is not the reason"); else Check("a screenshot across both screens still works with our app", b >= Across - 12, $"{a} points wide without it, {b} with it"); } }
        }
        Say(""); Say("Everything back, by the app"); await Ask(new { cmd = "goodbye" }, 2500); Compare(start, Everything()); Home(places); Check("the free area of the screens is as before", Screens() == area, Screens()); await Icons(icons); Shot("8-after"); Hub.Tell(Hub.Background, "quit"); await Task.Delay(2000); Check("the app has ended", app!.HasExited);
        Say(""); Say("Everything back, without the app: it is killed in the middle, then the script runs"); foreach (string f in new[] { "desk.json", "app.json" }) File.Delete(Path.Combine(data, f)); Start(); await Task.Delay(2500); await Ask(new { cmd = "apply", look = new { id = "workbench", variant = (string?)null, tunes = new { } }, real = true }, 2500); await Ask(new { cmd = "keep", title = "Workbench" }, 600); if (Fake == null && WindowList.Read().Find(w => !w.Minimized) is { } some) { var on = new Native.MONITORINFOEX { Size = 104 }; Native.GetMonitorInfo(some.Monitor, ref on); if (Hand.Empty(on.Monitor) is { } e) await Hand.Drag(e, on.Monitor.Left + 40 - e.X, 0); Say("        the view was moved away before, " + Places().Count(p => !Seen(p.Key)) + " windows are out of sight"); } app!.Kill(); await Task.Delay(800);
        using (var p = Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -File \"{Path.Combine(AppContext.BaseDirectory, "restore.ps1")}\" -Folder \"{data}\" -Keep {Environment.ProcessId}" + (Fake != null ? $" -Hive \"{Path.Combine(Fake, "private.hive")}\"" : "")) { RedirectStandardOutput = true, CreateNoWindow = true })!) { string o = await p.StandardOutput.ReadToEndAsync(); await p.WaitForExitAsync(); foreach (string l in o.Split('\n', StringSplitOptions.RemoveEmptyEntries)) Say("        " + l.TrimEnd()); Check("the script says that it worked", p.ExitCode == 0); }
        await Task.Delay(2500); Compare(start, Everything()); Home(places); Check("the free area of the screens is as before", Screens() == area, Screens()); Check("the Windows taskbar can be seen again", Fake != null || Native.IsWindowVisible(Win32.FindWindow("Shell_TrayWnd", null))); await Icons(icons); Shot("9-after-script");
        if (Fake == null) { Shortcut.Set(icon); if (autostart != null) { using var k = Registry.CurrentUser.CreateSubKey(RunKey); k.SetValue("Jarvis Desktop", autostart); } }                // the icon and the autostart of the app you use yourself
    }
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run"; static string? OwnLine() { using var k = Registry.CurrentUser.OpenSubKey(RunKey); return k?.GetValue("Jarvis Desktop") as string; }

    static async Task Icons(List<IconPlace> before) { await Task.Delay(1200); var now = IconPlaces.Read().ToDictionary(i => i.Name); var moved = before.Where(b => !now.TryGetValue(b.Name, out var i) || i != b).Select(b => $"{Path.GetFileName(b.Name)} {b.X},{b.Y} -> {(now.TryGetValue(b.Name, out var i) ? $"{i.X},{i.Y}" : "gone")}").ToList(); Check("the desktop icons lie where they were", moved.Count == 0, moved.Count == 0 ? null : string.Join("; ", moved.Take(8))); }
    static void Compare(Dictionary<string, string> a, Dictionary<string, string> b)
    {
        static string Real(string k, string v) => k.Contains("StuckRects3") && v.Length > 18 ? v[16..18] : v;      // only whether it hides itself. The rest is Windows' note about the size of some screen
        string[] fine = ["Run\\Jarvis Desktop", "LastUpdated", "TranscodedImage", "CurrentWallpaperPath", "BackgroundHistory", "TaskbarStateLastRun", "WallpaperStyle", "Pattern", "ImageColor"];      // the line of our own autostart (this test removes it and puts it back), and notes that Windows makes for itself
        var other = a.Keys.Union(b.Keys).Where(k => Real(k, a.GetValueOrDefault(k, "(not set)")) != Real(k, b.GetValueOrDefault(k, "(not set)"))).ToList(); var own = other.Where(k => fine.Any(k.Contains)).ToList(); foreach (string k in other.Except(own)) Say($"        {k}: {Short(a.GetValueOrDefault(k, "(not set)"))} -> {Short(b.GetValueOrDefault(k, "(not set)"))}"); if (own.Count > 0) Say("        Windows' own notes that differ: " + string.Join(", ", own.Select(k => $"{Path.GetFileName(k)} {Short(a.GetValueOrDefault(k, "(not set)"))} -> {Short(b.GetValueOrDefault(k, "(not set)"))}")));
        Check("every value is as it was", other.Count == own.Count, other.Count == own.Count ? null : (other.Count - own.Count) + " differ");
    }
    // ---- the endless desktop, with a real mouse and real windows

    static Dictionary<nint, string> Places() => WindowList.Read().Where(w => !w.Minimized).ToDictionary(w => w.Handle, w => $"{w.Place.Left},{w.Place.Top} {w.Place.Width}x{w.Place.Height}");
    static bool Seen(nint h) => Native.DwmGetWindowRect(h, 9, out var r, 16) == 0 && Native.MonitorFromRect(ref r, 0) != 0;
    static void Home(Dictionary<nint, string> before) { if (Fake != null) return; var now = Places(); var moved = before.Where(b => Native.IsWindow(b.Key) && now.GetValueOrDefault(b.Key, "minimized") != b.Value).Select(b => $"{Native.ClassOf(b.Key)} {b.Value} -> {now.GetValueOrDefault(b.Key, "minimized")}").ToList(); Check("every window stands where it stood", moved.Count == 0, moved.Count == 0 ? null : string.Join("; ", moved)); }

    static async Task Ground(string data)
    {
        if (Fake != null) return; Say("   The endless desktop"); var mine = new List<Process>(); string At(nint h) => Native.DwmGetWindowRect(h, 9, out var r, 16) == 0 ? $"{r.Left},{r.Top}" : "gone"; var main = Native.MonitorFromPoint(default, 1); var info = new Native.MONITORINFOEX { Size = 104 }; Native.GetMonitorInfo(main, ref info); var s = info.Monitor;
        try
        {
            for (int i = 1; i <= 3; i++) { string heard = Path.Combine(_folder, $"heard-{i}.txt"); mine.Add(Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--check-window {i} {s.Left + s.Width / 4 + 40 * i} {s.Top + s.Height / 5 + 30 * i} {s.Width * 2 / 5} {s.Height / 2} \"{heard}\""))!); await Task.Delay(2200); }
            var own = WindowList.Read().Where(w => mine.Any(p => p.Id == w.ProcessId)).OrderBy(w => w.Title).ToList(); Check("three new windows are open", own.Count == 3, own.Count.ToString(CultureInfo.InvariantCulture)); if (own.Count < 3) return;
            Check("the newest one is in view, the others have made room", Seen(own[2].Handle) && own.Take(2).All(w => !w.Place.Meets(own[2].Place)), string.Join("; ", own.Select(w => At(w.Handle)))); Shot("1-ground-new-windows");
            if (Hand.Empty() is not { } e) { Say("        no empty place on the desktop: the mouse could not be tried"); return; } Say($"        the empty desktop at {e.X},{e.Y} belongs to {Hand.Under(e)}"); var before = Places(); int dx = e.X > s.Left + s.Width / 2 ? -420 : 420; await Hand.Drag(e, dx, 130, () => Shot("1-ground-dragging"));
            var after = Places(); var went = before.Where(b => after.ContainsKey(b.Key) && Seen(b.Key) && b.Value != after[b.Key]).ToList(); string want = At(own[2].Handle); Check("the windows went with the mouse", went.Count > 0 && want == $"{own[2].Place.Left + dx},{own[2].Place.Top + 130}", $"window 3 was at {own[2].Place.Left},{own[2].Place.Top}, moved by {dx},130, is at {want}; {went.Count} windows moved");
            if (Hand.Empty() is { } f) { await Hand.Wheel(f, -4); Shot("1-ground-from-far"); await Hand.Wheel(f, 6); await Task.Delay(600); }
            Hand.Front(own[0].Handle); await Task.Delay(1600); var front = WindowList.Read().Find(w => w.Handle == own[0].Handle); Check("a window that comes to the front comes into view", front != null && front.Place.Left >= s.Left - 2 && front.Place.Right <= s.Right + 2, At(own[0].Handle)); Shot("1-ground-window-in-front");
            if (Hand.Empty() is { } g) { await Hand.Right(g); string menus = string.Join(", ", ScreenNowMenus()); Check("a right click opens the menu of the desktop", menus.Length > 0, menus.Length > 0 ? null : "no menu"); Shot("1-ground-menu"); await Hand.Escape(); }
            var icon = IconPlaces.Cells().FirstOrDefault(c => Hand.Under(new() { X = (c.Left + c.Right) / 2, Y = c.Top + 24 }) is "SysListView32" or "JarvisDesktop.Ground"); if (icon != default) { Hand.Move((icon.Left + icon.Right) / 2, icon.Top + 24); await Task.Delay(700); string under = Hand.Under(new() { X = (icon.Left + icon.Right) / 2, Y = icon.Top + 24 }); Check("a desktop icon can still be clicked", under == "SysListView32", "there is " + under); } else Say("        no desktop icon is free to try");
            await Use(own[0]); await Both(s); await Along(s);
        }
        catch (Exception oops) { Log.Error("Check: the endless desktop", oops); Check("the endless desktop", false, oops.Message); }
        finally { foreach (var p in mine) { try { p.Kill(); } catch (InvalidOperationException) { } } await Task.Delay(900); }
    }
    static string Heard(int n) { try { return File.ReadAllText(Path.Combine(_folder, $"heard-{n}.txt")).Trim(); } catch (IOException) { return ""; } }
    /// <summary>A window is used while it is shown small: a click and a letter have to arrive at the right place of the real window.</summary>
    static async Task Use(DesktopWindow w)
    {
        if (Hand.Empty() is not { } e) { Say("        no empty place: a small window could not be used"); return; } await Hand.Wheel(e, -2); Native.DwmGetWindowRect(w.Handle, 9, out _, 16); Shot("1-ground-used-small"); Hand.Move(e.X - 30, e.Y - 10); await Task.Delay(120);
        for (int n = 0; n < 40; n++) { int x = e.X - 60 * (n + 1), y = e.Y - 40 * (n % 9); Hand.Move(x, y); await Task.Delay(60); if (!Hand.Under(new() { X = x, Y = y }).EndsWith("CheckWindow", StringComparison.Ordinal)) continue; Hand.Move(x - 6, y - 4); await Task.Delay(200); Native.GetWindowRect(Hand.At(x - 6, y - 4), out var r); await Hand.Click(x - 6, y - 4); Hand.Type('j'); await Task.Delay(400); string all = string.Join(" | ", Enumerable.Range(1, 3).Select(i => i + ": " + Heard(i)).Where(t => t.Length > 3)); Check("a small window can be used: click and key arrive", all.Contains("click") && all.Contains("key J"), $"clicked at {x - 6},{y - 4}, the real window stood at {r.Left},{r.Top}, heard {(all.Length > 0 ? all : "nothing")}"); Shot("1-ground-used-click"); goto done; }
        Check("a small window can be used", false, "the mouse never reached one"); done: if (Hand.Empty() is { } f) { await Hand.Wheel(f, 6); await Task.Delay(700); }
    }
    /// <summary>The desktop icons move with the ground when that is switched on, and are at home again afterwards.</summary>
    static async Task Along(Native.RECT main)
    {
        var a = IconPlaces.Cells(); if (a.Count == 0) { Say("        no desktop icons: moving them could not be tried"); return; } Hub.Tell(Hub.Background, "{\"cmd\":\"switch\",\"name\":\"icons\",\"on\":true}"); await Task.Delay(1500); if (Hand.Empty() is not { } e) return; Hand.Move(e.X, e.Y); await Task.Delay(1200); int dx = e.X > main.Left + main.Width / 2 ? -500 : 500; await Hand.Drag(e, dx, 120, () => Shot("1-icons-moving")); var b = IconPlaces.Cells(); Shot("1-icons-moved");
        Check("the desktop icons move along", b.Count == a.Count && b[0].Left - a[0].Left == dx && b[0].Top - a[0].Top == 120, $"{a[0].Left},{a[0].Top} -> {(b.Count > 0 ? $"{b[0].Left},{b[0].Top}" : "gone")}, pulled by {dx},120"); Hub.Tell(Hub.Background, "{\"cmd\":\"switch\",\"name\":\"icons\",\"on\":false}"); await Task.Delay(1500); var c = IconPlaces.Cells(); Check("switched off, they are at home", c.Count == a.Count && c[0] == a[0], c.Count > 0 ? $"{c[0].Left},{c[0].Top}" : "gone"); if (Hand.Empty() is { } f) await Hand.Drag(f, -dx, -120);
    }
    /// <summary>With two screens: one pull moves the windows of both.</summary>
    static async Task Both(Native.RECT main)
    {
        if (Bars.Bars.Areas().Count() < 2) { Say("        only one screen: the common ground could not be tried"); return; } var a = Places(); if (Hand.Empty() is not { } e) return; int dx = e.X > main.Left + main.Width / 2 ? -700 : 700; await Hand.Drag(e, dx, 0); Shot("1-ground-both-screens"); var b = Places(); int across = WindowList.Read().Count(w => !w.Minimized && w.Place.Left < main.Left && w.Place.Right > main.Left || w.Place.Left < main.Right && w.Place.Right > main.Right); Say($"        pulled by {dx}: {a.Count(p => b.GetValueOrDefault(p.Key) != p.Value)} windows moved, {across} lie on two screens now"); if (Hand.Empty() is { } f) await Hand.Drag(f, -dx, 0);
    }
    /// <summary>A maximized window gets the whole screen, bar and dock leave, the mouse at the edge calls them, and the Windows taskbar never comes.</summary>
    static async Task Edges()
    {
        if (Fake != null) return; Say("   Bar, dock and taskbar"); var info = new Native.MONITORINFOEX { Size = 104 }; Native.GetMonitorInfo(Native.MonitorFromPoint(default, 1), ref info); var s = info.Monitor; using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--check-window 1 {s.Left + 300} {s.Top + 200} 1000 700 \"{Path.Combine(_folder, "heard-1.txt")}\""))!;
        try
        {
            await Task.Delay(2200); var w = WindowList.Read().Find(w => w.ProcessId == p.Id); if (w == null) { Check("the test window is open", false); return; } Native.ShowWindowAsync(w.Handle, 3); await Task.Delay(1500); Native.DwmGetWindowRect(w.Handle, 9, out var r, 16); Check("a maximized window gets the whole screen", r.Left <= s.Left && r.Top <= s.Top && r.Right >= s.Right && r.Bottom >= s.Bottom, $"{r.Left},{r.Top} {r.Width}x{r.Height}"); Shot("1-maximized");
            int middle = s.Left + s.Width / 2; bool bar = Hand.Under(new() { X = middle, Y = s.Top + 20 }) == "JarvisDesktop.Sheet", dock = Hand.Under(new() { X = middle, Y = s.Bottom - 50 }) == "JarvisDesktop.Sheet"; Check("bar and dock have made room", !bar && !dock, $"bar {bar}, dock {dock}");
            Hand.Move(middle, s.Top + 300); await Task.Delay(200); Hand.Move(middle, s.Top); await Task.Delay(1100); Check("the mouse at the upper edge calls the bar", Hand.Under(new() { X = middle, Y = s.Top + 20 }) == "JarvisDesktop.Sheet"); Shot("1-bar-called"); Hand.Move(middle, s.Top + 500); await Task.Delay(1300); Check("and it goes again", Hand.Under(new() { X = middle, Y = s.Top + 20 }) != "JarvisDesktop.Sheet");
            Hand.Move(middle, s.Bottom - 1); await Task.Delay(1100); Check("the mouse at the lower edge calls the dock", Hand.Under(new() { X = middle, Y = s.Bottom - 50 }) == "JarvisDesktop.Sheet"); nint tray = Win32.FindWindow("Shell_TrayWnd", null); Check("the Windows taskbar does not come up", !Native.IsWindowVisible(tray)); Shot("1-dock-called"); Hand.Move(middle, s.Top + 500); await Task.Delay(900);
        }
        finally { try { p.Kill(); } catch (InvalidOperationException) { } await Task.Delay(900); }
    }
    // ---- a screenshot from one screen to the other, with the tool of Windows (Win+Shift+S): does it work without us, and does it still work with us?

    [DllImport("user32.dll")] static extern bool OpenClipboard(nint h); [DllImport("user32.dll")] static extern bool CloseClipboard(); [DllImport("user32.dll")] static extern bool EmptyClipboard(); [DllImport("user32.dll")] static extern nint GetClipboardData(uint kind); [DllImport("kernel32.dll")] static extern nint GlobalLock(nint m); [DllImport("kernel32.dll")] static extern bool GlobalUnlock(nint m);
    const int Across = 600;
    static (int W, int H) Copied() { if (!OpenClipboard(0)) return default; try { nint m = GetClipboardData(8), p = m == 0 ? 0 : GlobalLock(m); if (p == 0) return default; var size = (Marshal.ReadInt32(p, 4), Math.Abs(Marshal.ReadInt32(p, 8))); GlobalUnlock(m); return size; } finally { CloseClipboard(); } }
    /// <summary>Windows of other programs that cover the whole main screen now.</summary>
    static List<nint> Covering(Native.RECT s) { var l = new List<nint>(); Native.EnumWindows((h, _) => { if (Native.IsWindowVisible(h) && Native.GetWindowRect(h, out var r) && r.Left <= s.Left && r.Top <= s.Top && r.Right >= s.Right && r.Bottom >= s.Bottom && (Native.DwmGetWindowAttribute(h, 14, out int c, 4) != 0 || c == 0) && Native.ClassOf(h) is not ("Progman" or "WorkerW" or "JarvisDesktop.Ground")) l.Add(h); return true; }, 0); return l; }
    /// <returns>How wide the picture in the clipboard is. Null: it could not be tried.</returns>
    static async Task<int?> Snip(string when)
    {
        if (Fake != null) return null; var info = new Native.MONITORINFOEX { Size = 104 }; Native.GetMonitorInfo(Native.MonitorFromPoint(default, 1), ref info); var s = info.Monitor; int left = GetSystemMetrics(76), right = left + GetSystemMetrics(78); if (left >= s.Left && right <= s.Right) return null; int seam = left < s.Left ? s.Left : s.Right, y = s.Top + s.Height / 2;
        try
        {
            if (OpenClipboard(0)) { EmptyClipboard(); CloseClipboard(); } var before = Covering(s); Hand.Snip(); nint tool = 0; for (int i = 0; i < 40 && tool == 0; i++) { await Task.Delay(100); tool = Covering(s).Except(before).FirstOrDefault(); } if (tool == 0) { Say($"        screenshot {when}: the tool of Windows did not open (Win+Shift+S)"); await Hand.Escape(); return null; }
            await Task.Delay(900); Native.GetWindowThreadProcessId(tool, out uint pid); Native.GetWindowRect(tool, out var r); string version = ""; try { using var p = Process.GetProcessById((int)pid); version = " " + p.MainModule?.FileVersionInfo.FileVersion; } catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or ArgumentException) { Log.Quiet(e); } string name = Reports.ScreenNow.ProgramOf(pid) + version;
            await Hand.Drag(new() { X = seam + Across / 2, Y = y }, -Across, 260); var got = Copied(); for (int i = 0; i < 25 && got.W == 0; i++) { await Task.Delay(100); got = Copied(); } for (int i = 0; i < 3 && Covering(s).Except(before).Any(); i++) await Hand.Escape();
            Say($"        screenshot {when}: {name}, its window [{Native.ClassOf(tool)}] {r.Left},{r.Top} {r.Width}x{r.Height}; a frame of {Across}x260 across both screens gave {(got.W == 0 ? "no picture" : $"{got.W}x{got.H}")}"); Native.EnumWindows((h, _) => { Native.GetWindowThreadProcessId(h, out uint of); if (of == pid && Native.IsWindowVisible(h) && (Native.GetWindowLongPtr(h, -16) & 0xC00000) == 0xC00000) Native.PostMessage(h, 0x10, 0, 0); return true; }, 0); await Task.Delay(700); return got.W;
        }
        catch (Exception oops) { Log.Error("Check: the screenshot", oops); Say($"        screenshot {when}: could not be tried, {oops.Message}"); await Hand.Escape(); return null; }
    }
    static IEnumerable<string> ScreenNowMenus() { var list = new List<string>(); Native.EnumWindows((h, _) => { if (Native.IsWindowVisible(h) && Native.ClassOf(h) is "#32768" or "Microsoft.UI.Content.PopupWindowSiteBridge" or "Xaml_WindowedPopupClass") list.Add(Native.ClassOf(h)); return true; }, 0); return list; }

    static string Short(string s) => s.Length > 90 ? s[..88] + "..." : s;

    static Dictionary<string, string> Everything()
    {
        var all = new Dictionary<string, string>(); foreach (string path in Keys) { using var k = Registry.CurrentUser.OpenSubKey(path); if (k != null) foreach (string n in k.GetValueNames()) all[path + "\\" + n] = k.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames) switch { byte[] b => Convert.ToHexString(b), string[] s => string.Join("|", s), var v => v?.ToString() ?? "" }; }
        foreach (var e in Catalogue.All.Where(e => e.Path.StartsWith(Live.Root, StringComparison.Ordinal))) all["Windows: " + e.Label] = Live.Read(new(e.Id, e.Path, e.Name)).Text; if (Terminal.There) all["Windows Terminal, the whole file"] = File.ReadAllText(Terminal.File); return all;
    }
    static string Screens() => string.Join(" and ", Bars.Bars.Areas()); static string Tray() { nint h = Win32.FindWindow("Shell_TrayWnd", null); return Win32.GetWindowRect(h, out var r) ? $"{r.Left},{r.Top} {r.Width}x{r.Height}" : "nowhere"; }
    [StructLayout(LayoutKind.Sequential)] struct Counters { public uint Size, Faults; public nuint A, B, C, D, E, F, G, H, Private, InMemory; public ulong Shared; } [DllImport("kernel32.dll")] static extern bool K32GetProcessMemoryInfo(nint process, ref Counters c, uint size);
    /// <summary>What belongs only to this program and is really in memory: the same number as in the Task Manager.</summary>
    static double Memory(Process p) { var c = new Counters { Size = (uint)Marshal.SizeOf<Counters>() }; return K32GetProcessMemoryInfo(p.Handle, ref c, c.Size) ? c.InMemory / 1048576.0 : -1; }

    /// <summary>A picture of all screens as the user sees them, at half size.</summary>
    static void Shot(string name) { if (Fake != null) Say("        (picture " + name + ")"); else Picture(Path.Combine(_folder, name + ".jpg")); }
    public static unsafe void Picture(string file)
    {
        int x = GetSystemMetrics(76), y = GetSystemMetrics(77), w = GetSystemMetrics(78), h = GetSystemMetrics(79); var head = new byte[40]; BitConverter.TryWriteBytes(head.AsSpan(0), 40); BitConverter.TryWriteBytes(head.AsSpan(4), w); BitConverter.TryWriteBytes(head.AsSpan(8), -h); head[12] = 1; head[14] = 32;
        nint screen = GetDC(0), dc = CreateCompatibleDC(screen), map = CreateDIBSection(dc, head, 0, out nint bits, 0, 0), old = SelectObject(dc, map); try { BitBlt(dc, 0, 0, w, h, screen, x, y, 0x40CC0020); using var all = Photo.Of(new ReadOnlySpan<byte>((void*)bits, w * h * 4), w, h); using var half = all.Part(0, 0, w, h, w / 2, h / 2); half.SaveJpeg(file, 84); }
        catch (Exception e) { Log.Error("No picture of the screens", e); } finally { SelectObject(dc, old); DeleteObject(map); DeleteDC(dc); ReleaseDC(0, screen); }
    }
}
