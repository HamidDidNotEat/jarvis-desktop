using System.Diagnostics;
using System.Runtime.InteropServices;
using JarvisDesktop.Canvas;

namespace JarvisDesktop.App;

/// <summary>The mouse for the test in the virtual machine: it moves and clicks for real, like the user.</summary>
static class Hand
{
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint Type, Free; public int X, Y, Data; public uint Flags, Time; public nint Extra; } [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] all, int size); [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y); [DllImport("user32.dll")] static extern nint WindowFromPoint(Native.POINT p); [DllImport("user32.dll")] static extern void keybd_event(byte key, byte scan, uint flags, nint extra);
    static void Do(uint flags, int data = 0) => SendInput(1, [new() { Flags = flags, Data = data }], Marshal.SizeOf<INPUT>());
    public static void Move(int x, int y) { SetCursorPos(x, y); Do(1); }
    public static string Under(Native.POINT p) => Native.ClassOf(WindowFromPoint(p)); public static nint At(int x, int y) => WindowFromPoint(new() { X = x, Y = y });
    public static async Task Click(int x, int y) { Move(x, y); await Task.Delay(80); Do(2); await Task.Delay(60); Do(4); await Task.Delay(500); }
    /// <summary>Win+Shift+S, like the user.</summary>
    public static void Snip() { foreach (byte k in new byte[] { 0x5B, 0x10, 0x53 }) keybd_event(k, 0, 0, 0); foreach (byte k in new byte[] { 0x53, 0x10, 0x5B }) keybd_event(k, 0, 2, 0); }
    public static void Type(char c) { byte k = (byte)char.ToUpperInvariant(c); keybd_event(k, 0, 0, 0); keybd_event(k, 0, 2, 0); }
    /// <summary>Windows lets a program bring a window to the front only after a key or a click: a short Alt is enough.</summary>
    public static void Front(nint h) { keybd_event(0x12, 0, 0, 0); Native.SetForegroundWindow(h); keybd_event(0x12, 0, 2, 0); }
    /// <summary>A place on a screen (the main one if nothing is said) where nothing but the desktop is, with some room around it. The one furthest to the right.</summary>
    public static Native.POINT? Empty(Native.RECT? screen = null)
    {
        var s = screen ?? new() { Right = Native.GetSystemMetrics(0), Bottom = Native.GetSystemMetrics(1) }; int h = s.Height; foreach (int y in new[] { h * 3 / 4, h / 2, h * 7 / 8, h / 4, h / 8 }.Select(y => s.Top + y)) for (int x = s.Right - 60; x > s.Left + 200; x -= 40) if (new[] { (0, 0), (-30, 0), (30, 0), (0, -30), (0, 30) }.All(d => Under(new() { X = x + d.Item1, Y = y + d.Item2 }) is "JarvisDesktop.Ground")) return new() { X = x, Y = y }; return null;
    }
    /// <summary>Presses, moves, stands still for a moment (so nothing glides on), lets go.</summary>
    public static async Task Drag(Native.POINT from, int dx, int dy, Action? middle = null)
    {
        Move(from.X, from.Y); await Task.Delay(150); Do(2); await Task.Delay(40); for (int i = 1; i <= 24; i++) { Move(from.X + dx * i / 24, from.Y + dy * i / 24); await Task.Delay(14); if (i == 14) middle?.Invoke(); } await Task.Delay(250); Do(4); await Task.Delay(1400);
    }
    public static async Task Wheel(Native.POINT at, int steps) { Move(at.X, at.Y); await Task.Delay(100); for (int i = 0; i < Math.Abs(steps); i++) { Do(0x800, Math.Sign(steps) * 120); await Task.Delay(70); } await Task.Delay(1300); }
    public static async Task Right(Native.POINT at) { Move(at.X, at.Y); await Task.Delay(100); Do(8); await Task.Delay(40); Do(0x10); await Task.Delay(1500); }
    public static async Task Escape() { keybd_event(0x1B, 0, 0, 0); keybd_event(0x1B, 0, 2, 0); await Task.Delay(500); }
}

/// <summary>A plain window for the test in the virtual machine: one color, one number.</summary>
static class CheckWindow
{
    static readonly uint[] Colors = [0x6B3E2E, 0x2E5B3E, 0x2E3E6B, 0x5B2E54]; static readonly Win32.WndProc Proc = (h, m, w, l) => { if (m == 2) Win32.PostQuitMessage(0); if (m == 0x201) Hear($"click {(short)(l & 0xFFFF)},{(short)(l >> 16 & 0xFFFF)}"); if (m == 0x100) Hear("key " + (char)w); return Win32.DefWindowProc(h, m, w, l); };
    static string _file = ""; static void Hear(string what) { try { File.AppendAllText(_file, what + "; "); } catch (IOException e) { Log.Quiet(e); } }
    /// <param name="file">Here it notes every click and key it gets.</param>
    public static int Run(int[] a, string file)
    {
        _file = file;
        var c = new Win32.WNDCLASSEX { Size = (uint)Marshal.SizeOf<Win32.WNDCLASSEX>(), Proc = Proc, Instance = Win32.GetModuleHandle(0), Name = "JarvisDesktop.CheckWindow", Background = Win32.CreateSolidBrush(Colors[a[0] % Colors.Length]) }; Win32.RegisterClassEx(ref c);
        nint h = Win32.CreateWindowEx(0, c.Name, "Test window " + a[0], 0x00CF0000, a[1], a[2], a[3], a[4], 0, 0, c.Instance, 0); Win32.ShowWindow(h, 1); Win32.SetForegroundWindow(h); while (Win32.GetMessage(out var m, 0, 0, 0) > 0) { Win32.TranslateMessage(ref m); Win32.DispatchMessage(ref m); } return 0;
    }
}
