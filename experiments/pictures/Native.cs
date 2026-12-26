using System.Runtime.InteropServices;
using System.Text;

namespace JarvisDesktop.Experiments.Pictures;

/// <summary>The Windows calls this experiment needs. Names and numbers come from winuser.h and dwmapi.h.</summary>
static class Native
{
    public delegate nint WndProc(nint hwnd, uint msg, nint wParam, nint lParam);
    public delegate bool EnumProc(nint hwnd, nint lParam);

    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; public int Width => Right - Left; public int Height => Bottom - Top; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int Cx, Cy; }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public nint Hwnd; public uint Message; public nint WParam, LParam; public uint Time; public POINT Pt; }
    [StructLayout(LayoutKind.Sequential)] public struct PAINTSTRUCT { public nint Hdc; public int Erase; public RECT Paint; public int Restore, IncUpdate; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] Reserved; }
    [StructLayout(LayoutKind.Sequential)] public struct LASTINPUTINFO { public uint Size, Time; }
    [StructLayout(LayoutKind.Sequential)] public struct BITMAPINFOHEADER { public uint Size; public int Width, Height; public ushort Planes, BitCount; public uint Compression, SizeImage; public int Xppm, Yppm; public uint ClrUsed, ClrImportant; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WNDCLASSEX
    {
        public uint Size, Style; public WndProc Proc; public int ClsExtra, WndExtra; public nint Instance, Icon, Cursor, Background;
        public string? MenuName; public string ClassName; public nint IconSm;
    }

    // dwmapi.h packs its structures to 1 byte. With the wrong packing, "visible" is read as 0 and nothing shows.
    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct ThumbnailProperties { public uint Flags; public RECT Destination, Source; public byte Opacity; public int Visible, ClientAreaOnly; }
    public const uint TnpDestination = 1, TnpSource = 2, TnpOpacity = 4, TnpVisible = 8, TnpClientOnly = 16;

    [DllImport("dwmapi.dll")] public static extern int DwmRegisterThumbnail(nint destination, nint source, out nint thumb);
    [DllImport("dwmapi.dll")] public static extern int DwmUnregisterThumbnail(nint thumb);
    [DllImport("dwmapi.dll")] public static extern int DwmUpdateThumbnailProperties(nint thumb, ref ThumbnailProperties props);
    [DllImport("dwmapi.dll")] public static extern int DwmQueryThumbnailSourceSize(nint thumb, out SIZE size);
    [DllImport("dwmapi.dll")] public static extern int DwmFlush();
    [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(nint hwnd, int attribute, out int value, int size);
    public const int DwmwaCloak = 13, DwmwaCloaked = 14;

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern ushort RegisterClassEx(ref WNDCLASSEX c);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] public static extern nint CreateWindowEx(uint ex, string cls, string title, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint param);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint DefWindowProc(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll")] public static extern bool DestroyWindow(nint h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(nint h, int cmd);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int ht, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(nint h, out RECT r);
    [DllImport("user32.dll")] public static extern bool GetClientRect(nint h, out RECT r);
    [DllImport("user32.dll")] public static extern bool InvalidateRect(nint h, nint r, bool erase);
    [DllImport("user32.dll")] public static extern nint BeginPaint(nint h, out PAINTSTRUCT ps);
    [DllImport("user32.dll")] public static extern bool EndPaint(nint h, ref PAINTSTRUCT ps);
    [DllImport("user32.dll")] public static extern int FillRect(nint dc, ref RECT r, nint brush);
    [DllImport("user32.dll")] public static extern nuint SetTimer(nint h, nuint id, uint ms, nint proc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern bool SetWindowText(nint h, string s);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(nint h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(nint h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, nint l);
    [DllImport("user32.dll")] public static extern bool IsWindow(nint h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] public static extern bool IsIconic(nint h);
    [DllImport("user32.dll")] public static extern nint GetWindow(nint h, uint cmd);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern nint GetWindowLongPtr(nint h, int i);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] public static extern bool PostMessage(nint h, uint m, nint w, nint l);
    [DllImport("user32.dll")] public static extern bool PeekMessage(out MSG m, nint h, uint a, uint b, uint remove);
    [DllImport("user32.dll")] public static extern int GetMessage(out MSG m, nint h, uint a, uint b);
    [DllImport("user32.dll")] public static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern nint DispatchMessage(ref MSG m);
    [DllImport("user32.dll")] public static extern void PostQuitMessage(int code);
    [DllImport("user32.dll")] public static extern bool GetLastInputInfo(ref LASTINPUTINFO l);
    [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(nint v);
    [DllImport("user32.dll")] public static extern nint GetDC(nint h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(nint h, nint dc);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
    [DllImport("shell32.dll")] public static extern int SHQueryUserNotificationState(out int state);

    [DllImport("gdi32.dll")] public static extern nint CreateSolidBrush(uint bgr);
    [DllImport("gdi32.dll")] public static extern bool DeleteObject(nint o);
    [DllImport("gdi32.dll")] public static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] public static extern bool DeleteDC(nint dc);
    [DllImport("gdi32.dll")] public static extern nint SelectObject(nint dc, nint o);
    [DllImport("gdi32.dll")] public static extern nint CreateDIBSection(nint dc, ref BITMAPINFOHEADER h, uint usage, out nint bits, nint section, uint offset);
    [DllImport("gdi32.dll")] public static extern bool BitBlt(nint dst, int x, int y, int w, int h, nint src, int sx, int sy, uint rop);

    [DllImport("kernel32.dll")] public static extern nint GetModuleHandle(nint name);
    [DllImport("kernel32.dll", SetLastError = true)] public static extern nint OpenProcess(uint access, bool inherit, uint pid);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(nint h);
    [DllImport("advapi32.dll", SetLastError = true)] public static extern bool OpenProcessToken(nint process, uint access, out nint token);
    [DllImport("advapi32.dll", SetLastError = true)] public static extern bool GetTokenInformation(nint token, int cls, out int info, int len, out int need);

    [ComImport, Guid("a5cd92ff-29be-454c-8d04-d82879fb3f1b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IVirtualDesktopManager
    {
        [PreserveSig] int IsWindowOnCurrentVirtualDesktop(nint hwnd, out int onCurrent);
        [PreserveSig] int GetWindowDesktopId(nint hwnd, out Guid id);
        [PreserveSig] int MoveWindowToDesktop(nint hwnd, ref Guid id);
    }
    public static IVirtualDesktopManager DesktopManager() =>
        (IVirtualDesktopManager)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("aa509086-5ca9-4c25-8f95-589d3c07b48a"))!)!;

    public const uint WmDestroy = 2, WmPaint = 15, WmClose = 16, WmTimer = 0x113, WmMouseActivate = 0x21, WmApp = 0x8000;
    public const uint WsOverlappedWindow = 0x00CF0000, WsPopup = 0x80000000, WsVisible = 0x10000000;
    public const uint ExTopmost = 8, ExTransparent = 0x20, ExToolWindow = 0x80, ExLayered = 0x80000, ExNoActivate = 0x08000000;
    public const int SwHide = 0, SwShowNoActivate = 4, SwShowMinNoActive = 7, SwShowNa = 8;
    public const uint SwpNoSize = 1, SwpNoMove = 2, SwpNoZOrder = 4, SwpNoActivate = 0x10, SwpShowWindow = 0x40;
    public static readonly nint HwndTopmost = -1, HwndNoTopmost = -2;

    public static string Title(nint h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
    public static string ClassOf(nint h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }

    /// <summary>Milliseconds since the person last used the mouse or keyboard.</summary>
    public static uint IdleMs()
    {
        var l = new LASTINPUTINFO { Size = 8 };
        GetLastInputInfo(ref l);
        return unchecked((uint)Environment.TickCount - l.Time);
    }

    public static void Pump()
    {
        while (PeekMessage(out var m, 0, 0, 0, 1)) { TranslateMessage(ref m); DispatchMessage(ref m); }
    }
}
