using System.Diagnostics;
using System.Runtime.InteropServices;
using JarvisDesktop.Canvas;
using JarvisDesktop.Settings;
using Microsoft.Win32;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.App;

/// <summary>Lets the short second run of the program change Windows: one at a time, and always the newest wish last. Nobody waits for it.</summary>
sealed class Changer(Hub hub, Store store, string folder)
{
    (Order Order, Action<Answer?> Done)? _next; bool _busy, _closed; Task _job = Task.CompletedTask;
    public bool Busy => _busy || _next != null;
    public void Ask(Order order, Action<Answer?> done) { _next = (order, done); Go(); }
    void Go()
    {
        if (_closed || _busy || _next is not { } n) return; _next = null; _busy = true; _job = Task.Run(() =>
        {
            Answer? a = null; try { File.Delete(Path.Combine(folder, "answer.json")); store.Write("order.json", n.Order); using var p = Start(folder); if (p.WaitForExit(45000)) a = store.Read<Answer>("answer.json"); else { p.Kill(); Log.Write("Changing Windows took too long and was stopped"); } if (a == null) Log.Write("Changing Windows failed, code " + (p.HasExited ? p.ExitCode : -1)); } catch (Exception e) { Log.Error("Changing Windows failed", e); }
            hub.Post(_ => { _busy = false; n.Done(a); Go(); }, null);
        });
    }
    /// <summary>The app ends: nothing new begins, and what runs may finish.</summary>
    public void Close() { _closed = true; try { _job.Wait(46000); } catch (AggregateException oops) { Log.Quiet(oops); } }
    public static Process Start(string folder) => Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--change \"{folder}\"") { CreateNoWindow = true })!;
}

/// <summary>
/// Corners and title bar colors of all windows. Windows has no setting for them, but a function for each window. So every window gets them,
/// also those that open later (Windows tells us). Nothing is changed inside of other programs, and at the end each window gets its own back.
/// </summary>
sealed class WindowPaint(Func<uint, bool>? only = null) : IDisposable
{
    [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(nint h); [DllImport("user32.dll")] static extern bool DeregisterShellHookWindow(nint h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string s);
    const string Class = "JarvisDesktop.Paint"; const int Corner = 33, Caption = 35, Text = 36, Default = -1; static readonly uint Shell = RegisterWindowMessage("SHELLHOOK");
    WndProc? _proc; nint _hwnd; int _corner; int _caption = Default, _text = Default; readonly Dictionary<nint, int> _painted = [];

    /// <param name="corners">0 square, 4 slightly round, 8 as Windows does it.</param>
    /// <param name="title">Color of the title bars, 0xRRGGBB. Null: as Windows does it.</param>
    public void Wear(int corners, uint? title)
    {
        int corner = corners switch { 0 => 1, 4 => 3, _ => 0 }, caption = title is { } c ? (int)((c & 0xFF) << 16 | c & 0xFF00 | c >> 16) : Default, text = title == null ? Default : 0xF0F3F1; if ((corner, caption, text) == (_corner, _caption, _text)) return;
        (_corner, _caption, _text) = (corner, caption, text); if (corner == 0 && caption == Default) { Back(); return; }
        if (_proc == null) { _proc = Handle; var c2 = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = _proc, Instance = GetModuleHandle(0), Name = Class }; RegisterClassEx(ref c2); }   // once: Windows keeps calling the first one
        if (_hwnd == 0) { _hwnd = CreateWindowEx(ToolWindow, Class, "", Popup, 0, 0, 0, 0, 0, 0, GetModuleHandle(0), 0); RegisterShellHookWindow(_hwnd); }
        foreach (var w in WindowList.Read(only)) Paint(w.Handle);
    }
    void Paint(nint h)
    {
        GetWindowThreadProcessId(h, out uint pid); if (pid == Environment.ProcessId || !IsWindow(h) || only?.Invoke(pid) == false) return; if (!_painted.ContainsKey(h)) { if (DwmGetWindowAttribute(h, Corner, out int own, 4) != 0) own = 0; _painted[h] = own; }
        Set(h, Corner, _corner == 0 ? _painted[h] : _corner); Set(h, Caption, _caption); Set(h, Text, _text);
    }
    static void Set(nint h, int what, int value) => DwmSetWindowAttribute(h, what, ref value, 4);
    nint Handle(nint h, uint m, nint w, nint l)
    {
        if (m == Shell) { switch ((int)w & 0xFFFF) { case 1: Paint(l); break; case 4 or 0x8004: if (l != 0 && !_painted.ContainsKey(l) && WindowList.Read(only).Any(x => x.Handle == l)) Paint(l); break; case 2: _painted.Remove(l); break; } return 0; }
        return DefWindowProc(h, m, w, l);
    }
    void Back()
    {
        foreach (var (h, corner) in _painted) if (IsWindow(h)) { Set(h, Corner, corner); Set(h, Caption, Default); Set(h, Text, Default); } _painted.Clear();
        if (_hwnd != 0) { DeregisterShellHookWindow(_hwnd); DestroyWindow(_hwnd); _hwnd = 0; }
    }
    public void Dispose() { (_corner, _caption, _text) = (0, Default, Default); Back(); }
}

/// <summary>
/// What the app has to remember about Wallpaper Engine. Own = it belongs to the user's own desktop. Told = the last thing we told it, null = nobody knows
/// (the user was in its window). Id = the running program this is about: one that was started again, for example with the PC, has forgotten it. Ours = it only runs because of us.
/// </summary>
public sealed record EngineState(bool Own, string? Told, long Id = 0, bool Ours = false);

/// <summary>
/// Wallpaper Engine draws over the desktop picture of Windows. For a look with a picture of its own it stops (and frees its memory), for "still"
/// it only stands still. It is only started when the user has chosen "Animated". The commands play, pause and stop are its official ones.
/// Its window has no official command. "-showbrowse" is what its own launcher uses; when that does not work, Steam opens it.
/// </summary>
sealed class MovingWallpaper(Store store)
{
    const string App = "431960", OnSteam = "steam://rungameid/" + App, Shop = "https://store.steampowered.com/app/" + App + "/Wallpaper_Engine/";
    EngineState _state = store.Read<EngineState>("engine.json") ?? new(false, "play"); void Save(EngineState s) { if (s == _state) return; _state = s; store.Write("engine.json", s); }

    /// <summary>For tests: a folder that plays Wallpaper Engine. wallpaper64.exe = installed (never started), id.txt = it runs, starts.txt = it starts with Windows, now.jpg = what it shows.</summary>
    static string? Fake =>
#if DEBUG
        Environment.GetEnvironmentVariable("JARVIS_ENGINE");
#else
        null;
#endif
    public static string? Program { get { string? p = Fake is { } f ? Path.Combine(f, "wallpaper64.exe") : Installed; return File.Exists(p) ? p : null; } }
    static string? Installed { get { using var k = Registry.CurrentUser.OpenSubKey(@"Software\WallpaperEngine"); return k?.GetValue("installPath") as string; } }
    /// <summary>Steam has it, but it was never started: then only Steam knows where it is.</summary>
    static bool SteamHasIt { get { using var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam\Apps\" + App); return Fake == null && k?.GetValue("Installed") is int n && n != 0; } }
    public static bool There => Program != null || SteamHasIt;
    public static bool Runs => Id != 0;
    /// <summary>Which one runs. 0 = none.</summary>
    static long Id
    {
        get
        {
            if (Fake is { } f) return File.Exists(Path.Combine(f, "id.txt")) ? long.Parse(File.ReadAllText(Path.Combine(f, "id.txt"))) : 0; using var me = Process.GetCurrentProcess(); long id = 0;
            foreach (string n in new[] { "wallpaper64", "wallpaper32" }) foreach (var p in Process.GetProcessesByName(n)) using (p) if (id == 0) try { if (p.SessionId == me.SessionId) { id = p.Id; id ^= p.StartTime.Ticks; } } catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { Log.Quiet(e); }
            return id;
        }
    }
    static bool StartsWithWindows
    {
        get
        {
            if (Fake is { } f) return File.Exists(Path.Combine(f, "starts.txt")); using var service = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\Wallpaper Engine Service"); if (service?.GetValue("Start") is 2) return true;
            using var run = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"); return run?.GetValueNames().Any(n => (run.GetValue(n) as string)?.Contains("wallpaper_engine", StringComparison.OrdinalIgnoreCase) == true) == true;
        }
    }

    /// <summary>One that has just started always plays, whatever we have told the one before it.</summary>
    EngineState Now() { long id = Id; if (id != _state.Id) Save(_state with { Id = id, Told = "play", Ours = _state.Ours && _state.Id == 0 }); return _state; }    /// <summary>Its desktop can be seen now, as far as we know.</summary>
    public bool Shows { get { var s = Now(); return s.Id != 0 && s.Told != "stop"; } }
    public bool Own => _state.Own;
    /// <summary>We have stopped it, or it stands still because of us.</summary>
    public bool Touched => Now().Told is "stop" or "pause";
    /// <summary>Called while the user's own Windows is in use: does it belong to it? Not when it only runs because of us.</summary>
    public void Note() { var s = Now(); Save(s with { Own = Program != null && (StartsWithWindows || s.Id != 0 && !s.Ours) }); }
    /// <summary>The user goes into its window and may change anything there. So the next look says again what it wants.</summary>
    /// <param name="ran">It was running before.</param>
    public void Opened(bool ran) { var s = Now(); Save(s with { Told = null, Ours = s.Ours || !ran }); }

    /// <param name="start">The look needs it: start it when it does not run.</param>
    /// <returns>False: it does not run (yet).</returns>
    public bool Tell(string what, bool start = false)
    {
        if (Program is not { } program) return true; var s = Now(); if (s.Id == 0) { if (start && Run(program, "-silent")) Save(s with { Ours = true }); return what == "play"; }          // it always begins with playing. Anything else is said when it is there
        if (what == s.Told) return true; if (Run(program, "-control " + what)) Save(s with { Told = what }); return true;
    }    static bool Run(string program, string arguments)
    {
#if DEBUG
        if (Environment.GetEnvironmentVariable("JARVIS_PRETEND") != null) { Log.Write("Would run " + Path.GetFileName(program) + " " + arguments); return true; }
#endif
        try { Process.Start(new ProcessStartInfo(program, arguments) { CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(program)! })?.Dispose(); Log.Write("Wallpaper Engine: " + arguments); return true; } catch (System.ComponentModel.Win32Exception e) { Log.Error("Wallpaper Engine did not start", e); return false; }
    }

    /// <summary>Opens its window, where the user chooses. Not installed: its page on Steam, in the browser. Returns which of the two.</summary>
    public static string Open()
    {
        Win32.AllowSetForegroundWindow(uint.MaxValue);
        if (Program is { } program) { string launcher = Path.Combine(Path.GetDirectoryName(program)!, "launcher.exe"); if (Run(!Runs && File.Exists(launcher) ? launcher : program, "-showbrowse")) return "engineOpen"; }
        return BySteam() ? "engineOpen" : Web(Shop) ? "enginePage" : "engineFail";
    }
    /// <summary>The way the Start menu opens it.</summary>
    public static bool BySteam() => There && Web(OnSteam);
    static bool Web(string address)
    {
#if DEBUG
        if (Environment.GetEnvironmentVariable("JARVIS_PRETEND") != null) { Log.Write("Would open " + address); return true; }
#endif
        try { Process.Start(new ProcessStartInfo(address) { UseShellExecute = true })?.Dispose(); return true; } catch (Exception e) when (e is System.ComponentModel.Win32Exception or FileNotFoundException) { Log.Write("Could not open " + address + ": " + e.Message); return false; }
    }
}
/// <summary>Starting with Windows: one line in the list of the signed-in user, the same that Task Manager shows under "Startup apps".</summary>
static class Autostart
{
    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "Jarvis Desktop";
    static string Line => $"\"{Environment.ProcessPath}\" --background";
    /// <summary>When another copy of the app was set to start with Windows (the version before, in its own folder), this one takes its place. Nothing is switched on that was off.</summary>
    public static bool Follow() { using var k = Registry.CurrentUser.OpenSubKey(Run, true); if (k?.GetValue(Name) is not string old || old.Equals(Line, StringComparison.OrdinalIgnoreCase)) return false; k.SetValue(Name, Line); return true; }
    /// <summary>Task Manager does not delete the line when the user switches an app off there. It writes an odd number next to it.</summary>
    const string Allowed = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    public static bool On
    {
        get { using var off = Registry.CurrentUser.OpenSubKey(Allowed); if (off?.GetValue(Name) is byte[] { Length: > 0 } b && (b[0] & 1) == 1) return false; using var k = Registry.CurrentUser.OpenSubKey(Run); return k?.GetValue(Name) is string s && s.Equals(Line, StringComparison.OrdinalIgnoreCase); }
        set { using var k = Registry.CurrentUser.CreateSubKey(Run); if (value) k.SetValue(Name, Line); else k.DeleteValue(Name, false); using var off = Registry.CurrentUser.OpenSubKey(Allowed, true); off?.DeleteValue(Name, false); }
    }
}

/// <summary>Hotkeys that the user can change. Written like "Ctrl+Alt+J".</summary>
static class HotKeys
{
    static readonly Dictionary<string, uint> Mods = new(StringComparer.OrdinalIgnoreCase) { ["Alt"] = 1, ["Ctrl"] = 2, ["Shift"] = 4, ["Win"] = 8 };
    static readonly Dictionary<string, uint> Named = new(StringComparer.OrdinalIgnoreCase) { ["Space"] = 0x20, ["Tab"] = 9, ["Enter"] = 0x0D, ["Esc"] = 0x1B, ["Left"] = 0x25, ["Up"] = 0x26, ["Right"] = 0x27, ["Down"] = 0x28, ["Home"] = 0x24, ["End"] = 0x23, ["PageUp"] = 0x21, ["PageDown"] = 0x22, ["Insert"] = 0x2D, ["Delete"] = 0x2E, ["PrintScreen"] = 0x2C, ["Backspace"] = 8 };
    /// <summary>Null when it is no good hotkey: it needs Ctrl, Alt or Win, and one key.</summary>
    public static (uint Mods, uint Key)? Read(string text, bool arrows = false)
    {
        uint mods = 0, key = 0; foreach (string part in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (Mods.TryGetValue(part, out uint m)) { mods |= m; continue; } if (key != 0) return null;
            key = part.Length == 1 && char.IsAsciiLetterOrDigit(part[0]) ? char.ToUpperInvariant(part[0]) : Named.TryGetValue(part, out uint n) ? n : part.Length is 2 or 3 && char.ToUpperInvariant(part[0]) == 'F' && uint.TryParse(part[1..], out uint f) && f is >= 1 and <= 24 ? 0x6F + f : 0; if (key == 0) return null;
        }
        return (mods & 11) == 0 || (key == 0) != arrows ? null : (mods, key);
    }
}
