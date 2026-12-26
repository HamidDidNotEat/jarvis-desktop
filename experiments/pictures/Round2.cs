using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using static JarvisDesktop.Experiments.Pictures.Native;

namespace JarvisDesktop.Experiments.Pictures;

/// <summary>
/// Second round, built on what the first one showed:
///   strips  how much of a browser window must stay visible so that it keeps drawing (one browser per run, two runs can go side by side)
///   colors  minimized windows are far too bright on an HDR screen: does lowering the opacity on black correct it?
///   corners does a picture keep the round corners of the window?
/// </summary>
static class Round2
{
    const int W = 800, H = 500, VW = 400, VH = 250;

    static void Wait(int ms) { for (var t = Stopwatch.StartNew(); t.ElapsedMilliseconds < ms; Thread.Sleep(5)) Pump(); }

    static int Changes(Viewer v, int ms)
    {
        ulong last = v.Capture(); int n = 0;
        for (var t = Stopwatch.StartNew(); t.ElapsedMilliseconds < ms; Thread.Sleep(8)) { Pump(); ulong now = v.Capture(); if (now != last) { n++; last = now; } }
        return n;
    }

    public static int Strips(string browser, string exe, int slot, string temp)
    {
        int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1), x = slot == 0 ? sw - W - 40 : 460, y = sh - H - 60, vx = x - VW - 30;
        long started = Environment.TickCount64;
        string dir = Path.Combine(temp, browser); Directory.CreateDirectory(dir);
        string page = Path.Combine(dir, "pattern.html"); File.WriteAllText(page, LiveTest.PatternPage);
        using var viewer = new Viewer(vx, sh - VH - 60, VW, VH);
        nint cover = Viewer.Cover(false);
        using var app = App.Browser(browser, exe, page, Path.Combine(dir, "profile"), x, y, W, H);
        if (app == null) { Console.WriteLine($"{browser}: did not start"); return 1; }
        var h = app.Hwnd;
        try
        {
            void Front() { SetWindowPos(h, HwndTopmost, x, y, W, H, SwpNoActivate | SwpShowWindow); }
            void Case(string what, Action set, Action undo)
            {
                if (IdleMs() + 300 < Environment.TickCount64 - started) { Console.WriteLine("stopped: someone uses the PC"); return; }
                Front(); Wait(250); set(); viewer.Clear();
                viewer.Add(h, new RECT { Right = VW, Bottom = VH }, out _);
                Wait(900); int n = Changes(viewer, 900);
                Console.WriteLine($"{browser,-8} {what,-52} {(n >= 5 ? "live" : "frozen"),-7} page says {app.Drawn().PageState}");
                undo();
            }
            Case("in front", Front, () => { });
            foreach (int s in new[] { 4, 9, 16, 32 })
                Case($"parked at the bottom, top {s} pixels on the screen", () => SetWindowPos(h, HwndTopmost, x, sh - s, W, H, SwpNoActivate), () => { });
            foreach (int s in new[] { 2, 9, 16 })
                Case($"under a normal window, left {s} pixels uncovered", () => SetWindowPos(cover, HwndTopmost, x + s, y - 12, W + 24, H + 24, SwpNoActivate | SwpShowWindow), () => ShowWindow(cover, SwHide));
        }
        finally { DestroyWindow(cover); }
        return 0;
    }

    public static int ColorsAndCorners(string outDir, double sdrWhiteNits)
    {
        int sw = GetSystemMetrics(0), sh = GetSystemMetrics(1), x = 1300, y = 120;
        using var app = App.Simple(x, y, W, H);
        var h = app.Hwnd; SetWindowPos(h, HwndTopmost, x, y, W, H, SwpNoActivate | SwpShowWindow);
        // 1:1 size with a margin, so that the corners can be looked at pixel by pixel
        using var viewer = new Viewer(420, 120, W + 20, H + 20, black: true);
        var place = new RECT { Left = 10, Top = 10, Right = 10 + W - 14, Bottom = 10 + H - 7 };
        viewer.Add(h, place, out var thumb);
        Wait(900); viewer.Capture(); string normal = viewer.CommonColor(); viewer.Picture().Save(Path.Combine(outDir, "corner-normal.png"), ImageFormat.Png);
        app.Command("min"); Wait(900); viewer.Capture(); string bright = viewer.CommonColor();
        viewer.Picture().Save(Path.Combine(outDir, "minimized-as-is.png"), ImageFormat.Png);
        // In HDR, Windows multiplies the light of the stored picture by (white level / 80) once too often. Opacity works on the
        // screen values, not on the light, so the correction needs the 2.2 root. Bright parts stay darker than normal: a dimmed look.
        // (First try was 80 / white level without the root: far too dark.)
        byte opacity = (byte)Math.Round(255 * Math.Pow(80 / sdrWhiteNits, 1 / 2.2));
        Viewer.Move(thumb, place, opacity); Wait(500); viewer.Capture(); string corrected = viewer.CommonColor(); viewer.Picture().Save(Path.Combine(outDir, "minimized-corrected.png"), ImageFormat.Png);
        Console.WriteLine($"blue block (drawn as 204080): normal {normal}, minimized {bright}, minimized with opacity {opacity}/255 on black {corrected}");
        return 0;
    }
}
