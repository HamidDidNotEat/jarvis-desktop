using System.Runtime.InteropServices;

/// <summary>A window that plays the desktop: one of our wallpapers on every screen. Cloaked, so nobody sees it. Its live picture is what the view shows behind the windows.</summary>
static class Wall
{
    delegate nint WndProc(nint h, uint m, nint w, nint l); [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct WC { public uint Size, Style; public WndProc Proc; public int A, B; public nint Instance, Icon, Cursor, Background; public string? Menu; public string Name; public nint Small; } [StructLayout(LayoutKind.Sequential)] struct Start { public uint Version; public nint Callback; public int A, B; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassEx(ref WC c); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint CreateWindowEx(uint ex, string c, string t, uint s, int x, int y, int w, int h, nint p, nint m, nint i, nint l); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint DefWindowProc(nint h, uint m, nint w, nint l); [DllImport("user32.dll")] static extern bool ShowWindow(nint h, int how); [DllImport("user32.dll")] static extern nint GetDC(nint h); [DllImport("user32.dll")] static extern int ReleaseDC(nint h, nint dc);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(nint h, int what, ref int v, int size); [DllImport("gdiplus.dll")] static extern int GdiplusStartup(out nint token, ref Start s, nint o); [DllImport("gdiplus.dll", CharSet = CharSet.Unicode)] static extern int GdipLoadImageFromFile(string file, out nint image); [DllImport("gdiplus.dll")] static extern int GdipCreateFromHDC(nint dc, out nint g); [DllImport("gdiplus.dll")] static extern int GdipSetInterpolationMode(nint g, int mode); [DllImport("gdiplus.dll")] static extern int GdipDrawImageRectI(nint g, nint image, int x, int y, int w, int h);
    static readonly WndProc Proc = DefWindowProc;
    public static nint Show(string file, int left, int top, int width, int height, List<(int X, int Y, int W, int H)> screens)
    {
        var c = new WC { Size = (uint)Marshal.SizeOf<WC>(), Style = 0x20, Proc = Proc, Name = "JarvisDesktop.TestWall" }; RegisterClassEx(ref c); nint h = CreateWindowEx(0x80 | 0x08000000, c.Name, "", 0x80000000, left, top, width, height, 0, 0, 0, 0); int on = 1; DwmSetWindowAttribute(h, 13, ref on, 4); ShowWindow(h, 4);
        var s = new Start { Version = 1 }; GdiplusStartup(out _, ref s, 0); if (GdipLoadImageFromFile(Path.GetFullPath(file), out nint image) != 0) throw new FileNotFoundException(file); nint dc = GetDC(h); GdipCreateFromHDC(dc, out nint g); GdipSetInterpolationMode(g, 7); foreach (var (x, y, w, ht) in screens) GdipDrawImageRectI(g, image, x - left, y - top, w, ht); ReleaseDC(h, dc); return h;
    }
}
