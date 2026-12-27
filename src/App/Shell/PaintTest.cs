#if DEBUG
using System.Diagnostics;
using JarvisDesktop.Canvas;

namespace JarvisDesktop.App;

/// <summary>For tests: corners and title colors on two invisible windows of another program, and on a third one that opens later.</summary>
static class PaintTest
{
    public static int Run(string exe)
    {
        int wrong = 0; var ids = new HashSet<uint>(); var made = new List<Process>(); void Check(string what, bool ok) { Log.Write($"{(ok ? "ok   " : "WRONG")} {what}"); if (!ok) wrong++; } int Corner(nint h) => Native.DwmGetWindowAttribute(h, 33, out int v, 4) == 0 ? v : -1;
        nint Window(int n) { var p = Process.Start(new ProcessStartInfo(exe, $"--window {n} {n * 80} {n * 60} 800 500 --cloaked") { RedirectStandardOutput = true, RedirectStandardInput = true, CreateNoWindow = true })!; ids.Add((uint)p.Id); made.Add(p); return nint.Parse(p.StandardOutput.ReadLine()!); }
        void Pump(int ms) { for (var t = Stopwatch.StartNew(); t.ElapsedMilliseconds < ms; Thread.Sleep(3)) while (Native.PeekMessage(out var m, 0, 0, 0, 1)) { Native.TranslateMessage(ref m); Native.DispatchMessage(ref m); } }
        try
        {
            nint a = Window(1), b = Window(2); int round = 2; Native.DwmSetWindowAttribute(b, 33, ref round, 4); using var paint = new WindowPaint(ids.Contains); paint.Wear(0, 0x0D262B); Pump(200); Check("square corners on both windows", Corner(a) == 1 && Corner(b) == 1);
            nint c = Window(3); Pump(700); Check("a window that opens later gets them too", Corner(c) == 1); paint.Wear(4, null); Pump(100); Check("slightly round", Corner(a) == 3 && Corner(c) == 3); paint.Wear(8, null); Pump(100); Check("back: as Windows decides, and the window with its own wish has it again", Corner(a) == 0 && Corner(b) == 2 && Corner(c) == 0);
            for (int i = 0; i < 20; i++) { paint.Wear(0, 0x0D262B); GC.Collect(); GC.WaitForPendingFinalizers(); Pump(15); paint.Wear(8, null); GC.Collect(); Pump(5); } Check("on and off twenty times", Corner(a) == 0 && Corner(b) == 2);
        }
        finally { foreach (var p in made) { try { p.Kill(); } catch (InvalidOperationException oops) { Log.Quiet(oops); } } }
        return wrong;
    }
}
#endif
