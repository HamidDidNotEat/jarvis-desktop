using System.Runtime.InteropServices;
using static JarvisDesktop.Experiments.Pictures.Native;

namespace JarvisDesktop.Experiments.Pictures;

/// <summary>
/// A test window that draws a new pattern about 30 times per second and writes the number of drawings in its title.
/// It runs as its own program, like a real app, and obeys simple commands on its input:
/// hide, show, min, restore, cloak, uncloak, desktop {id}, quit.
/// </summary>
static class Source
{
    static readonly WndProc Proc = Handle;   // kept in a field so the garbage collector leaves it alone
    static long _frames;
    static long _lastTitle;
    static Guid _desktop;

    public static int Run(string[] a)
    {
        int Arg(string name, int fallback) { int i = Array.IndexOf(a, "--" + name); return i >= 0 ? int.Parse(a[i + 1]) : fallback; }
        var inst = GetModuleHandle(0);
        var cls = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = Proc, Instance = inst, ClassName = "JDT-Source" };
        RegisterClassEx(ref cls);
        var h = CreateWindowEx(ExNoActivate, "JDT-Source", "JDT simple frames=0 visible", WsOverlappedWindow,
            Arg("x", 100), Arg("y", 100), Arg("w", 800), Arg("h", 500), 0, 0, inst, 0);
        ShowWindow(h, SwShowNoActivate);
        SetTimer(h, 1, 33, 0);
        Console.WriteLine(h);

        new Thread(() =>
        {
            while (Console.ReadLine() is { } line)
            {
                var p = line.Split(' ');
                if (p[0] == "desktop") _desktop = Guid.Parse(p[1]);
                int code = p[0] switch { "hide" => 1, "show" => 2, "min" => 3, "restore" => 4, "cloak" => 5, "uncloak" => 6, "desktop" => 7, _ => 99 };
                PostMessage(h, WmApp, code, 0);
            }
            PostMessage(h, WmApp, 99, 0);   // the test program is gone: close too
        }) { IsBackground = true }.Start();

        while (GetMessage(out var m, 0, 0, 0) > 0) { TranslateMessage(ref m); DispatchMessage(ref m); }
        return 0;
    }

    static nint Handle(nint h, uint msg, nint w, nint l)
    {
        switch (msg)
        {
            case WmTimer:
                InvalidateRect(h, 0, false);
                if (Environment.TickCount64 - _lastTitle > 250)
                {
                    _lastTitle = Environment.TickCount64;
                    SetWindowText(h, $"JDT simple frames={_frames} visible");
                }
                return 0;
            case WmPaint:
                var dc = BeginPaint(h, out var ps);
                Draw(h, dc);
                EndPaint(h, ref ps);
                return 0;
            case WmApp:
                int on = 1, off = 0;
                switch ((int)w)
                {
                    case 1: ShowWindow(h, SwHide); break;
                    case 2: ShowWindow(h, SwShowNa); break;
                    case 3: ShowWindow(h, SwShowMinNoActive); break;
                    case 4: ShowWindow(h, SwShowNoActivate); break;
                    case 5: Console.WriteLine($"cloak {DwmSetWindowAttribute(h, DwmwaCloak, ref on, 4):X}"); break;
                    case 6: DwmSetWindowAttribute(h, DwmwaCloak, ref off, 4); break;
                    case 7: Console.WriteLine($"desktop {DesktopManager().MoveWindowToDesktop(h, ref _desktop):X}"); break;
                    default: DestroyWindow(h); break;
                }
                return 0;
            case WmDestroy: PostQuitMessage(0); return 0;
        }
        return DefWindowProc(h, msg, w, l);
    }

    /// <summary>16 blocks that show the drawing number in binary, and an orange bar that walks to the right.</summary>
    static void Draw(nint h, nint dc)
    {
        _frames++;
        GetClientRect(h, out var c);
        nint white = CreateSolidBrush(0xFFFFFF), blue = CreateSolidBrush(0x804020), orange = CreateSolidBrush(0x0080FF);
        for (int i = 0; i < 16; i++)
        {
            int bw = c.Width / 4, bh = c.Height / 4, x = i % 4 * bw, y = i / 4 * bh;
            var r = new RECT { Left = x, Top = y, Right = x + bw + 4, Bottom = y + bh + 4 };
            FillRect(dc, ref r, ((_frames >> i) & 1) == 1 ? white : blue);
        }
        int bx = (int)(_frames * 9 % Math.Max(1, c.Width));
        var bar = new RECT { Left = bx, Top = 0, Right = bx + 24, Bottom = c.Height };
        FillRect(dc, ref bar, orange);
        DeleteObject(white); DeleteObject(blue); DeleteObject(orange);
    }
}
