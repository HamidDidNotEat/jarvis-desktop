using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Canvas;

/// <summary>An open window as the user knows it. Place = where it really is on the screen (without the invisible border). Owned = its dialogs and tool windows, which go where it goes.</summary>
sealed record DesktopWindow(nint Handle, uint ProcessId, string Title, RECT Place, bool Minimized, nint Monitor)
{
    public Layout.Key Key => new(Handle, ProcessId);
    /// <summary>The lowest one first.</summary>
    public List<(nint Handle, RECT Place)> Owned { get; } = [];
    /// <summary>The same window in the same place? (The lists of dialogs are compared too.)</summary>
    public bool Like(DesktopWindow o) => Handle == o.Handle && Title == o.Title && Place.Equals(o.Place) && Minimized == o.Minimized && Owned.SequenceEqual(o.Owned);
}

static class WindowList
{
    const long ToolWindowStyle = 0x80, AppWindowStyle = 0x40000;
    /// <summary>Parts of Windows itself, never a window of the user: desktop, taskbars, Start menu and search, quick settings, task view, the small icons, the language switch.</summary>
    static readonly string[] Shell = ["Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "ControlCenterWindow", "TopLevelWindowForOverflowXamlIsland", "NotifyIconOverflowWindow", "Shell_LightDismissOverlay", "Shell_InputSwitchTopLevelWindow", "MultitaskingViewFrame", "ForegroundStaging", "LauncherTipWnd"];

    /// <summary>All windows that would be in Alt+Tab, the front one first. "only" narrows it down for tests.</summary>
    public static List<DesktopWindow> Read(Func<uint, bool>? only = null)
    {
        var list = new List<DesktopWindow>(); var owned = new List<(nint Handle, nint Root)>(); uint own = (uint)Environment.ProcessId; var shell = GetShellWindow();
        EnumWindows((h, _) => { if (Look(h, own, shell, only, owned) is { } w) list.Add(w); return true; }, 0);
        foreach (var (h, root) in owned) if (list.Find(w => w.Handle == root) is { Minimized: false } of && DwmGetWindowRect(h, 9, out var r, 16) == 0 && r is { Width: > 3, Height: > 3 }) of.Owned.Insert(0, (h, r));
        return list;
    }

    static DesktopWindow? Look(nint h, uint own, nint shell, Func<uint, bool>? only, List<(nint, nint)> owned)
    {
        if (h == shell || !IsWindowVisible(h)) return null;
        long style = GetWindowLongPtr(h, -20); nint owner = GetWindow(h, 4); GetWindowThreadProcessId(h, out uint pid); if (pid == own || only?.Invoke(pid) == false) return null;
        if (DwmGetWindowAttribute(h, 14, out int cloaked, 4) == 0 && cloaked != 0 && only == null) return null;   // on another virtual desktop, or a sleeping app
        if (owner != 0 && (style & AppWindowStyle) == 0 && GetAncestor(h, 3) is var root && IsWindowVisible(root) && GetWindowRect(root, out var o) && o is { Width: >= 40, Height: >= 40 }) { if ((style & (ClickThrough | OnTop)) == 0) owned.Add((h, root)); return null; }   // (some old programs own their real window with an invisible one: then it counts itself)
        if ((style & ToolWindowStyle) != 0) return null;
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
