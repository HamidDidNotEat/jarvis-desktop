using System.Diagnostics;
using System.Runtime.InteropServices;
using JarvisDesktop.Canvas;
using static JarvisDesktop.Canvas.Native;

/// <summary>
/// The only test that needs the real mouse: small windows are really clicked, one of our own and a browser. It waits until nobody has used the
/// PC for a while, is over after about 20 seconds, and stops at the first movement of the real mouse.
/// </summary>
static unsafe class RealUse
{
    [StructLayout(LayoutKind.Sequential)] struct LAST { public uint Size, Time; } [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LAST l); [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint Type, Free; public int X, Y, Data; public uint Flags, Time; public nint Extra; } [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT* all, int size); [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y); [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, nint extra);
    delegate nint HookProc(int code, nint w, nint l); [DllImport("user32.dll")] static extern nint SetWindowsHookEx(int what, HookProc p, nint module, uint thread); [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(nint h); [DllImport("user32.dll")] static extern nint CallNextHookEx(nint h, int code, nint w, nint l); [DllImport("user32.dll")] static extern bool GetClientRect(nint h, out RECT r); [DllImport("user32.dll")] static extern bool ClientToScreen(nint h, ref POINT p);
    static readonly HookProc Proc = (c, w, l) => { if (c == 0 && (Marshal.ReadInt32(l, 12) & 1) == 0) _somebody = true; return CallNextHookEx(0, c, w, l); }; static bool _somebody; static int _wrong; static readonly INPUT[] One = new INPUT[1];
    static void Do(uint flags, int data = 0) { var i = new INPUT { Flags = flags, Data = data }; SendInput(1, &i, sizeof(INPUT)); }
    static void Pump(int ms) { for (var t = Stopwatch.StartNew(); t.ElapsedMilliseconds < ms && !_somebody; Thread.Sleep(2)) while (Program.PeekMessage(out var m, 0, 0, 0, 1)) { Program.TranslateMessage(ref m); Program.DispatchMessage(ref m); } if (_somebody) throw new OperationCanceledException("somebody uses the PC"); }
    static void Move(int x, int y) { GetCursorPos(out var p); for (int i = 1; i <= 12; i++) { SetCursorPos(p.X + (x - p.X) * i / 12, p.Y + (y - p.Y) * i / 12); Do(1); Pump(12); } Pump(120); }
    static void Click() { Do(2); Pump(70); Do(4); Pump(450); }
    static void Check(string what, bool ok, string more = "") { Console.WriteLine($"  {(ok ? "ok   " : "WRONG")} {what}{(more.Length > 0 ? ": " + more : "")}"); if (!ok) _wrong++; }
    static uint Idle() { var l = new LAST { Size = 8 }; GetLastInputInfo(ref l); return (uint)Environment.TickCount - l.Time; }

    public static int Run(string folder, string browser, string page, int seconds)
    {
        Directory.CreateDirectory(folder); var wait = Stopwatch.StartNew(); while (Idle() < seconds * 1000 || FillsScreen(GetForegroundWindow())) { if (wait.Elapsed.TotalMinutes > 28) { Console.WriteLine("nobody has left the PC alone"); return 3; } Thread.Sleep(1000); }
        Console.WriteLine($"begins after {wait.Elapsed.TotalMinutes:0.0} minutes"); JarvisDesktop.Log.Start(folder, "real-use"); string heard = Path.Combine(folder, "heard.txt"); File.Delete(heard); GetCursorPos(out var before); nint front = GetForegroundWindow(), hook = 0; var made = new List<Process>(); CanvasView? view = null;
        try
        {
            hook = SetWindowsHookEx(14, Proc, GetModuleHandle(0), 0); var own = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--window 1 260 220 1000 700 --hear \"{heard}\"") { RedirectStandardOutput = true })!; made.Add(own); nint mine = nint.Parse(own.StandardOutput.ReadLine()!);
            var web = Process.Start(new ProcessStartInfo(browser, $"--user-data-dir=\"{Path.Combine(folder, "profile")}\" --no-first-run --no-default-browser-check --window-position=1330,240 --window-size=1060,760 \"--app={new Uri(page)}\"") { UseShellExecute = false })!; made.Add(web); DesktopWindow? other = null; for (int i = 0; i < 80 && other == null; i++) { Pump(100); other = WindowList.Read().Find(w => w.Title.StartsWith("waiting", StringComparison.Ordinal)); } if (other == null) { Check("the browser opens", false); return 1; } Pump(700);
            var ids = new HashSet<uint> { (uint)own.Id, other.ProcessId }; view = new CanvasView(new() { Endless = true, Together = true, Range = .5, Only = ids.Contains, Log = Console.WriteLine, GroundBgr = 0x0A160A }); view.Zoom(-2); Pump(1100); var k = view.Covers.FirstOrDefault(); Check("looked at from further away", k != null && k.Camera.Zoom is > .5 and < .9, $"{k?.Camera.Zoom:0.00}"); if (k == null) return 1; double z = k.Camera.Zoom;
            (int X, int Y, double Lx, double Ly) Spot(nint h, double fx, double fy) { var i = k.Items.First(i => i.Window.Handle == h); var s = i.Shown; int x = k.Area.Left + s.Left + (int)(s.Width * fx), y = k.Area.Top + s.Top + (int)(s.Height * fy); return (x, y, (x - k.Area.Left - s.Left) / z, (y - k.Area.Top - s.Top) / z); }
            string Heard() { try { return File.ReadAllText(heard); } catch (IOException) { return ""; } } (double X, double Y) Inside(nint h) { var p = new POINT(); ClientToScreen(h, ref p); DwmGetWindowRect(h, 9, out var r, 16); return (p.X - r.Left, p.Y - r.Top); }

            var a = Spot(mine, .62, .58); Move(a.X - 90, a.Y - 40); Move(a.X, a.Y); Check("the mouse reaches into the window", view.Hand?.Active == true); var at = Inside(mine); Click(); Pump(150); string got = Heard(); var m = System.Text.RegularExpressions.Regex.Match(got, @"down (\d+),(\d+)"); Check("the click arrives at the right place", m.Success && Math.Abs(int.Parse(m.Groups[1].Value) - (a.Lx - at.X)) < 3 && Math.Abs(int.Parse(m.Groups[2].Value) - (a.Ly - at.Y)) < 3, $"{got.Replace("\n", " ")} expected {a.Lx - at.X:0},{a.Ly - at.Y:0}"); Check("the view stays as it is", view.IsOpen && Math.Abs(k.Camera.Zoom - z) < .001 && view.Hand?.Active == true); Check("the window has the keyboard", GetForegroundWindow() == mine);
            if (GetForegroundWindow() == mine) { keybd_event(0x4A, 0, 0, 0); keybd_event(0x4A, 0, 2, 0); Pump(200); Check("a key arrives", Heard().Contains("key 74")); } Do(0x800, -120); Pump(300); Check("the wheel arrives in the window", Heard().Contains("wheel") && Math.Abs(k.Camera.Zoom - z) < .001); Screen.Save(Path.Combine(folder, "used.bmp")); var title = Spot(mine, .4, .02); Move(title.X, title.Y); Check("the title bar belongs to the view", view.Hand?.Active != true);

            var b = Spot(other.Handle, .5, .6); Move(b.X - 60, b.Y - 30); Move(b.X, b.Y); Click(); Pump(300); string said = Title(other.Handle); var c = System.Text.RegularExpressions.Regex.Match(said, @"click (\d+),(\d+) in (\d+)x(\d+)"); DwmGetWindowRect(other.Handle, 9, out var wr, 16); double ex = b.Lx - (wr.Width - double.Parse(c.Success ? c.Groups[3].Value : "0")) / 2, ey = b.Ly - (wr.Height - double.Parse(c.Success ? c.Groups[4].Value : "0")); Check("a browser gets the click at the right place", c.Success && Math.Abs(int.Parse(c.Groups[1].Value) - ex) < 8 && Math.Abs(int.Parse(c.Groups[2].Value) - ey) < 8, $"{said}, expected about {ex:0},{ey:0}");
            if (GetForegroundWindow() == other.Handle) { keybd_event(0x4A, 0, 0, 0); keybd_event(0x4A, 0, 2, 0); Pump(300); Check("the browser gets the key", Title(other.Handle).Contains("key j"), Title(other.Handle)); }
            double fy = (wr.Height - double.Parse(c.Groups[4].Value) + 60) / wr.Height, fx = 140.0 / wr.Width; var l = Spot(other.Handle, fx, fy); Move(l.X - 20, l.Y + 30); Move(l.X, l.Y); Click(); Pump(500); Screen.Save(Path.Combine(folder, "list.bmp")); var menus = new List<string>(); for (nint h = GetTopWindow(0); h != 0 && h != other.Handle; h = GetWindow(h, 2)) { GetWindowThreadProcessId(h, out uint pid); if (pid == other.ProcessId && IsWindowVisible(h) && GetWindowRect(h, out var r) && r.Width > 20) menus.Add($"{ClassOf(h)} {r.Left},{r.Top} {r.Width}x{r.Height}"); } Console.WriteLine($"        list open at the mouse {l.X},{l.Y}: {(menus.Count > 0 ? string.Join("; ", menus) : "no window for it")}");
            Move(l.X + 20, l.Y + 62); Click(); Pump(400); Console.WriteLine("        after choosing: " + Title(other.Handle)); Check("something can be chosen from a list", Title(other.Handle).Contains("chosen"), Title(other.Handle));
        }
        catch (OperationCanceledException e) { Console.WriteLine("stopped: " + e.Message); _wrong = Math.Max(_wrong, 0); view?.Close(false); return 4; }
        catch (Exception e) { Check("no error in the test", false, e.ToString()); }
        finally { if (hook != 0) UnhookWindowsHookEx(hook); view?.Dispose(); foreach (var p in made) { try { p.Kill(true); } catch (InvalidOperationException) { } } if (!_somebody) { SetCursorPos(before.X, before.Y); SetForegroundWindow(front); } }
        foreach (string line in File.ReadAllLines(Path.Combine(folder, "log.txt")).Where(l => l.Contains(" ! ") || l.Contains(" X "))) Console.WriteLine(line); Console.WriteLine(_wrong == 0 ? "all fine" : _wrong + " wrong"); return _wrong;
    }
}
