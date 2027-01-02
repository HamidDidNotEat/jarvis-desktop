using System.Runtime.InteropServices;
using System.Text;

namespace JarvisDesktop.Canvas;

/// <summary>The Windows calls of the canvas. Names and numbers come from winuser.h, dwmapi.h and wingdi.h.</summary>
static class Native
{
    public delegate nint WndProc(nint h, uint m, nint w, nint l);
    public delegate bool EnumProc(nint h, nint l);
    public delegate bool MonitorProc(nint monitor, nint dc, nint rect, nint l);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; public readonly int Width => Right - Left; public readonly int Height => Bottom - Top; public readonly bool Meets(RECT o) => Left < o.Right && Right > o.Left && Top < o.Bottom && Bottom > o.Top; public readonly bool Like(RECT o) => Math.Abs(Left - o.Left) < 3 && Math.Abs(Top - o.Top) < 3 && Math.Abs(Right - o.Right) < 3 && Math.Abs(Bottom - o.Bottom) < 3; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public nint Hwnd; public uint Message; public nint W, L; public uint Time; public POINT At; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct WNDCLASSEX { public uint Size, Style; public WndProc Proc; public int A, B; public nint Instance, Icon, Cursor, Background; public string? Menu; public string Name; public nint IconSmall; }
    [StructLayout(LayoutKind.Sequential)] public struct WINDOWPLACEMENT { public int Length, Flags, Show; public POINT Min, Max; public RECT Normal; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct MONITORINFOEX { public int Size; public RECT Monitor, Work; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Device; }
    [StructLayout(LayoutKind.Sequential)] public struct PAINTSTRUCT { public nint Dc; public int Erase; public RECT Paint; public int A, B; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] C; }
    [StructLayout(LayoutKind.Sequential)] public struct TRACKMOUSEEVENT { public uint Size, Flags; public nint Hwnd; public uint Time; }
    [StructLayout(LayoutKind.Sequential)] public struct WINDOWPOS { public nint Hwnd, After; public int X, Y, W, H; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; }
    [StructLayout(LayoutKind.Sequential)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
    /// <summary>dwmapi.h packs this to 1 byte. With normal packing the picture stays invisible.</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct ThumbnailProperties { public uint Flags; public RECT Destination, Source; public byte Opacity; public int Visible, ClientOnly; }

    [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(nint destination, nint source, out nint thumb);
    [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(nint thumb);
    [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(nint thumb, ref ThumbnailProperties p);
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(nint h, int what, ref int value, int size);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(nint h, int what, out int value, int size);
    [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] public static extern int DwmGetWindowRect(nint h, int what, out RECT value, int size);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, nint l);
    [DllImport("user32.dll")] public static extern bool EnumDisplayMonitors(nint dc, nint clip, MonitorProc p, nint l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool GetMonitorInfo(nint m, ref MONITORINFOEX i);
    [DllImport("user32.dll")] public static extern nint MonitorFromWindow(nint h, uint flags);
    [DllImport("user32.dll")] public static extern nint MonitorFromRect(ref RECT r, uint flags);
    [DllImport("user32.dll")] public static extern nint MonitorFromPoint(POINT p, uint flags);
    [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(nint m, int kind, out uint x, out uint y);
    [DllImport("user32.dll")] public static extern bool IsWindow(nint h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] public static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] public static extern nint GetWindow(nint h, uint what);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern nint GetWindowLongPtr(nint h, int i);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(nint h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(nint h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool GetWindowPlacement(nint h, ref WINDOWPLACEMENT p);
    [DllImport("user32.dll")] public static extern nint GetShellWindow();
    [DllImport("user32.dll")] public static extern bool GetWindowRect(nint h, out RECT r);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern ushort RegisterClassEx(ref WNDCLASSEX c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern nint CreateWindowEx(uint ex, string cls, string title, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint p);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint DefWindowProc(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool DestroyWindow(nint h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(nint h, int cmd);
    [DllImport("user32.dll")] public static extern bool ShowWindowAsync(nint h, int cmd);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int ht, uint flags);
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] public static extern bool PostMessage(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll")] public static extern bool PeekMessage(out MSG m, nint h, uint a, uint b, uint remove);
    [DllImport("user32.dll")] public static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint DispatchMessage(ref MSG m);
    [DllImport("user32.dll")] public static extern void PostQuitMessage(int code);
    [DllImport("user32.dll")] public static extern nuint SetTimer(nint h, nuint id, uint ms, nint p);
    [DllImport("user32.dll")] public static extern bool KillTimer(nint h, nuint id);
    [DllImport("user32.dll")] public static extern nint SetCapture(nint h);
    [DllImport("user32.dll")] public static extern bool ReleaseCapture();
    [DllImport("user32.dll")] public static extern bool TrackMouseEvent(ref TRACKMOUSEEVENT t);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern nint LoadCursor(nint inst, nint name);
    [DllImport("user32.dll")] public static extern nint SetCursor(nint c);
    [DllImport("user32.dll")] public static extern nint BeginPaint(nint h, out PAINTSTRUCT p);
    [DllImport("user32.dll")] public static extern bool EndPaint(nint h, ref PAINTSTRUCT p);
    [DllImport("user32.dll")] public static extern int FillRect(nint dc, ref RECT r, nint brush);
    [DllImport("user32.dll")] public static extern bool InvalidateRect(nint h, nint r, bool erase);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int DrawText(nint dc, string s, int n, ref RECT r, uint how);
    [DllImport("user32.dll")] public static extern nint GetDC(nint h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(nint h, nint dc);
    [DllImport("gdi32.dll")] public static extern nint CreateSolidBrush(uint bgr);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(nint o);
    [DllImport("gdi32.dll")] public static extern nint SelectObject(nint dc, nint o);
    [DllImport("gdi32.dll")] public static extern uint SetTextColor(nint dc, uint bgr);
    [DllImport("gdi32.dll")] public static extern int SetBkMode(nint dc, int mode);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] public static extern nint CreateFont(int h, int w, int e, int o, int weight, uint i, uint u, uint s, uint set, uint p, uint c, uint quality, uint pitch, string face);
    [DllImport("user32.dll")] public static extern bool IsZoomed(nint h);
    [DllImport("user32.dll")] public static extern int GetMessageTime();
    [DllImport("user32.dll")] public static extern nint GetAncestor(nint h, uint what);
    [DllImport("user32.dll")] public static extern bool SetWindowPlacement(nint h, ref WINDOWPLACEMENT p);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint FindWindowEx(nint parent, nint after, string? cls, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern uint RegisterWindowMessage(string s);
    [DllImport("user32.dll")] public static extern bool RegisterShellHookWindow(nint h);
    [DllImport("user32.dll")] public static extern bool DeregisterShellHookWindow(nint h);
    [DllImport("user32.dll")] public static extern bool ScreenToClient(nint h, ref POINT p);
    [DllImport("user32.dll")] public static extern int SetWindowRgn(nint h, nint region, bool draw);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool UpdateLayeredWindow(nint h, nint dst, ref POINT at, ref SIZE size, nint src, ref POINT from, uint key, ref BLEND b, uint how);
    [DllImport("gdi32.dll")] public static extern nint CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32.dll")] public static extern int CombineRgn(nint to, nint a, nint b, int how);
    [DllImport("gdi32.dll")] public static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] public static extern nint CreateDIBSection(nint dc, byte[] head, uint use, out nint bits, nint section, uint offset);
    [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int state);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetProp(nint h, string name, nint value);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern nint SetWindowLongPtr(nint h, int i, nint value);
    [DllImport("user32.dll")] public static extern bool SetLayeredWindowAttributes(nint h, uint key, byte alpha, uint how);
    [DllImport("user32.dll")] public static extern nint GetTopWindow(nint h);
    [DllImport("kernel32.dll")] public static extern nint GetModuleHandle(nint name);

    public const uint Popup = 0x80000000, ToolWindow = 0x80, NoActivate = 0x08000000, ClickThrough = 0x20, Layered = 0x80000, OnTop = 8, NoPicture = 0x00200000;
    /// <summary>Tells Windows that this window is no full-screen program, although it is as large as a screen (documented at ITaskbarList2). Otherwise Windows holds back its notifications, and we would take ourselves for a game.</summary>
    public static nint NoGame(nint h) { if (h != 0) SetProp(h, "NonRudeHWND", 1); return h; }
    /// <summary>The lowest window of those that are always on top: our bars, small videos, menus. 0 = there is none.</summary>
    public static nint LowestOnTop(nint but = 0) { nint last = 0; for (nint h = GetTopWindow(0); h != 0; h = GetWindow(h, 2)) { if (h == but) continue; if ((GetWindowLongPtr(h, -20) & OnTop) == 0) break; last = h; } return last; }
    public static void Flag(nint h, int what, bool on) { int v = on ? 1 : 0; DwmSetWindowAttribute(h, what, ref v, 4); }
    public static string Title(nint h) { var s = new StringBuilder(400); GetWindowText(h, s, 400); return s.ToString(); }
    public static string ClassOf(nint h) { var s = new StringBuilder(128); GetClassName(h, s, 128); return s.ToString(); }

    /// <summary>A window without a frame that fills its whole screen: a game, a video, a presentation. Nothing of ours moves it or anything below it.</summary>
    public static bool FillsScreen(nint h)
    {
        if (h == 0 || h == GetShellWindow() || (GetWindowLongPtr(h, -16) & 0x40000) != 0 && IsZoomed(h) || !GetWindowRect(h, out var r) || ClassOf(h) is "WorkerW" or "Progman") return false;
        var i = new MONITORINFOEX { Size = 104 }; return GetMonitorInfo(MonitorFromRect(ref r, 2), ref i) && r.Left <= i.Monitor.Left && r.Top <= i.Monitor.Top && r.Right >= i.Monitor.Right && r.Bottom >= i.Monitor.Bottom;
    }

    /// <summary>A window that only holds a picture with transparency. Nobody sees it itself (it is cloaked), but its picture can be used in the view, in any size. It is empty until Paint is called.</summary>
    public static nint PictureWindow(string cls, int w, int h) { nint win = CreateWindowEx(0x80000 | ToolWindow | NoActivate | ClickThrough, cls, "", Popup, 0, 0, w, h, 0, 0, GetModuleHandle(0), 0); if (win != 0) Flag(win, 13, true); return win; }
    public static nint Paint(nint win, int w, int h, Action<nint> paint)
    {
        if (win == 0) return 0; var head = new byte[40]; BitConverter.TryWriteBytes(head.AsSpan(0), 40); BitConverter.TryWriteBytes(head.AsSpan(4), w); BitConverter.TryWriteBytes(head.AsSpan(8), -h); head[12] = 1; head[14] = 32;
        nint dc = CreateCompatibleDC(0), map = CreateDIBSection(dc, head, 0, out nint bits, 0, 0), old = SelectObject(dc, map); if (map != 0) paint(bits);
        var at = new POINT(); var from = new POINT(); var size = new SIZE { W = w, H = h }; var blend = new BLEND { Alpha = 255, Format = 1 }; Log.Ok(UpdateLayeredWindow(win, 0, ref at, ref size, dc, ref from, 0, ref blend, 2), "View: picture with transparency");
        SelectObject(dc, old); DeleteObject(map); DeleteDC(dc); ShowWindow(win, 4); return win;
    }

    /// <summary>A game that has the graphics card for itself, or a presentation: the canvas must stay away. (Windows also says "busy", but that it says much too often.)</summary>
    public static bool FullScreenAppInFront() => SHQueryUserNotificationState(out int s) == 0 && s is 3 or 4;
}

/// <summary>How bright normal white is on an HDR screen. Needed because Windows draws minimized windows too bright there.</summary>
static class Hdr
{
    [StructLayout(LayoutKind.Sequential)] struct LUID { public uint L; public int H; }
    [StructLayout(LayoutKind.Sequential)] struct PATH { public LUID SA; public uint SId, SMode, SStatus; public LUID TA; public uint TId, TMode, Tech, Rot, Scale, Num, Den, Scan; public int Avail; public uint TStatus, Flags; }
    [StructLayout(LayoutKind.Sequential, Size = 64)] struct MODE { public uint Type; }
    [StructLayout(LayoutKind.Sequential)] struct INFO { public uint Type, Size; public LUID A; public uint Id, Value, X, Y; }
    [DllImport("user32.dll")] static extern int GetDisplayConfigBufferSizes(uint f, out uint p, out uint m);
    [DllImport("user32.dll")] static extern int QueryDisplayConfig(uint f, ref uint p, [Out] PATH[] ps, ref uint m, [Out] MODE[] ms, nint t);
    [DllImport("user32.dll")] static extern int DisplayConfigGetDeviceInfo(ref INFO i);

    /// <summary>
    /// Opacity (0 to 255) for the picture of a minimized window over black. On an HDR screen it corrects the brightness exactly for
    /// dark and middle colors (measured: 254271 instead of 204080, without correction 5396FF). It also shows: this one is minimized.
    /// </summary>
    public static byte MinimizedOpacity()
    {
        double nits = 0;
        try
        {
            if (GetDisplayConfigBufferSizes(2, out uint p, out uint m) != 0) return 115;
            var ps = new PATH[p]; var ms = new MODE[m]; if (QueryDisplayConfig(2, ref p, ps, ref m, ms, 0) != 0) return 115;
            for (int i = 0; i < p; i++)
            {
                var color = new INFO { Type = 9, Size = 32, A = ps[i].TA, Id = ps[i].TId }; if (DisplayConfigGetDeviceInfo(ref color) != 0 || (color.Value & 2) == 0) continue;
                var white = new INFO { Type = 11, Size = 24, A = ps[i].TA, Id = ps[i].TId }; if (DisplayConfigGetDeviceInfo(ref white) == 0) nits = Math.Max(nits, white.Value / 1000.0 * 80);
            }
        }
        catch (EntryPointNotFoundException oops) { Log.Quiet(oops); }
        return nits <= 80 ? (byte)115 : (byte)Math.Round(255 * Math.Pow(80 / nits, 1 / 2.2));
    }
}
