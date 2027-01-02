using System.Runtime.InteropServices;

namespace JarvisDesktop.Settings;

/// <summary>Where the icons lie on the desktop. When the bar gets its own strip at the top, Explorer may push icons away. So their places are noted before, and put back afterwards.</summary>
public sealed record IconPlace(string Name, int X, int Y);

public static unsafe class IconPlaces
{
    [StructLayout(LayoutKind.Sequential, Size = 24)] struct Variant { public ushort Type; }
    [DllImport("ole32.dll")] static extern int CoCreateInstance(in Guid cls, void* outer, uint where, in Guid iid, out void* o); [DllImport("ole32.dll")] static extern int CoInitializeEx(void* no, uint how); [DllImport("ole32.dll")] static extern void CoTaskMemFree(void* p);
    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)] static extern int StrRetToBufW(void* name, void* item, char* to, uint length);
    static void** T(void* o) => *(void***)o; static void Drop(ref void* o) { if (o != null) ((delegate* unmanaged<void*, uint>)T(o)[2])(o); o = null; }

    /// <summary>The desktop as Explorer's own window sees it. Null when Explorer does not answer.</summary>
    static void* View()
    {
        _ = CoInitializeEx(null, 2); void* windows = null, desktop = null, services = null, browser = null, view = null, folder = null;
        try
        {
            if (CoCreateInstance(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"), null, 23, new Guid("85CB6900-4D95-11CF-960C-0080C7F4EE85"), out windows) < 0) return null;
            var none = new Variant(); var home = new Variant { Type = 3 }; int hwnd; if (((delegate* unmanaged<void*, Variant*, Variant*, int, int*, int, void**, int>)T(windows)[15])(windows, &home, &none, 8, &hwnd, 1, &desktop) < 0 || desktop == null) return null;
            services = As(desktop, new("6d5140c1-7436-11ce-8034-00aa006009fa")); if (services == null) return null;
            var top = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"); var iid = new Guid("000214E2-0000-0000-C000-000000000046"); if (((delegate* unmanaged<void*, Guid*, Guid*, void**, int>)T(services)[3])(services, &top, &iid, &browser) < 0) return null;
            if (((delegate* unmanaged<void*, void**, int>)T(browser)[15])(browser, &view) < 0) return null; folder = As(view, new("cde725b0-ccc9-4519-917e-325d72fab4ce")); return folder;
        }
        finally { Drop(ref windows); Drop(ref desktop); Drop(ref services); Drop(ref browser); Drop(ref view); }
    }
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int i); [DllImport("user32.dll")] static extern uint GetDpiForSystem();
    /// <summary>The places on the desktop that belong to the icons, in pixels of the screens. Empty when the icons are switched off.</summary>
    public static List<(int Left, int Top, int Right, int Bottom)> Cells()
    {
        var list = new List<(int, int, int, int)>(); using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced")) if (k?.GetValue("HideIcons") is 1) return list; void* view = View(); if (view == null) return list;
        try
        {
            int n; var cell = stackalloc int[2]; if (((delegate* unmanaged<void*, uint, int*, int>)T(view)[7])(view, 2, &n) < 0) return list; if (((delegate* unmanaged<void*, int*, int>)T(view)[12])(view, cell) < 0 || cell[0] < 20 || cell[1] < 20) (cell[0], cell[1]) = (100, 110);
            int size = 48, mode; void* more = As(view, new("1af3a467-214f-4298-908e-06b03e0b39f9")); if (more != null) { int s; if (((delegate* unmanaged<void*, int*, int*, int>)T(more)[36])(more, &mode, &s) >= 0 && s is >= 16 and <= 256) size = s * (int)GetDpiForSystem() / 96; Drop(ref more); }
            var (x0, y0) = Corner(); var at = stackalloc int[2];
            for (int i = 0; i < Math.Min(n, 1000); i++) { void* item; if (((delegate* unmanaged<void*, int, void**, int>)T(view)[6])(view, i, &item) < 0) continue; if (((delegate* unmanaged<void*, void*, int*, int>)T(view)[11])(view, item, at) >= 0) { int l = x0 + at[0] + size / 2 - cell[0] / 2, t = y0 + at[1] - 3; list.Add((l, t, l + cell[0], t + cell[1])); } CoTaskMemFree(item); }
            return list;
        }
        finally { Drop(ref view); }
    }
    [StructLayout(LayoutKind.Sequential)] struct Box { public int L, T, R, B; } [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowExW(nint parent, nint after, string? cls, string? title); [DllImport("user32.dll")] static extern nint GetShellWindow(); [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out Box r);
    /// <summary>The upper left corner of the layer with the icons. Usually that of all screens together, but the layer may have moved with the ground.</summary>
    static (int X, int Y) Corner()
    {
        nint view = FindWindowExW(GetShellWindow(), 0, "SHELLDLL_DefView", null); for (nint h = 0; view == 0 && (h = FindWindowExW(0, h, "WorkerW", null)) != 0;) view = FindWindowExW(h, 0, "SHELLDLL_DefView", null);
        nint list = view == 0 ? 0 : FindWindowExW(view, 0, "SysListView32", null); return list != 0 && GetWindowRect(list, out var r) ? (r.L, r.T) : (GetSystemMetrics(76), GetSystemMetrics(77));
    }
    static void* As(void* o, Guid iid) { void* r; return ((delegate* unmanaged<void*, Guid*, void**, int>)T(o)[0])(o, &iid, &r) < 0 ? null : r; }

    delegate void Each(void* view, void* item, string name, int x, int y);
    static bool Walk(Each what)
    {
        void* view = View(), folder = null; if (view == null) return false;
        try
        {
            if (((delegate* unmanaged<void*, int>)T(view)[14])(view) == 0) return false;                          // Explorer sorts the icons by itself: then every place is right
            var iid = new Guid("000214E6-0000-0000-C000-000000000046"); int n; if (((delegate* unmanaged<void*, Guid*, void**, int>)T(view)[5])(view, &iid, &folder) < 0 || ((delegate* unmanaged<void*, uint, int*, int>)T(view)[7])(view, 2, &n) < 0) return false;
            char* text = stackalloc char[600]; byte* name = stackalloc byte[288]; int* at = stackalloc int[2];
            for (int i = 0; i < Math.Min(n, 2000); i++)
            {
                void* item; if (((delegate* unmanaged<void*, int, void**, int>)T(view)[6])(view, i, &item) < 0) continue;
                if (((delegate* unmanaged<void*, void*, int*, int>)T(view)[11])(view, item, at) >= 0 && ((delegate* unmanaged<void*, void*, uint, void*, int>)T(folder)[11])(folder, item, 0x8000, name) >= 0 && StrRetToBufW(name, item, text, 600) >= 0) what(view, item, new string(text), at[0], at[1]);
                CoTaskMemFree(item);
            }
            return true;
        }
        finally { Drop(ref folder); Drop(ref view); }
    }

    public static List<IconPlace> Read() { var list = new List<IconPlace>(); Walk((_, _, name, x, y) => list.Add(new(name, x, y))); return list; }
    /// <summary>Moves back only the icons that lie somewhere else now. Returns how many.</summary>
    public static int Put(List<IconPlace> wanted)
    {
        var by = wanted.GroupBy(w => w.Name).ToDictionary(g => g.Key, g => g.First()); int moved = 0;
        Walk((view, item, name, x, y) => { if (!by.TryGetValue(name, out var w) || w.X == x && w.Y == y) return; var to = stackalloc int[2] { w.X, w.Y }; if (((delegate* unmanaged<void*, uint, void**, int*, uint, int>)T(view)[16])(view, 1, &item, to, 0x80) >= 0) moved++; }); return moved;
    }
}
