using System.Runtime.InteropServices;

namespace JarvisDesktop.Reports;

/// <summary>What is on the screens right now, from the front to the back. Places, kinds and programs, never titles.</summary>
public static class ScreenNow
{
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; } [StructLayout(LayoutKind.Sequential)] struct MONITOR { public int Size; public RECT All, Work; public uint Flags; } delegate bool Each(nint h, nint data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Each each, nint data); [DllImport("user32.dll")] static extern bool IsWindowVisible(nint h); [DllImport("user32.dll")] static extern bool IsIconic(nint h); [DllImport("user32.dll")] static extern bool IsZoomed(nint h); [DllImport("user32.dll")] static extern bool GetWindowRect(nint h, out RECT r); [DllImport("user32.dll")] static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint process); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(nint h, [Out] char[] name, int length); [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern nint GetWindowLongPtr(nint h, int index); [DllImport("user32.dll")] static extern nint MonitorFromWindow(nint h, uint how); [DllImport("user32.dll")] static extern bool GetMonitorInfoW(nint monitor, ref MONITOR m);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(nint h, int what, out int value, int size); [DllImport("kernel32.dll")] static extern nint OpenProcess(uint rights, bool inherit, uint id); [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(nint process, uint how, [Out] char[] name, ref int length);

    /// <summary>The file name of the program a window belongs to. Works for programs with more rights, too.</summary>
    public static string ProgramOf(nint window) { GetWindowThreadProcessId(window, out uint id); return ProgramOf(id); }
    public static string ProgramOf(uint id)
    {
        nint p = OpenProcess(0x1000, false, id); if (p == 0) return "process " + id; var name = new char[1024]; int n = name.Length; bool good = QueryFullProcessImageNameW(p, 0, name, ref n); CloseHandle(p); return good ? Path.GetFileName(new string(name, 0, n)) : "process " + id;
    }
    public static string ClassOf(nint window) { var name = new char[256]; return new string(name, 0, GetClassNameW(window, name, name.Length)); }

    public static List<string> Lines()
    {
        var rows = new List<string>(); int others = 0, skipped = 0; nint front = GetForegroundWindow();
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || !GetWindowRect(h, out var r)) return true; string program = ProgramOf(h), kind = ClassOf(h); int w = r.R - r.L, high = r.B - r.T; bool own = program.Equals("JarvisDesktop.exe", StringComparison.OrdinalIgnoreCase), taskbar = kind is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd";
            _ = DwmGetWindowAttribute(h, 14, out int cloaked, 4); if (!own && !taskbar) { if (cloaked != 0 || w < 80 || high < 80) return true; if (++others > 25) { skipped++; return true; } }
            var m = new MONITOR { Size = Marshal.SizeOf<MONITOR>() }; GetMonitorInfoW(MonitorFromWindow(h, 2), ref m); long style = GetWindowLongPtr(h, -20); var flags = new List<string>();
            if (h == front) flags.Add("in front"); if ((style & 8) != 0) flags.Add("topmost"); if (cloaked != 0) flags.Add("cloaked " + cloaked); if (IsIconic(h)) flags.Add("minimized"); if (IsZoomed(h)) flags.Add("maximized"); if (r.L <= m.All.L && r.T <= m.All.T && r.R >= m.All.R && r.B >= m.All.B) flags.Add("covers a whole screen");
            rows.Add($"{(own ? "* " : "")}{program} [{kind}] {r.L},{r.T} {w}x{high}{(flags.Count > 0 ? ", " + string.Join(", ", flags) : "")}"); return true;
        }, 0);
        if (skipped > 0) rows.Add($"and {skipped} more behind them"); return rows;
    }
}
