using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using JarvisDesktop.Metering;
using JarvisDesktop.Settings;

namespace JarvisDesktop.App;

/// <summary>
/// The window process: shows the page, carries messages between the page and the background part, and measures when asked.
/// It decides nothing about Windows. When the window is closed, the process ends and all its memory is free again.
/// </summary>
sealed class WindowPart(Hub hub, string ui, string data, int port, string same, string page)
{
    const uint MeasureTimer = 1; const int Steps = 40;   // 40 x 250 ms = 10 seconds
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    readonly WindowHost _window = new(ui, data); Meter? _meter; int _step;

    public void Run()
    {
        Log.Write($"Window: Jarvis Desktop {JarvisApp.Version}, process {Environment.ProcessId}, command {Environment.CommandLine}"); StartBackground();
        _window.OnMessage = FromPage; _window.OnClosed = () => { _meter?.Dispose(); Win32.PostQuitMessage(0); };
#if DEBUG
        _window.TestPort = port;
#else
        _ = port;
#endif
        hub.OnText = text => { switch (text) { case "show": _window.Open(); break; case var to when to.StartsWith("show ", StringComparison.Ordinal): _window.Open(); Say("page:" + to[5..]); break; case "close": if (Environment.TickCount64 - _took < 4000) break; _window.Close(); break; default: FromBackground(text); break; } };
        hub.OnTimer = _ => Measure();
        _window.Page = page; _window.Open(); Hub.Loop();
    }

    void StartBackground()
    {
        if (Win32.FindWindow(Hub.Background, null) is not 0 and var running && !TakeOver(running)) return;
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--background " + same))?.Dispose();
        long start = Environment.TickCount64; for (int i = 0; i < 60 && Win32.FindWindow(Hub.Background, null) == 0; i++) Thread.Sleep(50); if (Win32.FindWindow(Hub.Background, null) == 0) Log.Error("The background part has not started within 3 seconds"); else Log.Write($"Background part started in {Environment.TickCount64 - start} ms");
    }

    /// <summary>When the other copy ended. Its last word is "close", and that is not meant for this window.</summary>
    long _took = -10000;
    /// <summary>Another copy of the app runs, for example the version before, in its own folder. Its background part ends, and the one of this copy takes its place. False: it is ours.</summary>
    bool TakeOver(nint running)
    {
        try
        {
            Win32.GetWindowThreadProcessId(running, out uint pid); using var old = Process.GetProcessById((int)pid); string? exe = old.MainModule?.FileName; if (exe == null || exe.Equals(Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)) return false;
            Log.Write($"Another copy of the app is running ({old.MainModule!.FileVersionInfo.ProductVersion?.Split('+')[0]}): it ends, this one takes over"); Hub.Tell(Hub.Background, "quit"); if (!old.WaitForExit(20000)) { Log.Warn("The other copy has not ended"); return false; } _took = Environment.TickCount64; return true;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or ArgumentException) { Log.Quiet(e); return false; }
    }

    /// <summary>The state goes to the page. While the question "Keep this look?" is open, the window is only as big as the question, so that the new desktop can be seen.</summary>
    void FromBackground(string text)
    {
        _window.Send(text);
        using var m = JsonDocument.Parse(text); string? why = m.RootElement.GetProperty("why").GetString(); if (why != "tick") Log.Write($"Answer to the page: {why}, {text.Length} characters"); if (m.RootElement.GetProperty("state").TryGetProperty("keepLeft", out var left)) _window.Small(left.GetInt32() > 0);
    }

    void FromPage(string text)
    {
        try
        {
            using var m = JsonDocument.Parse(text); var r = m.RootElement; string? cmd = r.GetProperty("cmd").GetString(); if (cmd is not ("log" or "ready" or "engineLook")) Log.Write("Page asks: " + (text.Length > 300 ? text[..300] + "..." : text));
            switch (cmd)
            {
                case "log": string note = "Page: " + r.GetProperty("text").GetString(); switch (r.GetProperty("level").GetString()) { case "X": Log.Error(note); break; case "!": Log.Warn(note); break; default: Log.Write(note); break; } break;
                case "window": _window.Do(r.GetProperty("action").GetString()); break;
                case "measure": Begin(); break;
                case "pick": Pick(); break;
                case "engine": OpenEngine(); break;
                case "restorePoint": RestorePoint(); break;
                case "folder": Process.Start(new ProcessStartInfo(AppContext.BaseDirectory) { UseShellExecute = true })?.Dispose(); break;
                default: if (!Hub.Tell(Hub.Background, text)) { StartBackground(); if (!Hub.Tell(Hub.Background, text)) { Log.Write("The background part does not answer"); _window.Send("{\"why\":\"refused\",\"state\":{}}"); } } break;
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { Log.Error("Refused a message of the page", e); }
    }

    // ---- a picture of the user. The page only asks for the dialog of Windows, it never names a file itself
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Dialog { public int Size; public nint Owner, Instance; public string Filter; public nint Custom; public int CustomLength, Index; public nint File; public int FileLength; public nint Title2; public int Title2Length; public string? Folder, Title; public int Flags; public short Offset, Extension; public string? Default; public nint Data, Hook; public string? Template; public nint Reserved; public int Reserved2, FlagsEx; }
    [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)] static extern bool GetOpenFileNameW(ref Dialog d);
    void Pick()
    {
        const int Length = 2000; nint buffer = Marshal.AllocHGlobal(Length * 2); Marshal.WriteInt16(buffer, 0);
        try
        {
            var d = new Dialog { Size = Marshal.SizeOf<Dialog>(), Owner = _window.Hwnd, Filter = "Pictures\0*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff\0\0", Index = 1, File = buffer, FileLength = Length, Title = "Choose a picture for your desktop", Folder = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), Flags = 0x1000 | 0x800 | 0x4 | 0x8 | 0x80000 };
            if (!GetOpenFileNameW(ref d)) { Say("picked"); return; } Add(Marshal.PtrToStringUni(buffer)!);
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }
    void Add(string file)
    {
        Say("picking"); string done = Path.Combine(data, "added.json"); File.Delete(done);
        Side(() => { using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { CreateNoWindow = true, ArgumentList = { "--picture", data, file } })!; p.WaitForExit(60000); return p.HasExited ? p.ExitCode : 9; }, code => { if (code == 0 && new Store(data).Read<string>("added.json") is { } id) Hub.Tell(Hub.Background, JsonSerializer.Serialize(new { cmd = "added", id })); else Say(code == 3 ? "tooSmall" : "noPicture"); });
    }

    /// <summary>The window of Wallpaper Engine, or its page on Steam. The page cannot name an address, there are only these two.</summary>
    void OpenEngine()
    {
        bool ran = MovingWallpaper.Runs; string how = MovingWallpaper.Open(); Say(how); if (how != "engineOpen") return; Hub.Tell(Hub.Background, "{\"cmd\":\"engineOpened\",\"ran\":" + (ran ? "true}" : "false}"));
        Side(() => { Thread.Sleep(15000); return MovingWallpaper.Runs ? 0 : 1; }, code => { if (code == 1) MovingWallpaper.BySteam(); });                  // it did not start this way: then the way of the Start menu
    }

    /// <summary>Windows' own safety net. It needs an administrator, so Windows asks. The app itself never has these rights.</summary>
    void RestorePoint()
    {
        Say("restoring"); Side(() =>
        {
            try { using var p = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -Command \"try { Checkpoint-Computer -Description 'Before Jarvis Desktop' -RestorePointType MODIFY_SETTINGS -ErrorAction Stop; exit 0 } catch { exit 3 }\"") { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden }); if (p == null) return 9; p.WaitForExit(180000); return p.HasExited ? p.ExitCode : 9; }
            catch (System.ComponentModel.Win32Exception oops) { Log.Quiet(oops); return 5; }                                                                                              // the user said no
        }, code => Say(code switch { 0 => "restored", 5 => "restoreNo", _ => "restoreOff" }));
    }
    void Side(Func<int> job, Action<int> then) => ThreadPool.UnsafeQueueUserWorkItem(_ => { int code; try { code = job(); } catch (Exception e) { Log.Error("On the side", e); code = 9; } hub.Post(_ => then(code), null); }, null);
    void Say(string why) => _window.Send(JsonSerializer.Serialize(new { why, state = new { } }, Json));

    // ---- the meter
    void Begin()
    {
        if (_step > 0) return;
        Win32.GetWindowThreadProcessId(Win32.FindWindow(Hub.Background, null), out uint pid); _meter?.Dispose(); _meter = new((int)pid); _meter.Begin(); _step = 1; Win32.SetTimer(hub.Hwnd, MeasureTimer, 250, 0); Show(null);
    }
    void Measure()
    {
        if (_meter == null) return;
        if (++_step % 4 == 0) _meter.SampleCard();
        if (_step <= Steps) { Show(null); return; }
        Win32.KillTimer(hub.Hwnd, MeasureTimer); _step = 0; Show(_meter.Finish());
    }
    void Show(MeterResult? measured) => _window.Send(JsonSerializer.Serialize(new { why = "measure", state = new { measuring = _step }, measured }, Json));
}
