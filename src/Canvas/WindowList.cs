using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Canvas;

/// <summary>An open window as the user knows it. Place = where it really is on the screen (without the invisible border).</summary>
sealed record DesktopWindow(nint Handle, uint ProcessId, string Title, RECT Place, bool Minimized, nint Monitor)
{
    public Layout.Key Key => new(Handle, ProcessId);
}

static class WindowList
{
    const long ToolWindowStyle = 0x80, AppWindowStyle = 0x40000;
    static readonly string[] Shell = ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd"];

    /// <summary>All windows that would be in Alt+Tab, the front one first. "only" narrows it down for tests.</summary>
    public static List<DesktopWindow> Read(Func<uint, bool>? only = null)
    {
        var list = new List<DesktopWindow>(); uint own = (uint)Environment.ProcessId; var shell = GetShellWindow();
        EnumWindows((h, _) => { if (Look(h, own, shell, only) is { } w) list.Add(w); return true; }, 0);
        return list;
    }

    static DesktopWindow? Look(nint h, uint own, nint shell, Func<uint, bool>? only)
    {
        if (h == shell || !IsWindowVisible(h)) return null;
        long style = GetWindowLongPtr(h, -20);
        if ((style & ToolWindowStyle) != 0 || ((style & AppWindowStyle) == 0 && GetWindow(h, 4) != 0)) return null;
        if (DwmGetWindowAttribute(h, 14, out int cloaked, 4) == 0 && cloaked != 0 && only == null) return null;   // on another virtual desktop, or a sleeping app
        GetWindowThreadProcessId(h, out uint pid); if (pid == own || only?.Invoke(pid) == false) return null;
        string title = Title(h); if (title == "" || Shell.Contains(ClassOf(h))) return null;
        bool minimized = IsIconic(h); RECT place;
        if (minimized) place = PlaceAfterRestore(h); else if (DwmGetWindowRect(h, 9, out place, 16) != 0) return null;
        return place.Width < 40 || place.Height < 40 ? null : new(h, pid, title, place, minimized, MonitorFromRect(ref place, 2));
    }

    /// <summary>Where a minimized window will be when it comes back.</summary>
    static RECT PlaceAfterRestore(nint h)
    {
        var p = new WINDOWPLACEMENT { Length = 44 }; GetWindowPlacement(h, ref p); var r = p.Normal;
        var i = new MONITORINFOEX { Size = 104 }; if (!GetMonitorInfo(MonitorFromRect(ref r, 2), ref i)) return r;
        if ((p.Flags & 2) != 0) return i.Work;                                              // it was maximized
        int dx = i.Work.Left - i.Monitor.Left, dy = i.Work.Top - i.Monitor.Top;             // Windows counts from the free area here
        return new() { Left = r.Left + dx, Top = r.Top + dy, Right = r.Right + dx, Bottom = r.Bottom + dy };
    }
}
