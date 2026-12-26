using System.Text.Json;
using JarvisDesktop.Canvas;
using JarvisDesktop.Metering;
using static JarvisDesktop.App.Win32;

namespace JarvisDesktop.App;

/// <summary>Ties the parts together: tray icon, hotkeys, canvas, window, the look in use and the meter.</summary>
sealed class JarvisApp : IDisposable
{
    const uint KeepTimer = 1, MeasureTimer = 2; const int MeasureSteps = 40;   // 40 x 250 ms = 10 seconds
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    readonly Hub _hub; readonly Hub.Tray _tray; readonly WindowHost _window; readonly DeskState _desk; readonly CanvasView _canvas;
    Meter? _meter; int _measuring;

    /// <summary>True until the user allows real changes (stop 3 of the plan). Then every change is only remembered and shown.</summary>
    public bool Practice { get; } = true;

    public JarvisApp(Hub hub, string uiFolder, string dataFolder, int testPort = 0)
    {
        _hub = hub; _tray = new(hub, "Jarvis Desktop"); _window = new(uiFolder, dataFolder) { OnMessage = FromWindow, OnClosed = StopMeasuring };
#if DEBUG
        _window.TestPort = testPort;
#endif
        _desk = new(dataFolder, (from, to) => Log.Write($"{(Practice ? "Practice" : "Change")}: {from.Id} -> {to.Id}"));
        _canvas = new(new CanvasOptions { Log = t => Log.Write("Canvas: " + t) });
        hub.OnHotkey = id => { if (id == 1) _canvas.Toggle(); else _canvas.Fly((Direction)(id - 2)); };
        hub.OnTimer = Tick; hub.OnTray = Tray; hub.OnExplorerBack = _tray.Show; hub.OnCommand = Do; hub.OnSessionEnd = () => { if (_desk.KeepLeft > 0) _desk.Revert(); };
        const uint ctrlAlt = 3, once = 0x4000;
        if (!RegisterHotKey(hub.Hwnd, 1, ctrlAlt | once, 'J')) Log.Write("Ctrl+Alt+J is taken by another program");
        uint[] arrows = [0x25, 0x27, 0x26, 0x28];   // left, right, up, down: the order of Direction
        for (int i = 0; i < 4; i++) if (!RegisterHotKey(hub.Hwnd, 2 + i, ctrlAlt | 8 | once, arrows[i])) Log.Write("A hotkey with an arrow is taken by another program");
        _tray.Show();
    }

    public void Do(string command)
    {
        switch (command) { case "window": _window.Open(); break; case "canvas": _canvas.Toggle(); break; case "quit": PostQuitMessage(0); break; case "background": break; default: Log.Write("Unknown command: " + command); break; }
    }

    void Tray(uint what)
    {
        if (what is 0x400 or 0x401) { Do("window"); return; }          // click or Enter
        if (what != 0x7B) return;                                      // right click
        Do(_tray.Menu((1, "Open Jarvis Desktop"), (2, "Show all windows\tCtrl+Alt+J"), (-1, null), (0, Practice ? "Practice mode: nothing on your PC is changed" : "Changes are real"), (-1, null), (3, "Quit")) switch { 1 => "window", 2 => "canvas", 3 => "quit", _ => "background" });
    }

    void Tick(uint id)
    {
        if (id == KeepTimer) { bool over = _desk.Tick(); if (_desk.KeepLeft == 0) KillTimer(_hub.Hwnd, KeepTimer); Tell(over ? "revert" : "tick"); }
        else if (id == MeasureTimer && _meter != null)
        {
            if (++_measuring % 4 == 0) _meter.SampleCard();
            if (_measuring <= MeasureSteps) { Tell("measure"); return; }
            var r = _meter.Finish(); StopMeasuring(); Tell("measure", r);
        }
    }

    /// <summary>The only things the window can ask for. Everything else is refused and logged.</summary>
    void FromWindow(JsonElement m)
    {
        string cmd = m.GetProperty("cmd").GetString() ?? "";
        switch (cmd)
        {
            case "ready": Tell("ready"); break;
            case "window": _window.Do(m.GetProperty("action").GetString()); break;
            case "canvas": _canvas.Toggle(); break;
            case "apply": _desk.Apply(LookCheck.Read(m.GetProperty("look"))); SetTimer(_hub.Hwnd, KeepTimer, 1000, 0); Tell("apply"); break;
            case "keep": KillTimer(_hub.Hwnd, KeepTimer); _desk.Keep(Title(m)); Tell("keep"); break;
            case "revert": KillTimer(_hub.Hwnd, KeepTimer); _desk.Revert(); Tell("revert"); break;
            case "undoLast": _desk.UndoLast(); Tell("undo"); break;
            case "putBack": _desk.PutBack(LookCheck.Values(m.GetProperty("values"))); Tell("undo"); break;
            case "putAllBack": KillTimer(_hub.Hwnd, KeepTimer); _desk.PutAllBack(); Tell("undo"); break;
            case "measure": if (_measuring > 0) break; _meter ??= new(); _meter.Begin(); _measuring = 1; SetTimer(_hub.Hwnd, MeasureTimer, 250, 0); Tell("measure"); break;
            default: Log.Write("The window asked for something unknown: " + cmd); break;
        }
    }
    static string Title(JsonElement m) { string t = m.TryGetProperty("title", out var v) ? v.GetString() ?? "" : ""; return t.Length is > 0 and < 60 ? t : "A look"; }

    void StopMeasuring() { KillTimer(_hub.Hwnd, MeasureTimer); _measuring = 0; _meter?.Dispose(); _meter = null; }

    void Tell(string why, MeterResult? measured = null) => _window.Send(JsonSerializer.Serialize(new
    {
        why, state = new { active = _desk.Active, before = _desk.Before, keepLeft = _desk.KeepLeft, history = _desk.History, measuring = _measuring, practice = Practice }, measured
    }, Json));

    public void Dispose() { if (_desk.KeepLeft > 0) _desk.Revert(); StopMeasuring(); _window.Close(); _canvas.Dispose(); _tray.Dispose(); for (int i = 1; i <= 5; i++) UnregisterHotKey(_hub.Hwnd, i); }
}
