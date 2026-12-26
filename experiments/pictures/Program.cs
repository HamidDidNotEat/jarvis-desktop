using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Text.Json;
using System.Text.RegularExpressions;
using static JarvisDesktop.Experiments.Pictures.Native;

namespace JarvisDesktop.Experiments.Pictures;

// Which window pictures stay live? An experiment for the canvas ("Jarvis") view.
//   pictures test --out <folder>            opens its own test windows for about 2 minutes and measures
//   pictures many --count 20 --seconds 20   shows many pictures at once, with a moving camera
//   pictures inventory                      counts the real windows, changes nothing, shows nothing
// It changes no setting. It stops at once when the mouse or keyboard is used, or when a full-screen app runs.
static class Program
{
    [STAThread]
    static int Main(string[] a)
    {
        SetProcessDpiAwarenessContext(-4);
        try
        {
            return (a.Length > 0 ? a[0] : "") switch
            {
                "source" => Source.Run(a),
                "test" => LiveTest.Run(Opt(a, "out") ?? ".", Opt(a, "apps") ?? "simple,edge,firefox"),
                "many" => Many.Run(int.Parse(Opt(a, "count") ?? "20"), int.Parse(Opt(a, "seconds") ?? "20"), a.Contains("--still"), Opt(a, "out")),
                "inventory" => Inventory.Run(),
                "strips" => ScreenIsBusy() ? Fail("a full-screen app is running") : Round2.Strips(Opt(a, "browser")!, Opt(a, "browser") == "edge" ? LiveTest.Edge : LiveTest.FirefoxPath(), int.Parse(Opt(a, "slot") ?? "0"), Opt(a, "temp")!),
                "colors" => ScreenIsBusy() ? Fail("a full-screen app is running") : Round2.ColorsAndCorners(Opt(a, "out") ?? ".", double.Parse(Opt(a, "white") ?? "80")),
                _ => Fail("say: test, many or inventory")
            };
        }
        catch (Exception e) { return Fail(e.Message); }
    }

    static int Fail(string why) { Console.Error.WriteLine(why); return 1; }
    public static string? Opt(string[] a, string name) { int i = Array.IndexOf(a, "--" + name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

    /// <summary>A game or a presentation is in front: never open a window over it.</summary>
    public static bool ScreenIsBusy() => SHQueryUserNotificationState(out int s) == 0 && s is 2 or 3 or 4;
}

/// <summary>A test app: the simple window, or a browser with its own throwaway profile.</summary>
sealed class App : IDisposable
{
    public required string Name;
    public nint Hwnd;
    Process? _process;
    StreamWriter? _commands;

    public static App Simple(int x, int y, int w, int h)
    {
        var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"source --x {x} --y {y} --w {w} --h {h}")
        { RedirectStandardInput = true, RedirectStandardOutput = true, CreateNoWindow = true })!;
        return new App { Name = "simple", _process = p, _commands = p.StandardInput, Hwnd = nint.Parse(p.StandardOutput.ReadLine()!) };
    }

    public static App? Browser(string name, string exe, string page, string profile, int x, int y, int w, int h)
    {
        if (!File.Exists(exe)) return null;
        Directory.CreateDirectory(profile);
        string url = new Uri(page).AbsoluteUri + "#" + name;
        string args;
        if (name == "edge")
            args = $"--user-data-dir=\"{profile}\" --no-first-run --no-default-browser-check --disable-sync --disable-extensions --disable-background-networking --disable-component-update --window-position={x},{y} --window-size={w},{h} --app=\"{url}\"";
        else
        {
            File.WriteAllText(Path.Combine(profile, "user.js"), string.Join('\n',
                "user_pref(\"browser.aboutwelcome.enabled\", false);", "user_pref(\"browser.shell.checkDefaultBrowser\", false);",
                "user_pref(\"datareporting.policy.dataSubmissionEnabled\", false);", "user_pref(\"datareporting.policy.dataSubmissionPolicyBypassNotification\", true);",
                "user_pref(\"toolkit.telemetry.reportingpolicy.firstRun\", false);", "user_pref(\"browser.startup.homepage_override.mstone\", \"ignore\");",
                "user_pref(\"startup.homepage_welcome_url\", \"\");", "user_pref(\"app.update.enabled\", false);", "user_pref(\"browser.startup.page\", 0);",
                "user_pref(\"browser.warnOnQuit\", false);", "user_pref(\"browser.tabs.warnOnClose\", false);"));
            args = $"-no-remote -profile \"{profile}\" -width {w} -height {h} \"{url}\"";
        }
        Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false })?.Dispose();
        nint found = 0;
        for (var t = Stopwatch.StartNew(); t.Elapsed.TotalSeconds < 25 && found == 0; Thread.Sleep(200))
            EnumWindows((hw, _) => { if (IsWindowVisible(hw) && Title(hw).Contains($"JDT {name} frames=")) found = hw; return found == 0; }, 0);
        if (found == 0) return null;
        GetWindowThreadProcessId(found, out uint pid);
        return new App { Name = name, Hwnd = found, _process = Process.GetProcessById((int)pid) };
    }

    public bool CanCommand => _commands != null;
    public void Command(string c) => _commands!.WriteLine(c);

    /// <summary>How often the app has drawn, and whether a browser page believes it is visible (both from the title).</summary>
    public (long Frames, string PageState) Drawn()
    {
        var m = Regex.Match(Title(Hwnd), @"frames=(\d+) (\w+)");
        return m.Success ? (long.Parse(m.Groups[1].Value), m.Groups[2].Value) : (-1, "?");
    }

    public void Dispose()
    {
        if (_commands != null) { try { _commands.WriteLine("quit"); } catch { } }
        else PostMessage(Hwnd, WmClose, 0, 0);
        try { if (_process is { } p && !p.WaitForExit(6000)) p.Kill(entireProcessTree: true); } catch { }
        _process?.Dispose();
    }
}

static class LiveTest
{
    record Row(string App, string Situation, double PicturesPerSecond, double AppDrawsPerSecond, string Look, string PageSaysItIs, string SourceSize, string Result);

    const int W = 800, H = 500, VW = 400, VH = 250;
    public const string Edge = @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe";

    public static int Run(string outDir, string apps)
    {
        if (Program.ScreenIsBusy()) { Console.WriteLine("A full-screen app is running. Nothing was opened."); return 2; }
        outDir = Path.GetFullPath(outDir);
        Directory.CreateDirectory(outDir);
        int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1);
        int x = sw - W - 40, y = sh - H - 60, vx = x - VW - 30, vy = sh - VH - 60;
        long started = Environment.TickCount64;
        bool PersonIsBack() => IdleMs() + 300 < Environment.TickCount64 - started;
        var front = GetForegroundWindow();

        string temp = Path.Combine(Path.GetTempPath(), "jdt-" + Environment.ProcessId);
        Directory.CreateDirectory(temp);
        string page = Path.Combine(temp, "pattern.html");
        File.WriteAllText(page, PatternPage);

        var rows = new List<Row>();
        var pictures = new List<(string App, string Situation, string Result, Bitmap Picture)>();
        using var viewer = new Viewer(vx, vy, VW, VH);
        nint normalCover = Viewer.Cover(false), canvasCover = Viewer.Cover(true);
        bool stopped = false;
        try
        {
            foreach (var name in apps.Split(','))
            {
                using var app = name switch
                {
                    "simple" => App.Simple(x, y, W, H),
                    "edge" => App.Browser("edge", Edge, page, Path.Combine(temp, "edge"), x, y, W, H),
                    "firefox" => App.Browser("firefox", FirefoxPath(), page, Path.Combine(temp, "firefox"), x, y, W, H),
                    _ => null
                };
                if (app == null) { Console.WriteLine($"{name}: did not start, skipped"); continue; }
                var h = app.Hwnd;
                void Front() { ShowWindow(h, SwShowNoActivate); SetWindowPos(h, HwndTopmost, x, y, W, H, SwpNoActivate | SwpShowWindow); }
                void Under(nint cover) { Front(); SetWindowPos(cover, HwndTopmost, x - 12, y - 12, W + 24, H + 24, SwpNoActivate | SwpShowWindow); }
                void At(int px, int py) { Front(); SetWindowPos(h, HwndTopmost, px, py, W, H, SwpNoActivate); }

                var cases = new List<(string Name, Action Do, Action Undo)>
                {
                    ("in front", Front, () => { }),
                    ("covered by a normal window", () => Under(normalCover), () => ShowWindow(normalCover, SwHide)),
                    ("covered by our canvas window", () => Under(canvasCover), () => ShowWindow(canvasCover, SwHide)),
                    ("minimized", () => ShowWindow(h, SwShowMinNoActive), Front),
                    ("off the screen", () => At(sw * 3, y), Front),
                    ("parked, 2 pixels visible", () => At(x, sh - 2), Front),
                    ("parked, 1 pixel visible", () => At(x, sh - 1), Front),
                    ("hidden", () => ShowWindow(h, SwHide), Front),
                };
                if (app.CanCommand)
                {
                    cases.Add(("cloaked by its own app", () => app.Command("cloak"), () => app.Command("uncloak")));
                    var (other, current) = Desktops();
                    if (other is { } o && current is { } c) cases.Add(("on the other virtual desktop", () => app.Command("desktop " + o), () => app.Command("desktop " + c)));
                }

                foreach (var (situation, act, undo) in cases)
                {
                    if (PersonIsBack() || Program.ScreenIsBusy()) { stopped = true; break; }
                    Front(); Wait(400);
                    act();
                    viewer.Clear();
                    int hr = viewer.Add(h, new RECT { Left = 0, Top = 0, Right = VW, Bottom = VH }, out var thumb);
                    var size = new SIZE();
                    if (hr == 0) DwmQueryThumbnailSourceSize(thumb, out size);
                    Wait(1600);
                    var (pictureFps, appFps, state) = Measure(viewer, app, 3000);
                    string look = viewer.Look(new RECT { Left = 20, Top = 20, Right = VW - 20, Bottom = VH - 20 });
                    string result = hr != 0 ? $"refused {hr:X}" : look != "picture" ? look : pictureFps >= 5 ? "live" : pictureFps > 0.7 ? "slow" : "frozen";
                    rows.Add(new Row(app.Name, situation, Math.Round(pictureFps, 1), Math.Round(appFps, 1), look, state, $"{size.Cx}x{size.Cy}", result));
                    pictures.Add((app.Name, situation, result, viewer.Picture()));
                    Console.WriteLine($"{app.Name,-8} {situation,-32} {result,-8} picture {pictureFps,5:0.0}/s   app draws {appFps,5:0.0}/s   {state,-8} {size.Cx}x{size.Cy}");
                    undo(); Wait(250);
                }
                viewer.Clear();
                if (stopped) break;
            }
        }
        finally
        {
            DestroyWindow(normalCover); DestroyWindow(canvasCover);
            if (front != 0 && GetForegroundWindow() != front) SetForegroundWindow(front);
            for (int i = 0; i < 10; i++) { try { Directory.Delete(temp, true); break; } catch { Thread.Sleep(500); } }
        }
        if (stopped) Console.WriteLine("Stopped early: someone used the PC, or a full-screen app started.");
        File.WriteAllText(Path.Combine(outDir, "live-pictures.json"), JsonSerializer.Serialize(new { when = DateTime.Now.ToString("yyyy-MM-dd HH:mm"), stoppedEarly = stopped, rows }, new JsonSerializerOptions { WriteIndented = true }));
        Sheet(pictures, Path.Combine(outDir, "live-pictures.png"));
        return 0;
    }

    static (double Picture, double App, string State) Measure(Viewer viewer, App app, int ms)
    {
        var t = Stopwatch.StartNew();
        ulong last = viewer.Capture(); int changes = 0;
        long firstFrames = -1, lastFrames = -1; double firstAt = 0, lastAt = 0; long seen = app.Drawn().Frames; string state = "?";
        while (t.ElapsedMilliseconds < ms)
        {
            Pump();
            ulong now = viewer.Capture();
            if (now != last) { changes++; last = now; }
            // The title changes a few times per second. Count from one title change to another for an exact rate.
            var (frames, s) = app.Drawn(); state = s;
            if (frames != seen)
            {
                seen = frames;
                if (firstFrames < 0) (firstFrames, firstAt) = (frames, t.Elapsed.TotalSeconds);
                else (lastFrames, lastAt) = (frames, t.Elapsed.TotalSeconds);
            }
            Thread.Sleep(8);
        }
        return (changes / t.Elapsed.TotalSeconds, lastAt > firstAt ? (lastFrames - firstFrames) / (lastAt - firstAt) : 0, state);
    }

    static void Wait(int ms) { for (var t = Stopwatch.StartNew(); t.ElapsedMilliseconds < ms; Thread.Sleep(10)) Pump(); }

    /// <summary>The other virtual desktop and the current one (read only, from Explorer's own list).</summary>
    static (Guid? Other, Guid? Current) Desktops()
    {
        using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops");
        if (k?.GetValue("VirtualDesktopIDs") is not byte[] all || k.GetValue("CurrentVirtualDesktop") is not byte[] cur || cur.Length != 16) return (null, null);
        var current = new Guid(cur);
        var ids = Enumerable.Range(0, all.Length / 16).Select(i => new Guid(all.AsSpan(i * 16, 16)));
        return (ids.Where(i => i != current).Cast<Guid?>().FirstOrDefault(), current);
    }

    public static string FirefoxPath()
    {
        foreach (var p in Process.GetProcessesByName("firefox")) { try { if (p.MainModule?.FileName is { } f) return f; } catch { } }
        return @"C:\Program Files\Mozilla Firefox\firefox.exe";
    }

    /// <summary>One picture with every situation, to see the result at a glance.</summary>
    static void Sheet(List<(string App, string Situation, string Result, Bitmap Picture)> all, string file)
    {
        if (all.Count == 0) return;
        const int cw = 260, ch = 162, pad = 14, label = 44, top = 40;
        var apps = all.Select(p => p.App).Distinct().ToList();
        int cols = all.GroupBy(p => p.App).Max(g => g.Count());
        using var sheet = new Bitmap(pad + cols * (cw + pad), top + apps.Count * (ch + label + pad));
        using var g = Graphics.FromImage(sheet);
        using var title = new Font("Segoe UI", 12, FontStyle.Bold); using var text = new Font("Segoe UI", 9);
        g.Clear(Color.FromArgb(24, 26, 28));
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        g.DrawString("Which window pictures stay live? (pink = Windows drew nothing)", title, Brushes.White, pad, 8);
        for (int r = 0; r < apps.Count; r++)
        {
            var row = all.Where(p => p.App == apps[r]).ToList();
            for (int c = 0; c < row.Count; c++)
            {
                int px = pad + c * (cw + pad), py = top + r * (ch + label + pad);
                g.DrawImage(row[c].Picture, px, py, cw, ch);
                var brush = row[c].Result is "live" ? Brushes.LightGreen : row[c].Result is "frozen" or "slow" ? Brushes.Orange : Brushes.HotPink;
                g.DrawString($"{apps[r]}: {row[c].Result}", new Font(text, FontStyle.Bold), brush, px, py + ch + 3);
                g.DrawString(row[c].Situation, text, Brushes.Gainsboro, px, py + ch + 21);
            }
        }
        sheet.Save(file, ImageFormat.Png);
        foreach (var p in all) p.Picture.Dispose();
    }

    public const string PatternPage = """
        <!doctype html><meta charset="utf-8"><title>JDT</title>
        <style>html,body{margin:0;height:100%;overflow:hidden;background:#000}canvas{display:block;width:100vw;height:100vh;image-rendering:pixelated}</style>
        <canvas id="c" width="160" height="100"></canvas>
        <script>
        const who = location.hash.slice(1); let n = 0; const g = document.getElementById('c').getContext('2d');
        function draw() {
          n++;
          for (let i = 0; i < 16; i++) { g.fillStyle = (n >> i) & 1 ? '#fff' : '#204080'; g.fillRect((i % 4) * 40, (i >> 2) * 25, 40, 25); }
          g.fillStyle = '#ff8000'; g.fillRect((n * 2) % 160, 0, 5, 100);
          requestAnimationFrame(draw);
        }
        requestAnimationFrame(draw);
        const tell = () => document.title = 'JDT ' + who + ' frames=' + n + ' ' + document.visibilityState;
        tell(); setInterval(tell, 250);
        </script>
        """;
}

/// <summary>Many live pictures in one window, moved together like a camera. Measures how smooth it is.</summary>
static class Many
{
    public static int Run(int count, int seconds, bool still, string? outFile)
    {
        if (Program.ScreenIsBusy()) { Console.WriteLine("A full-screen app is running. Nothing was opened."); return 2; }
        int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1), w = 1600, h = 900, vx = (sw - w) / 2, vy = (sh - h) / 2;
        long started = Environment.TickCount64;
        var sources = Enumerable.Range(0, 5).Select(i => App.Simple(vx + 60 + i * 130, vy + 60 + i * 60, 800, 500)).ToList();
        try
        {
            using var viewer = new Viewer(vx, vy, w, h);
            var thumbs = new List<nint>();
            for (int i = 0; i < count; i++) { viewer.Add(sources[i % sources.Count].Hwnd, new RECT(), out var t); thumbs.Add(t); }

            // 20 windows on a canvas of 5 x 4 places, each place 900 x 600. The camera zooms between 100 % and 25 % and glides.
            var gaps = new List<double>(); var work = new List<double>();
            using var me = Process.GetCurrentProcess();
            var cpu0 = me.TotalProcessorTime; var clock = Stopwatch.StartNew(); double lastFrame = 0; bool stopped = false;
            while (clock.Elapsed.TotalSeconds < seconds)
            {
                Pump();
                if (IdleMs() + 300 < Environment.TickCount64 - started) { stopped = true; break; }
                double t = clock.Elapsed.TotalSeconds, begin = clock.Elapsed.TotalMilliseconds;
                double zoom = still ? 0.32 : 0.625 - 0.375 * Math.Cos(t * 1.6), cx = still ? 2250 : 2250 + 1200 * Math.Sin(t * 0.9), cy = still ? 1200 : 1200 + 500 * Math.Cos(t * 1.1);
                for (int i = 0; i < thumbs.Count; i++)
                {
                    double x = (i % 5 * 900 + 50 - cx) * zoom + w / 2.0, y = (i / 5 * 600 + 50 - cy) * zoom + h / 2.0;
                    Viewer.Move(thumbs[i], new RECT { Left = (int)Math.Round(x), Top = (int)Math.Round(y), Right = (int)Math.Round(x + 800 * zoom), Bottom = (int)Math.Round(y + 500 * zoom) });
                }
                work.Add(clock.Elapsed.TotalMilliseconds - begin);
                DwmFlush();   // wait for the next picture of the screen
                double now = clock.Elapsed.TotalMilliseconds; if (lastFrame > 0) gaps.Add(now - lastFrame); lastFrame = now;
            }
            me.Refresh();
            double cpu = (me.TotalProcessorTime - cpu0).TotalMilliseconds / clock.Elapsed.TotalMilliseconds / Environment.ProcessorCount * 100;
            gaps.Sort(); work.Sort();
            double P(List<double> v, double q) => v.Count == 0 ? 0 : Math.Round(v[(int)Math.Min(v.Count - 1, v.Count * q)], 2);
            var result = new
            {
                pictures = count, moving = !still, seconds = Math.Round(clock.Elapsed.TotalSeconds, 1), stoppedEarly = stopped,
                framesPerSecond = Math.Round(gaps.Count / clock.Elapsed.TotalSeconds, 1), msBetweenFrames = new { middle = P(gaps, .5), worst1percent = P(gaps, .99), worst = P(gaps, 1) },
                msToMoveAllPictures = new { middle = P(work, .5), worst1percent = P(work, .99) }, ourCpuPercent = Math.Round(cpu, 2)
            };
            string json = JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true });
            Console.WriteLine(json);
            if (outFile != null) File.WriteAllText(outFile, json);
        }
        finally { foreach (var s in sources) s.Dispose(); }
        return 0;
    }
}

/// <summary>Counts the real windows by situation and asks Windows whether it would give a picture. Shows and moves nothing.</summary>
static class Inventory
{
    public static int Run()
    {
        Viewer.Register();
        nint asker = Viewer.Cover(true);   // never shown: it only asks
        var list = new List<(string Program, string Situation, bool Admin, string Answer)>();
        EnumWindows((h, _) =>
        {
            long ex = GetWindowLongPtr(h, -20);
            if (!IsWindowVisible(h) || GetWindow(h, 4) != 0 || (ex & ExToolWindow) != 0 || Title(h) == "" || h == asker) return true;
            DwmGetWindowAttribute(h, DwmwaCloaked, out int cloaked, 4);
            GetWindowThreadProcessId(h, out uint pid);
            string name = "?"; try { name = Process.GetProcessById((int)pid).ProcessName; } catch { }
            int hr = DwmRegisterThumbnail(asker, h, out var t); var size = new SIZE();
            if (hr == 0) { DwmQueryThumbnailSourceSize(t, out size); DwmUnregisterThumbnail(t); }
            string where = IsIconic(h) ? "minimized" : cloaked switch { 0 => "on this desktop", 1 => "cloaked by the app", 2 => "cloaked by Windows (other desktop or sleeping app)", _ => $"cloaked {cloaked}" };
            list.Add((name, where, IsAdmin(pid), hr == 0 ? $"picture {size.Cx}x{size.Cy}" : $"refused {hr:X}"));
            return true;
        }, 0);
        DestroyWindow(asker);
        foreach (var w in list) Console.WriteLine($"{w.Program,-26} {w.Situation,-52} {(w.Admin ? "administrator" : "normal"),-14} {w.Answer}");
        return 0;
    }

    static bool IsAdmin(uint pid)
    {
        var p = OpenProcess(0x1000, false, pid);
        if (p == 0) return true;   // Windows does not even let us look: it runs with more rights than we have
        try
        {
            if (!OpenProcessToken(p, 8, out var token)) return true;
            try { return GetTokenInformation(token, 20, out int elevated, 4, out _) && elevated != 0; } finally { CloseHandle(token); }
        }
        finally { CloseHandle(p); }
    }
}
