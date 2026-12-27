using System.Text.Json;
using System.Diagnostics;
using JarvisDesktop.Bars;
using JarvisDesktop.Canvas;
using static JarvisDesktop.App.Win32;

namespace JarvisDesktop.App;

/// <summary>The background part: tray icon, hotkeys, canvas, and the look in use. The window is a second process that only asks and shows.</summary>
sealed class JarvisApp : IDisposable
{
    const uint KeepTimer = 1;
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    readonly Hub _hub; readonly Hub.Tray _tray; readonly DeskState _desk; readonly string _windowArguments; readonly CanvasView _canvas; readonly Bars.Bars _bars;

    /// <summary>True until the user allows real changes (stop 3 of the plan). Our own bar and dock are shown, because they disappear with the app. Everything else is only remembered.</summary>
    public bool Practice { get; } = true;

    /// <param name="windowArguments">The folders (and the test port) the window gets when it is started from the tray.</param>
    /// <param name="hidden">For tests: bar, dock and canvas work, but nobody sees them.</param>
    public JarvisApp(Hub hub, string dataFolder, string windowArguments, bool hidden = false)
    {
        _hub = hub; _tray = new(hub, "Jarvis Desktop"); _windowArguments = windowArguments;
        _bars = new(new BarsOptions { Folder = dataFolder, Log = Log.Write, StartHelper = a => Process.Start(new ProcessStartInfo(Environment.ProcessPath!, a) { CreateNoWindow = true }), OpenWindow = () => Do("window"), AllWindows = () => Do("canvas"), FlyTo = h => _canvas!.IsOpen && _canvas.GoTo(h), Hidden = hidden });
        _canvas = new(new CanvasOptions { Log = t => Log.Write("Canvas: " + t), Hidden = hidden, EachPicture = Frames.Step }); _canvas.Opened += () => _bars.CanvasOpen = true; _canvas.Closed += () => _bars.CanvasOpen = false; Frames.Others = () => _canvas.Flying;
        _desk = new(dataFolder, (from, to) => { Log.Write($"{(Practice ? "Practice" : "Change")}: {from.Id} -> {to.Id}"); Wear(to); }); Wear(_desk.Active);
        hub.OnHotkey = id => { if (id == 1) _canvas.Toggle(); else _canvas.Fly((Direction)(id - 2)); };
        hub.OnTimer = Tick; hub.OnTray = Tray; hub.OnExplorerBack = _tray.Show; hub.OnText = Text; hub.OnSessionEnd = () => { if (_desk.KeepLeft > 0) _desk.Revert(); };
        const uint ctrlAlt = 3, once = 0x4000;
        if (!RegisterHotKey(hub.Hwnd, 1, ctrlAlt | once, 'J')) Log.Write("Ctrl+Alt+J is taken by another program");
        uint[] arrows = [0x25, 0x27, 0x26, 0x28];   // left, right, up, down: the order of Direction
        for (int i = 0; i < 4; i++) if (!RegisterHotKey(hub.Hwnd, 2 + i, ctrlAlt | 8 | once, arrows[i])) Log.Write("A hotkey with an arrow is taken by another program");
        _tray.Show();
    }

    /// <summary>Puts a look on. So far: bar, dock, the colors and the speed of the canvas.</summary>
    void Wear(Chosen chosen)
    {
        var l = Looks.Of(chosen); double speed = l.Motion switch { "off" => 0, "quick" => .6, _ => 1 };
        _bars.Show(new Style(l.Bar, l.Dock, l.Glass, l.Accent, l.On, l.Tint, .16 * speed));
        _canvas.Options = _canvas.Options with { AccentBgr = (l.Accent & 0xFF) << 16 | l.Accent & 0xFF00 | l.Accent >> 16, Speed = speed, Room = _bars.Room };
    }

    public void Do(string command)
    {
        switch (command) { case "window": System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, "--window " + _windowArguments))?.Dispose(); break; case "canvas": _canvas.Toggle(); break; case "quit": PostQuitMessage(0); break; case "background": break; default: Log.Write("Unknown command: " + command); break; }
    }

    void Tray(uint what)
    {
        if (what is 0x400 or 0x401) { Do("window"); return; }          // click or Enter
        if (what != 0x7B) return;                                      // right click
        Do(_tray.Menu((1, "Open Jarvis Desktop"), (2, "Show all windows\tCtrl+Alt+J"), (-1, null), (0, Practice ? "Practice mode: only the bar and the dock are real" : "Changes are real"), (-1, null), (3, "Quit")) switch { 1 => "window", 2 => "canvas", 3 => "quit", _ => "background" });
    }

    void Tick(uint id)
    {
        if (id != KeepTimer) return;
        bool over = _desk.Tick(); if (_desk.KeepLeft == 0) KillTimer(_hub.Hwnd, KeepTimer); Tell(over ? "revert" : "tick");
    }

    /// <summary>A short command from a second start, or a question of the window (JSON).</summary>
    void Text(string text)
    {
        if (!text.StartsWith('{')) { Do(text); return; }
        try { using var d = JsonDocument.Parse(text); FromWindow(d.RootElement); } catch (Exception e) { Log.Write("Refused a message of the window: " + e.Message); Tell("refused"); }
    }

    /// <summary>The only things the window can ask for. Everything else is refused and logged.</summary>
    void FromWindow(JsonElement m)
    {
        string cmd = m.GetProperty("cmd").GetString() ?? "";
        switch (cmd)
        {
            case "ready": Tell("ready"); break;
            case "canvas": _canvas.Toggle(); break;
            case "apply": _desk.Apply(LookCheck.Read(m.GetProperty("look"))); SetTimer(_hub.Hwnd, KeepTimer, 1000, 0); Tell("apply"); break;
            case "keep": KillTimer(_hub.Hwnd, KeepTimer); _desk.Keep(Title(m)); Tell("keep"); break;
            case "revert": KillTimer(_hub.Hwnd, KeepTimer); _desk.Revert(); Tell("revert"); break;
            case "undoLast": _desk.UndoLast(); Tell("undo"); break;
            case "putBack": _desk.PutBack(LookCheck.Values(m.GetProperty("values"))); Tell("undo"); break;
            case "putAllBack": KillTimer(_hub.Hwnd, KeepTimer); _desk.PutAllBack(); Tell("undo"); break;
            default: Log.Write("The window asked for something unknown: " + cmd); break;
        }
    }
    static string Title(JsonElement m) { string t = m.TryGetProperty("title", out var v) ? v.GetString() ?? "" : ""; return t.Length is > 0 and < 60 ? t : "A look"; }

    void Tell(string why) { _bars.Present = _desk.KeepLeft > 0; Hub.Tell(Hub.Window, JsonSerializer.Serialize(new
    {
        why, state = new { active = _desk.Active, before = _desk.Before, keepLeft = _desk.KeepLeft, history = _desk.History, practice = Practice }
    }, Json)); }

    public void Dispose() { if (_desk.KeepLeft > 0) _desk.Revert(); Hub.Tell(Hub.Window, "close"); _canvas.Dispose(); _bars.Dispose(); _tray.Dispose(); for (int i = 1; i <= 5; i++) UnregisterHotKey(_hub.Hwnd, i); }
}
