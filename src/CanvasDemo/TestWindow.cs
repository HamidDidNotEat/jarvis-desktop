using System.Runtime.InteropServices;

/// <summary>A normal window with a color, a big number and a moving stripe, so that one can see whether its picture is live.</summary>
static class TestWindow
{
    delegate nint WndProc(nint h, uint m, nint w, nint l);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct WC { public uint Size, Style; public WndProc Proc; public int A, B; public nint Instance, Icon, Cursor, Background; public string? Menu; public string Name; public nint Small; }
    [StructLayout(LayoutKind.Sequential)] struct PS { public nint Dc; public int Erase; public RECT R; public int A, B; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] C; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassEx(ref WC c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint CreateWindowEx(uint ex, string c, string t, uint s, int x, int y, int w, int h, nint p, nint m, nint i, nint l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint DefWindowProc(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll")] static extern bool ShowWindow(nint h, int c); [DllImport("user32.dll")] static extern nuint SetTimer(nint h, nuint i, uint ms, nint p); [DllImport("user32.dll")] static extern bool InvalidateRect(nint h, nint r, bool e); [DllImport("user32.dll")] static extern bool GetClientRect(nint h, out RECT r);
    [DllImport("user32.dll")] static extern nint BeginPaint(nint h, out PS p); [DllImport("user32.dll")] static extern bool EndPaint(nint h, ref PS p); [DllImport("user32.dll")] static extern int FillRect(nint d, ref RECT r, nint b); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int DrawText(nint d, string s, int n, ref RECT r, uint f);
    [DllImport("gdi32.dll")] static extern nint CreateSolidBrush(uint c); [DllImport("gdi32.dll")] static extern bool DeleteObject(nint o); [DllImport("gdi32.dll")] static extern int SetBkMode(nint d, int m); [DllImport("gdi32.dll")] static extern uint SetTextColor(nint d, uint c); [DllImport("gdi32.dll")] static extern nint SelectObject(nint d, nint o);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern nint CreateFont(int h, int w, int e, int o, int b, uint i, uint u, uint s, uint c, uint p, uint k, uint q, uint t, string f); [DllImport("kernel32.dll")] static extern nint GetModuleHandle(nint n); [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint h, int w, ref int v, int s);
    static readonly uint[] Colors = [0x5B3A2E, 0x3E5B2E, 0x2E3E6B, 0x5B2E54, 0x4F4A2C, 0x2C4F6F, 0x3A3A3A, 0x64422A];
    static readonly WndProc Proc = Handle; static int _number, _tick; static string? _hear;

    public static int Run(string[] a)
    {
        int at = Array.IndexOf(a, "--window"); int N(int i) => int.Parse(a[at + i]); _number = N(1); int ear = Array.IndexOf(a, "--hear"); if (ear >= 0) _hear = a[ear + 1];
        var c = new WC { Size = (uint)Marshal.SizeOf<WC>(), Style = 3, Proc = Proc, Instance = GetModuleHandle(0), Name = "JarvisDesktop.TestWindow" }; RegisterClassEx(ref c);
        var h = CreateWindowEx(0, c.Name, $"Test window {_number}", a.Contains("--full") ? 0x80000000 : 0x00CF0000, N(2), N(3), N(4), N(5), 0, 0, c.Instance, 0); if (a.Contains("--cloaked")) { int hidden = 1; DwmSetWindowAttribute(h, 13, ref hidden, 4); }
        ShowWindow(h, 4); if (a.Contains("--max")) ShowWindow(h, 3); SetTimer(h, 1, 40, 0); Console.WriteLine(h);
        while (Program.GetMessage(out var m, 0, 0, 0) > 0) { Program.TranslateMessage(ref m); Program.DispatchMessage(ref m); }
        return 0;
    }
    static nint Handle(nint h, uint m, nint w, nint l)
    {
        if (_hear != null && m is 0x201 or 0x100 or 0x20A) try { File.AppendAllText(_hear!, m == 0x201 ? $"down {(short)(l & 0xFFFF)},{(short)(l >> 16 & 0xFFFF)}\n" : m == 0x100 ? $"key {w}\n" : "wheel\n"); } catch (IOException) { }
        if (m == 0x113) { _tick++; InvalidateRect(h, 0, false); return 0; }
        if (m == 0x14) return 1; if (m == 2) Environment.Exit(0); if (m != 15) return DefWindowProc(h, m, w, l);
        var dc = BeginPaint(h, out var p); GetClientRect(h, out var r); nint back = CreateSolidBrush(Colors[(_number - 1) % Colors.Length]), stripe = CreateSolidBrush(0x94BD9D); FillRect(dc, ref r, back);
        int x = _tick * 14 % Math.Max(1, r.Right); var s = new RECT { Left = x, Top = r.Bottom - 40, Right = x + 120, Bottom = r.Bottom - 16 }; FillRect(dc, ref s, stripe);
        nint font = CreateFont(-r.Bottom / 2, 0, 0, 0, 600, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI"), old = SelectObject(dc, font); SetBkMode(dc, 1); SetTextColor(dc, 0xF0F0F0); DrawText(dc, _number.ToString(), -1, ref r, 0x25); SelectObject(dc, old);
        DeleteObject(font); DeleteObject(back); DeleteObject(stripe); EndPaint(h, ref p); return 0;
    }
}

/// <summary>Saves pictures of the main screen or of one window (half the width and height) for checking by eye.</summary>
static class Screen
{
    [DllImport("user32.dll")] static extern nint GetDC(nint h); [DllImport("user32.dll")] static extern int ReleaseDC(nint h, nint d); [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
    [DllImport("gdi32.dll")] static extern nint CreateCompatibleDC(nint d); [DllImport("gdi32.dll")] static extern bool DeleteDC(nint d); [DllImport("gdi32.dll")] static extern nint SelectObject(nint d, nint o); [DllImport("gdi32.dll")] static extern bool DeleteObject(nint o); [DllImport("gdi32.dll")] static extern int SetStretchBltMode(nint d, int m);
    [DllImport("gdi32.dll")] static extern bool StretchBlt(nint d, int x, int y, int w, int h, nint s, int sx, int sy, int sw, int sh, uint r); [StructLayout(LayoutKind.Sequential)] struct BI { public uint Size; public int W, H; public ushort P, B; public uint C, S; public int X, Y; public uint U, I; }
    [DllImport("gdi32.dll")] static extern nint CreateDIBSection(nint d, ref BI b, uint u, out nint bits, nint s, uint o);
    delegate bool Each(nint h, nint a, nint b, nint c); delegate bool EachWindow(nint h, nint l); [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(nint dc, nint clip, Each p, nint l); [DllImport("user32.dll")] static extern bool GetMonitorInfo(nint m, int[] info); [DllImport("user32.dll")] static extern bool EnumWindows(EachWindow p, nint l);
    [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out RECT r); [DllImport("user32.dll")] static extern bool PrintWindow(nint h, nint dc, uint how); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(nint h, System.Text.StringBuilder s, int n);
    public static List<(int X, int Y, int W, int H)> All() { var list = new List<(int, int, int, int)>(); EnumDisplayMonitors(0, 0, (m, _, _, _) => { var i = new int[10]; i[0] = 40; GetMonitorInfo(m, i); list.Add((i[1], i[2], i[3] - i[1], i[4] - i[2])); return true; }, 0); return list; }
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern nint Style(nint h, int i); public static long ExStyle(nint h) => Style(h, -20);
    public static List<nint> OwnWindows(string cls) { var list = new List<nint>(); EnumWindows((h, _) => { GetWindowThreadProcessId(h, out uint pid); var s = new System.Text.StringBuilder(100); GetClassName(h, s, 100); if (pid == Environment.ProcessId && s.ToString() == cls) list.Add(h); return true; }, 0); return list; }
    public static void SaveWindow(nint h, string file)
    {
        GetWindowRect(h, out var r); int w = r.Right - r.Left, ht = r.Bottom - r.Top; var screen = GetDC(0); var dc = CreateCompatibleDC(screen); var b = new BI { Size = 40, W = w, H = ht, P = 1, B = 32 }; var map = CreateDIBSection(dc, ref b, 0, out _, 0, 0); var old = SelectObject(dc, map);
        PrintWindow(h, dc, 2); Save(file, dc, w, ht); SelectObject(dc, old); DeleteObject(map); DeleteDC(dc); ReleaseDC(0, screen);
    }
    public static void Save(string file) { var screen = GetDC(0); Save(file, screen, GetSystemMetrics(0), GetSystemMetrics(1)); ReleaseDC(0, screen); }
    static void Save(string file, nint screen, int sw, int sh)
    {
        int w = sw / 2 & ~3, h = sh / 2; var dc = CreateCompatibleDC(screen); var b = new BI { Size = 40, W = w, H = h, P = 1, B = 24 }; var map = CreateDIBSection(dc, ref b, 0, out var bits, 0, 0); var old = SelectObject(dc, map);
        SetStretchBltMode(dc, 4); StretchBlt(dc, 0, 0, w, h, screen, 0, 0, sw, sh, 0x00CC0020); var data = new byte[w * 3 * h]; Marshal.Copy(bits, data, 0, data.Length); SelectObject(dc, old); DeleteObject(map); DeleteDC(dc);
        using var f = new BinaryWriter(File.Create(file)); f.Write((ushort)0x4D42); f.Write(54 + data.Length); f.Write(0); f.Write(54); f.Write(40); f.Write(w); f.Write(h); f.Write((ushort)1); f.Write((ushort)24); f.Write(0); f.Write(data.Length); f.Write(0L); f.Write(0L); f.Write(data);
    }
}
