using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using static JarvisDesktop.App.Win32;

namespace JarvisDesktop.App;

/// <summary>
/// The invisible window at the center of a process. Everything arrives here: hotkeys, tray clicks, timers, texts from the other
/// process, a restart of Explorer. Without messages the program sleeps and uses no processor time.
/// The app has two processes: the background part (always there, about 4 MB) and the window (only while it is open).
/// </summary>
sealed class Hub : SynchronizationContext, IDisposable
{
    public const string Background = "JarvisDesktop.Hub", Window = "JarvisDesktop.WindowHub";
    const uint Run = 0x8001, TrayMessage = 0x8002;
    readonly WndProc _proc; readonly ConcurrentQueue<(SendOrPostCallback, object?)> _work = new(); readonly uint _explorerIsBack = RegisterWindowMessage("TaskbarCreated"); readonly int _thread = Environment.CurrentManagedThreadId;
    public readonly nint Hwnd;
    public Action<int>? OnHotkey; public Action<uint>? OnTimer; public Action<string>? OnText; public Action<uint>? OnTray; public Action? OnExplorerBack, OnSessionEnd;

    readonly string _name; static string _job = "", _last = ""; static long _lastAt; static bool _menu; [DllImport("wtsapi32.dll", SetLastError = true)] static extern bool WTSRegisterSessionNotification(nint h, uint flags); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(nint h, [Out] char[] name, int length);

    public Hub(string name)
    {
        _proc = Handle; _name = name;
        var c = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = _proc, Instance = GetModuleHandle(0), Name = name }; RegisterClassEx(ref c);
        Hwnd = CreateWindowEx(0, name, "Jarvis Desktop", 0, 0, 0, 0, 0, 0, 0, c.Instance, 0);
        if (Hwnd == 0) throw new InvalidOperationException("The app could not create its window"); if (name == Background) Log.Ok(WTSRegisterSessionNotification(Hwnd, 0), "Notes about lock and remote sessions");
    }

    /// <summary>Gives a text to the other process. False when it does not run. Windows lets only programs with the same or more rights do this.</summary>
    public static bool Tell(string name, string text)
    {
        var h = FindWindow(name, null); if (h == 0) return false;
        GetWindowThreadProcessId(h, out uint pid); AllowSetForegroundWindow(pid);   // so that it may bring a window to the front
        var copy = Marshal.StringToHGlobalUni(text);
        try { var d = new COPYDATA { Kind = 1, Bytes = text.Length * 2, Data = copy }; bool taken = SendMessageTimeout(h, 0x4A, 0, ref d, 2, 3000, out _) != 0; if (!taken) Log.Warn($"{name} (process {pid}) has not taken a message within 3 seconds: {(text.Length > 200 ? text[..200] : text)}"); return taken; } finally { Marshal.FreeHGlobal(copy); }
    }

    public static bool IsThere(string name) => FindWindow(name, null) != 0;

    nint Handle(nint h, uint m, nint w, nint l)
    {
        try
        {
            if (m == _explorerIsBack) { Log.Warn("Explorer has started again: tray icon and strip are made again"); OnExplorerBack?.Invoke(); return 0; } if (_name == Background) Around(m, w, l);
            switch (m)
            {
                case Run: while (_work.TryDequeue(out var job)) { _job = job.Item1.Method.Name; job.Item1(job.Item2); } return 0;
                case TrayMessage: OnTray?.Invoke((uint)l & 0xFFFF); return 0;
                case 0x312: OnHotkey?.Invoke((int)w); return 0;
                case 0x113: OnTimer?.Invoke((uint)w); return 0;
                case 0x4A: var d = Marshal.PtrToStructure<COPYDATA>(l); if (d.Kind == 1 && d.Bytes is > 0 and < 2_000_000) { string text = Marshal.PtrToStringUni(d.Data, d.Bytes / 2); Post(_ => OnText?.Invoke(text), null); return 1; } return 0;
                case 0x11: Log.Write("Windows asks whether it may end"); return 1;                                                     // Windows asks before shutting down: yes
                case 0x16: if (w != 0) { Log.Write("Windows ends"); OnSessionEnd?.Invoke(); } return 0;
            }
        }
        catch (Exception e) { Log.Error($"Error while handling message 0x{m:x} (w {w}) {_job}", e); }
        return DefWindowProc(h, m, w, l);
    }

    public override void Post(SendOrPostCallback d, object? state) { _work.Enqueue((d, state)); PostMessage(Hwnd, Run, 0, 0); }
    public override void Send(SendOrPostCallback d, object? state) { if (Environment.CurrentManagedThreadId == _thread) d(state); else throw new NotSupportedException(); }
    public override SynchronizationContext CreateCopy() => this;

    /// <summary>Counts the flights of the view. They last as long as one message, and that is right.</summary>
    public static Func<long> Flights = () => 0;
    public static void Loop()
    {
        while (GetMessage(out var m, 0, 0, 0) > 0)
        {
            TranslateMessage(ref m); (_job, _menu) = ("", false); long flights = Flights(), start = Stopwatch.GetTimestamp(); DispatchMessage(ref m); double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds; if (ms < 150 || _menu || Flights() != flights) continue;
            var name = new char[80]; int n = GetClassNameW(m.Hwnd, name, 80); Log.Warn($"Slow: {ms:0} ms for message 0x{m.Message:x} (w {m.W}) in window {new string(name, 0, n)} {_job}");           // the whole process stood still for so long
        }
    }

    /// <summary>What happens around the app and often explains why something looks wrong: other screens, a lock, a remote session, sleep.</summary>
    static void Around(uint m, nint w, nint l)
    {
        string? what = m switch
        {
            0x7E => "Screens have changed, now " + string.Join(" and ", Bars.Bars.Areas()), 0x1A => $"Windows setting changed: {(l == 0 ? "" : Marshal.PtrToStringUni(l))} {w}", 0x31A => "Windows theme changed", 0x320 => $"Window color changed: {(uint)w:x8}",
            0x218 => (int)w switch { 4 => "The PC goes to sleep", 7 or 18 => "The PC is awake again", 10 => "Power source or battery changed", _ => null },
            0x2B1 => "Session: " + (int)w switch { 1 => "connected to the screen", 2 => "disconnected from the screen", 3 => "remote connected", 4 => "remote disconnected", 7 => "locked", 8 => "unlocked", var other => "event " + other }, _ => null
        };
        if (what == null || what == _last && Environment.TickCount64 - _lastAt < 1000) return; (_last, _lastAt) = (what, Environment.TickCount64); Log.Write(what);
    }
    public void Dispose() => DestroyWindow(Hwnd);

    /// <summary>The icon next to the clock, with its menu.</summary>
    public sealed class Tray(Hub hub, string tip) : IDisposable
    {
        NOTIFYICONDATA Data() => new() { Size = (uint)Marshal.SizeOf<NOTIFYICONDATA>(), Hwnd = hub.Hwnd, Id = 1, Flags = 1 | 2 | 4 | 0x80, Callback = TrayMessage, Icon = LoadImage(GetModuleHandle(0), 32512, 1, 0, 0, 0x8040), Tip = tip, Info = "", InfoTitle = "", Version = 4 };
        public void Show() { var d = Data(); if (Log.Ok(Shell_NotifyIcon(0, ref d), "The icon at the clock")) Shell_NotifyIcon(4, ref d); }
        /// <summary>Shows the menu at the pointer and returns the number of the chosen line, or 0. id 0 = a line that only informs.</summary>
        public int Menu(params (int Id, string? Text)[] lines)
        {
            var menu = CreatePopupMenu();
            foreach (var (id, text) in lines) AppendMenu(menu, text == null ? 0x800u : id == 0 ? 0x3u : 0u, (nuint)id, text);
            SetMenuDefaultItem(menu, 0, 1); GetCursorPos(out var p); SetForegroundWindow(hub.Hwnd);   // needed so that a click elsewhere closes the menu
            _menu = true; int chosen = TrackPopupMenuEx(menu, 0x100 | 0x80 | 0x2, p.X, p.Y, hub.Hwnd, 0); PostMessage(hub.Hwnd, 0, 0, 0); DestroyMenu(menu); return chosen;
        }
        /// <summary>A short note next to the clock.</summary>
        public void Say(string title, string text) { var d = Data(); d.Flags |= 0x10; d.InfoTitle = title; d.Info = text; Log.Ok(Shell_NotifyIcon(1, ref d), "The note at the clock"); }
        public void Dispose() { var d = Data(); Shell_NotifyIcon(2, ref d); }
    }
}
