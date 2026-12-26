using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using static JarvisDesktop.App.Win32;

namespace JarvisDesktop.App;

/// <summary>
/// The invisible window at the center of the app. Everything arrives here: hotkeys, tray clicks, timers, a second start of the
/// program, a restart of Explorer. Without messages the program sleeps and uses no processor time.
/// </summary>
sealed class Hub : SynchronizationContext, IDisposable
{
    const string Class = "JarvisDesktop.Hub";
    const uint Run = 0x8001, TrayMessage = 0x8002;
    readonly WndProc _proc; readonly ConcurrentQueue<(SendOrPostCallback, object?)> _work = new(); readonly uint _explorerIsBack = RegisterWindowMessage("TaskbarCreated"); readonly int _thread = Environment.CurrentManagedThreadId;
    public readonly nint Hwnd;
    public Action<int>? OnHotkey; public Action<uint>? OnTimer; public Action<string>? OnCommand; public Action<uint>? OnTray; public Action? OnExplorerBack, OnSessionEnd;

    public Hub()
    {
        _proc = Handle;
        var c = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = _proc, Instance = GetModuleHandle(0), Name = Class }; RegisterClassEx(ref c);
        Hwnd = CreateWindowEx(0, Class, "Jarvis Desktop", 0, 0, 0, 0, 0, 0, 0, c.Instance, 0);
        if (Hwnd == 0) throw new InvalidOperationException("The app could not create its window");
    }

    /// <summary>Gives a command to the program that already runs. False when there is none.</summary>
    public static bool SendToRunning(string command)
    {
        var h = FindWindow(Class, null); if (h == 0) return false;
        GetWindowThreadProcessId(h, out uint pid); AllowSetForegroundWindow(pid);   // so that it may bring its window to the front
        var text = Marshal.StringToHGlobalUni(command);
        try { var d = new COPYDATA { Kind = 1, Bytes = command.Length * 2, Data = text }; return SendMessageTimeout(h, 0x4A, 0, ref d, 2, 3000, out _) != 0; } finally { Marshal.FreeHGlobal(text); }
    }

    nint Handle(nint h, uint m, nint w, nint l)
    {
        try
        {
            if (m == _explorerIsBack) { OnExplorerBack?.Invoke(); return 0; }
            switch (m)
            {
                case Run: while (_work.TryDequeue(out var job)) job.Item1(job.Item2); return 0;
                case TrayMessage: OnTray?.Invoke((uint)l & 0xFFFF); return 0;
                case 0x312: OnHotkey?.Invoke((int)w); return 0;
                case 0x113: OnTimer?.Invoke((uint)w); return 0;
                case 0x4A: var d = Marshal.PtrToStructure<COPYDATA>(l); if (d.Kind == 1 && d.Bytes is > 0 and < 200) { string text = Marshal.PtrToStringUni(d.Data, d.Bytes / 2); Post(_ => OnCommand?.Invoke(text), null); return 1; } return 0;
                case 0x11: return 1;                                                     // Windows asks before shutting down: yes
                case 0x16: if (w != 0) OnSessionEnd?.Invoke(); return 0;
            }
        }
        catch (Exception e) { Log.Write("Error: " + e); }
        return DefWindowProc(h, m, w, l);
    }

    public override void Post(SendOrPostCallback d, object? state) { _work.Enqueue((d, state)); PostMessage(Hwnd, Run, 0, 0); }
    public override void Send(SendOrPostCallback d, object? state) { if (Environment.CurrentManagedThreadId == _thread) d(state); else throw new NotSupportedException(); }
    public override SynchronizationContext CreateCopy() => this;

    public static void Loop() { while (GetMessage(out var m, 0, 0, 0) > 0) { TranslateMessage(ref m); DispatchMessage(ref m); } }
    public void Dispose() => DestroyWindow(Hwnd);

    /// <summary>The icon next to the clock, with its menu.</summary>
    public sealed class Tray(Hub hub, string tip) : IDisposable
    {
        NOTIFYICONDATA Data() => new() { Size = (uint)Marshal.SizeOf<NOTIFYICONDATA>(), Hwnd = hub.Hwnd, Id = 1, Flags = 1 | 2 | 4 | 0x80, Callback = TrayMessage, Icon = LoadImage(GetModuleHandle(0), 32512, 1, 0, 0, 0x8040), Tip = tip, Info = "", InfoTitle = "", Version = 4 };
        public void Show() { var d = Data(); if (Shell_NotifyIcon(0, ref d)) Shell_NotifyIcon(4, ref d); }
        /// <summary>Shows the menu at the pointer and returns the number of the chosen line, or 0. id 0 = a line that only informs.</summary>
        public int Menu(params (int Id, string? Text)[] lines)
        {
            var menu = CreatePopupMenu();
            foreach (var (id, text) in lines) AppendMenu(menu, text == null ? 0x800u : id == 0 ? 0x3u : 0u, (nuint)id, text);
            SetMenuDefaultItem(menu, 0, 1); GetCursorPos(out var p); SetForegroundWindow(hub.Hwnd);   // needed so that a click elsewhere closes the menu
            int chosen = TrackPopupMenuEx(menu, 0x100 | 0x80 | 0x2, p.X, p.Y, hub.Hwnd, 0); PostMessage(hub.Hwnd, 0, 0, 0); DestroyMenu(menu); return chosen;
        }
        public void Dispose() { var d = Data(); Shell_NotifyIcon(2, ref d); }
    }
}
