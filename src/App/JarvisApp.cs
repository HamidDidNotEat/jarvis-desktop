using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using JarvisDesktop.Bars;
using JarvisDesktop.Canvas;
using JarvisDesktop.Settings;
using static JarvisDesktop.App.Win32;

namespace JarvisDesktop.App;

/// <summary>The background part: tray icon, hotkeys, canvas, bar, dock, launcher, and the look in use. The window is a second process that only asks and shows.</summary>
sealed class JarvisApp : IDisposable
{
    const uint KeepTimer = 1, DressTimer = 2, EngineTimer = 3, PlacesTimer = 4, EngineLookTimer = 5, SelfTimer = 6;
    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    readonly Hub _hub; readonly Hub.Tray _tray; readonly DeskState _desk; readonly string _windowArguments, _folder, _walls; readonly CanvasView _canvas; readonly Bars.Bars _bars; readonly bool _hidden;
    readonly Store _store; readonly SettingsEngine _engine; readonly Changer _changer; readonly WindowPaint _paint = new(); readonly MovingWallpaper _moving; FileSystemWatcher? _watch; bool _engineAsked, _engineLooking, _engineThere, _follow, _ownDesktop; int _engineLooks; Switches _switches; List<Line> _changes = []; List<string> _refused = [], _taken = []; Look _look; bool _game, _changing, _asleep, _ending; int _engineTries;

    /// <summary>In practice mode only our own bar, dock, launcher and the view of all windows are real, because they disappear with the app. Everything else is only remembered.</summary>
    public bool Practice => !_switches.Real || Shielded;
    /// <summary>A hidden test run on a real Windows never changes it, whatever the file with the switches says. (Once it did.)</summary>
    bool Shielded => _hidden && Live.Os is WindowsItself;
    /// <summary>The user's own desktop can be seen: no look is in use, or it is only tried in practice mode. Then Wallpaper Engine is the user's business, not ours.</summary>
    bool OwnDesktop => Practice || _desk.Active.IsMyWindows;

    /// <param name="windowArguments">The folders (and the test port) the window gets when it is started from the tray.</param>
    /// <param name="hidden">For tests: bar, dock and canvas work, but nobody sees them.</param>
    public JarvisApp(Hub hub, string dataFolder, string windowArguments, bool hidden = false)
    {
        _hub = hub; _tray = new(hub, "Jarvis Desktop"); (_windowArguments, _folder, _hidden) = (windowArguments, dataFolder, hidden); _walls = Path.Combine(AppContext.BaseDirectory, "walls"); _store = new(dataFolder); _engine = new(dataFolder); _switches = _store.Switches; _store.Load(_engine); _changer = new(hub, _store, dataFolder); _moving = new(_store); Begin();
        _bars = new(new BarsOptions { Folder = dataFolder, Log = Log.Write, StartHelper = Helper, Apps = () => _switches.Apps, AppsChosen = l => { Set(_switches with { Apps = l }); SendApps(); }, OpenPage = p => Do("window " + p), OpenWindow = () => Do("window"), AllWindows = () => Do("canvas"), FlyTo = h => _canvas!.IsOpen && _canvas.GoTo(h), FullScreen = on => { _game = on; BindKeys(); }, Ground = m => _canvas?.Map(m), Zoom = s => _canvas?.Zoom(s), Hidden = hidden });
        _canvas = new(new CanvasOptions { Log = t => Log.Write("Canvas: " + t), Hidden = hidden, Folder = dataFolder, Only = Only, EachPicture = Frames.Step, Room = _bars.RoomOn }); _canvas.Opened += () => _bars.CanvasOpen = true; _canvas.Closed += () => _bars.CanvasOpen = false; _canvas.Landed += _bars.Again; Hub.Flights = () => _canvas.Flights + Frames.Runs; Frames.Others = () => _canvas.Flying;
        _desk = new(dataFolder, (from, to) => { if (_desk == null) return; Log.Write($"{(Practice ? "Practice" : "Change")}: {from.Id} -> {to.Id}"); Wear(to); }); _look = Looks.Of(_desk.Active);
        hub.OnHotkey = id => { Log.Write("Hotkey: " + id switch { 1 => "all windows", 6 => "launcher", 7 => "report", 8 => "open the window", 9 => "my own Windows", 10 => "picture of the screens", _ => "fly " + (Direction)(id - 2) }); switch (id) { case 1: _canvas.Toggle(); break; case 6: _bars.Launch(); break; case 7: Report("hotkey"); break; case 8: Do("window"); break; case 9: Home(); break; case 10: Shoot(); break; default: _canvas.Fly((Direction)(id - 2)); break; } };
        hub.OnTimer = Tick; hub.OnTray = Tray; hub.OnExplorerBack = () => { _tray.Show(); _bars.ExplorerBack(); _canvas.ExplorerBack(); }; hub.OnText = Text; hub.OnSessionEnd = SessionEnds; _tray.Show(); BindKeys(); _ownDesktop = OwnDesktop && _engine.Originals.Count == 0; if (!hidden && OwnDesktop) { WindowsItself.ShowTaskbars(); CanvasView.IconsHome(); /* after a crash */ } if (!hidden) Moved(); if (_desk.Active.IsMyWindows && _ownDesktop) { _moving.Note(); Dress(_look); } else Wear(_desk.Active);
        if (_desk.Active.IsMyWindows) Own();
    }

    // ---- the log

    string Running => Path.Combine(_folder, "running.txt");
    /// <summary>The first lines of every start: which version, which state, and whether the last run came to a good end.</summary>
    void Begin()
    {
        Log.Write($"Start: Jarvis Desktop {Version}, process {Environment.ProcessId}, {(Practice ? "practice mode" : "real changes")}, {_engine.Originals.Count} originals kept, bar {_switches.BarShow} on {_switches.BarOn}, dock {_switches.DockShow} on {_switches.DockOn}, screens {string.Join(" and ", Bars.Bars.Areas())}, command {Environment.CommandLine}");
        try { if (File.Exists(Running)) Log.Warn("The last run did not come to a normal end. It was: " + File.ReadAllText(Running)); File.WriteAllText(Running, $"process {Environment.ProcessId}, started {DateTime.Now:yyyy-MM-dd HH:mm:ss}"); } catch (IOException e) { Log.Quiet(e); } SetTimer(_hub.Hwnd, SelfTimer, 15000, 0);
    }
    public static string Version => System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(JarvisApp).Assembly)?.InformationalVersion ?? "?";
    [DllImport("user32.dll")] static extern uint GetGuiResources(nint process, uint what);
    /// <summary>What the app itself needs: 15 seconds after the start, then once an hour, and in every report. A number that only grows shows a leak.</summary>
    static void Self() { using var p = Process.GetCurrentProcess(); Log.Write($"The app itself: {p.PrivateMemorySize64 / 1048576.0:0.0} MB private, {p.WorkingSet64 / 1048576.0:0.0} MB in memory, processor {p.TotalProcessorTime.TotalSeconds:0.00} s since the start {(DateTime.Now - p.StartTime).TotalMinutes:0} minutes ago, {p.HandleCount} handles, {GetGuiResources(p.Handle, 0)} drawing and {GetGuiResources(p.Handle, 1)} window objects, {p.Threads.Count} threads"); }
    bool _reporting;
    /// <summary>The report: made by a short run, so that it also works when something here is broken. It ends in the clipboard.</summary>
    void Report(string by)
    {
        if (_reporting) return; _reporting = true; Self(); Log.Write($"State: look {_desk.Active.Said}, keep question {_desk.KeepLeft}, changing {_changing}, helper busy {_changer.Busy}, full-screen program {_game}, hotkeys asleep {_asleep}, taken {string.Join(" ", _taken)}, bars {_bars.Any}, view open {_canvas.IsOpen}, endless desktop {_canvas.Said}, Wallpaper Engine own {_moving.Own} shows {_moving.Shows}");
        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            int code = 9; try { using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--report \"{_folder}\" {by}") { CreateNoWindow = true }); if (p != null && p.WaitForExit(60000)) code = p.ExitCode; } catch (Exception e) { Log.Error("The report", e); }
            _hub.Post(_ => { _reporting = false; if (_ending) return; Tell(code == 0 ? "reported" : "reportFailed"); if (!_hidden && by != "page") _tray.Say(code == 0 ? "The report is copied" : "The report could not be copied", code == 0 ? "Paste it in the chat with Ctrl+V." : "It is in the folder: " + Path.Combine(_folder, "reports")); }, null);
        }, null);
    }

    // ---- the look

    /// <summary>
    /// Puts a look on. Windows is changed by the short helper run, then our own parts come: so they appear once, at the right place and over the
    /// right picture. A look without a strip for the bar comes at once, because the strip has to be gone before the desktop icons are put back.
    /// </summary>
    /// <param name="follow">Only the colors of the animated wallpaper are others now.</param>
    void Wear(Chosen chosen, bool follow = false)
    {
        if (_ending) return; _follow = follow; var l = Looks.Of(chosen); Log.Write($"Look: {chosen.Said}{(follow ? ", only new colors from the animated wallpaper" : "")}{(Practice ? ", practice" : ", real")}"); if (_ownDesktop) _moving.Note(); if (Practice) { Dress(l); if (_engine.Originals.Count > 0) WindowsBack(); return; } bool strip = Strip(l); if (!strip) Dress(l);
        _changing = true; SetTimer(_hub.Hwnd, DressTimer, 2500, 0);
        _changer.Ask(new(chosen, true, strip, false, _walls), a =>
        {
            if (_changer.Busy) return; KillTimer(_hub.Hwnd, DressTimer); _changing = false; Answered(a);                                    // a newer wish is waiting: this look is not wanted any more
            Dress(l); if (strip) SetTimer(_hub.Hwnd, PlacesTimer, 2000, 0); if (a?.Changed > 0) _bars.NewPicture(); _store.Load(_engine); Facts("changed");
        });
    }
    /// <summary>Practice mode: whatever is still changed in Windows goes back. Tried again at every start until it is true.</summary>
    void WindowsBack() => _changer.Ask(new(Chosen.MyWindows, true, false, false, _walls), a => { if (_changer.Busy) return; Answered(a); Dress(Looks.Of(_desk.Active)); _store.Load(_engine); Facts("changed"); });
    void Answered(Answer? a) { Log.Write(a == null ? "Helper: no answer" : $"Helper: {a.Changed} settings changed, {a.List.Count} are different from the own Windows now"); _changes = a?.List ?? _changes; _refused = a?.Refused ?? ["Windows did not answer in time"]; if (_refused.Count > 0) Log.Write("Not changed: " + string.Join(", ", _refused)); }
    /// <summary>Does any part of this look take a strip of the screen for itself?</summary>
    void Shoot() => Snap.Begin((_look.Accent & 0xFF) << 16 | _look.Accent & 0xFF00 | _look.Accent >> 16 & 0xFF, (w, h) => { if (w > 0 && !_hidden) _tray.Say("The picture is copied", $"{w} x {h} points. Paste it with Ctrl+V."); }, _hidden);
    bool Strip(Look l) => l.Bar != "taskbar" && _switches.BarShow != "edge" || l.Dock == "side" && _switches.DockShow != "edge" || l.Dock == "float" && _switches.DockShow == "always";
    static Process? Helper(string arguments) => Process.Start(new ProcessStartInfo(Environment.ProcessPath!, arguments) { CreateNoWindow = true });
    void Set(Switches s) { _switches = s; _store.Switches = s; }
    /// <summary>Everything as it was before this app, at once. For the key that helps when something went wrong.</summary>
    void Home() { KillTimer(_hub.Hwnd, KeepTimer); _desk.PutAllBack(); Tell("undo"); if (!_hidden) _tray.Say("This is your own Windows again", (_switches.OpenKey.Length > 0 ? _switches.OpenKey + " opens Jarvis Desktop" : "A click here opens Jarvis Desktop") + ", when you want a look back."); }
    /// <summary>With a look the desktop has no edges. My Windows is exactly the user's own: every window goes back to the screen. This changes no Windows setting, so it also works in practice mode.</summary>
    void Ground() { static uint Bgr(uint c) => (c & 0xFF) << 16 | c & 0xFF00 | c >> 16 & 0xFF; _canvas.Options = _canvas.Options with { AccentBgr = Bgr(_look.Accent), GroundBgr = Bgr(_look.Ground), Speed = _look.Motion switch { "off" => 0, "quick" => .6, _ => 1 }, Beside = _switches.Beside, Together = _switches.Together, Dots = _switches.Dots, Icons = _switches.Icons, Range = _switches.Range / 100.0, Simple = Weak, Endless = _switches.Endless && _look.Id != Chosen.MyWindows.Id }; if (!_canvas.Endless || _hidden || _store.Read<Asked>("told.json") != null) return; _store.Write("told.json", new Asked(true)); _tray.Say("Your desktop has no edges now", "Drag the empty desktop to move around. Turn the wheel on it to look from further away."); }
    /// <summary>For tests: the hidden app moves only the windows of these programs, never a real one.</summary>
    Func<uint, bool>? Only => !_hidden ? null : pid => _mine.Contains(pid); readonly HashSet<uint> _mine = [];
    /// <param name="strip">False: the bar comes without its strip for now, because the places of the desktop icons are not noted yet.</param>
    void Dress(Look l, bool strip = true)
    {
        bool stays = _ownDesktop && OwnDesktop; _ownDesktop = OwnDesktop; _look = l; if (l.Id == Chosen.MyWindows.Id) Ground(); double speed = l.Motion switch { "off" => 0, "quick" => .6, _ => 1 }; bool real = !Practice, own = real && l.Bar != "taskbar";
        Log.Write($"On the desktop: {l.Name}, bar {l.Bar}, dock {l.Dock}, glass {l.Glass}, corners {l.Corners}, title bars {l.Titles}, motion {l.Motion}, wallpaper {l.Wall} moving {l.Moving}, accent #{l.Accent:x6}, own parts {own}, strip {real && strip && Strip(l)}, own desktop {_ownDesktop}");
        _bars.Show(new Style(l.Bar, l.Dock, l.Glass, l.Accent, l.On, l.Tint, .16 * speed) { BarOn = _switches.BarOn, DockOn = _switches.DockOn, BarShow = _switches.BarShow, DockShow = _switches.DockShow }, own, real && strip && Strip(l)); Ground(); BindKeys();
        if (!_hidden) _paint.Wear(real ? l.Corners : 8, real && l.Titles == "tinted" ? l.Tint : null); if (_hidden && Live.Os is WindowsItself) return; if (!stays || _moving.Touched) Moving(true); else KillTimer(_hub.Hwnd, EngineTimer); Watch(); if (l.Wall == Looks.Engine && !_follow) LookSoon();
    }
    string EngineWish(Look l) => OwnDesktop ? _moving.Own ? "play" : "stop" : l.Wall == Looks.Engine || l.IsOwn("wall") && _moving.Own ? l.Moving ? "play" : "pause" : "stop";
    /// <summary>Tells Wallpaper Engine what the look needs. It may start after us, with Windows. Then it is told a little later, for two minutes.</summary>
    void Moving(bool first)
    {
        if (first) _engineTries = 12; if (_moving.Tell(EngineWish(_look), first && !OwnDesktop && _look.Wall == Looks.Engine) || OwnDesktop || --_engineTries <= 0) KillTimer(_hub.Hwnd, EngineTimer); else SetTimer(_hub.Hwnd, EngineTimer, 10000, 0);
    }
    /// <summary>The user chooses another wallpaper in Wallpaper Engine: it writes its settings file, Windows tells us, and the colors follow. We never write into its files.</summary>
    void Watch()
    {
        bool on = MovingWallpaper.Program != null && (_engineAsked || _look.Wall == Looks.Engine); if (on == (_watch != null)) return; if (!on) { _watch!.Dispose(); _watch = null; return; }
        try { _watch = new(Path.GetDirectoryName(MovingWallpaper.Program)!, "config.json"); void Told(object s, FileSystemEventArgs e) => _hub.Post(_ => LookSoon(), null); _watch.Changed += Told; _watch.Created += Told; _watch.Renamed += Told; _watch.EnableRaisingEvents = true; } catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException) { Log.Error("Wallpaper Engine cannot be watched", e); _watch?.Dispose(); _watch = null; }
    }
    /// <summary>Two looks: soon, and once more, because a big wallpaper needs some seconds until it is there. Never more, or a wallpaper with changing colors would change Windows without end.</summary>
    void LookSoon() { _engineLooks = 2; SetTimer(_hub.Hwnd, EngineLookTimer, 3500, 0); }
    /// <summary>Looks at the animated wallpaper: a small picture for the window, and its colors. When they are others than before, bar, dock and Windows' accent color follow.</summary>
    void LookAtEngine()
    {
        KillTimer(_hub.Hwnd, EngineLookTimer); if (_engineLooking || MovingWallpaper.Program == null || !_moving.Shows || _look.Wall != Looks.Engine && !((OwnDesktop || _look.IsOwn("wall")) && _moving.Own)) return; _engineLooking = true;
        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            bool other = false; try { using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--engine \"{_folder}\"") { CreateNoWindow = true }); other = p != null && p.WaitForExit(30000) && p.ExitCode == 0; } catch (Exception e) { Log.Error("The picture of Wallpaper Engine", e); }
            _hub.Post(_ =>
            {
                _engineLooking = false; if (_ending) return; Log.Write("Wallpaper Engine shows " + (other ? "another picture" : "still the same")); if (--_engineLooks > 0) SetTimer(_hub.Hwnd, EngineLookTimer, 12000, 0); if (!other) return; var before = Looks.WallOf(Looks.Engine);
                _store.Load(_engine); _bars.NewPicture(); if (_look.Wall == Looks.Engine && Looks.WallOf(Looks.Engine)?.Accent != before?.Accent) Wear(_desk.Active, follow: true); Facts("engine");
            }, null);
        }, null);
    }

    /// <summary>A small picture and the colors of the user's own Windows, for the previews. Made by the helper, while nothing is changed.</summary>
    void Own() => ThreadPool.UnsafeQueueUserWorkItem(_ => { try { using var p = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--own \"{_folder}\"") { CreateNoWindow = true }); p?.WaitForExit(30000); } catch (Exception e) { Log.Error("The picture of your own desktop", e); } _hub.Post(_ => { _store.Load(_engine); Facts("facts"); }, null); }, null);

    // ---- hotkeys. They sleep while a game or another full-screen program is in front

    void BindKeys()
    {
        for (int i = 1; i <= 10; i++) UnregisterHotKey(_hub.Hwnd, i); _taken = []; if (_asleep) return; const uint once = 0x4000;
        void One(int id, string text, uint? key = null) { if (HotKeys.Read(text, key != null) is not { } k) return; if (!RegisterHotKey(_hub.Hwnd, id, k.Mods | once, key ?? k.Key) && !_taken.Contains(text)) { int code = Marshal.GetLastWin32Error(); _taken.Add(text); Log.Warn($"Hotkey {text} is taken by another program (error {code})"); } }
        One(8, _switches.OpenKey); One(9, _switches.HomeKey); One(7, _switches.ReportKey); if (_game) return;                                            // these help when something is wrong, so they never sleep
        One(10, _switches.SnapKey); One(1, _switches.CanvasKey); uint[] arrows = [0x25, 0x27, 0x26, 0x28]; for (int i = 0; i < 4; i++) One(2 + i, _switches.FlyKeys, arrows[i]); if (_bars.Any) One(6, _switches.LauncherKey);   // left, right, up, down: the order of Direction
    }

    // ---- commands

    public void Do(string command)
    {
        Log.Write("Command: " + command); switch (command)
        {
            case "report": Report("command"); break;
            case "window" or "window apps" or "window screens": Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "--window " + (command.Length > 7 ? "--page " + command[7..] + " " : "") + _windowArguments))?.Dispose(); break; case "canvas": _canvas.Toggle(); break; case "launcher": _bars.Launch(); break; case "quit": PostQuitMessage(0); break; case "background": break;
            case "restore": KillTimer(_hub.Hwnd, KeepTimer); _desk.PutAllBack(); Autostart.On = false; Tell("undo"); break; default: Log.Write("Unknown command: " + command); break;
        }
    }

    void Tray(uint what)
    {
        if (what is 0x400 or 0x401) { Do("window"); return; }          // click or Enter
        if (what != 0x7B) return;                                      // right click
        string all = _switches.CanvasKey.Length > 0 ? "Show all windows\t" + _switches.CanvasKey : "Show all windows";
        switch (_tray.Menu((1, "Open Jarvis Desktop\t" + _switches.OpenKey), (2, all), (-1, null), (0, Practice ? "Practice mode: no Windows setting is changed" : $"In use: {_look.Name}"), _desk.Active.IsMyWindows && _engine.Originals.Count == 0 ? (0, "Nothing to put back") : (4, "Put my own Windows back\t" + _switches.HomeKey), (-1, null), (5, "Copy a report\t" + _switches.ReportKey), (3, "Quit"))) { case 5: Report("tray"); break; case 1: Do("window"); break; case 2: Do("canvas"); break; case 3: Do("quit"); break; case 4: KillTimer(_hub.Hwnd, KeepTimer); _desk.PutAllBack(); Tell("undo"); break; }
    }

    void Tick(uint id)
    {
        switch (id)
        {
            case PlacesTimer: KillTimer(_hub.Hwnd, PlacesTimer); if (!_hidden) try { Process.Start(new ProcessStartInfo(Environment.ProcessPath!, $"--places \"{_folder}\"") { CreateNoWindow = true })?.Dispose(); } catch (Exception e) { Log.Error("Places of the icons", e); } break;
            case DressTimer: KillTimer(_hub.Hwnd, DressTimer); if (_changing) Dress(Looks.Of(_desk.Active), File.Exists(Path.Combine(_folder, "icons.json"))); break;                  // Windows is slow today: do not keep the user waiting for bar and dock
            case SelfTimer: Self(); SetTimer(_hub.Hwnd, SelfTimer, 3600000, 0); break;
            case EngineTimer: Moving(false); break;
            case EngineLookTimer: LookAtEngine(); break;
            case KeepTimer: bool over = _desk.Tick(); if (over) Log.Write("Nobody said keep within 15 seconds: the old look comes back"); if (_desk.KeepLeft == 0) KillTimer(_hub.Hwnd, KeepTimer); Tell(over ? "revert" : "tick"); break;
        }
    }

    /// <summary>A short command from a second start, or a question of the window (JSON).</summary>
    void Text(string text)
    {
        if (!text.StartsWith('{')) { Do(text); return; }
        try { using var d = JsonDocument.Parse(text); FromWindow(d.RootElement); } catch (Exception e) { Log.Error("Refused a message of the window", e); Tell("refused"); }
    }

    /// <summary>The only things the window can ask for. Everything else is refused and logged.</summary>
    void FromWindow(JsonElement m)
    {
        string cmd = m.GetProperty("cmd").GetString() ?? ""; if (cmd is not ("ready" or "engineLook")) { string all = m.GetRawText(); Log.Write("Window asks: " + (all.Length > 500 ? all[..500] + "..." : all)); } string Word(string name) => m.GetProperty(name).GetString() ?? "";
        switch (cmd)
        {
            case "ready": Facts("ready"); LookAtEngine(); break;
            case "engineOpened": _engineAsked = true; _moving.Opened(m.GetProperty("ran").GetBoolean()); Watch(); Facts("facts"); break;                                                   // the user is in the window of Wallpaper Engine now
            case "engineLook": if (MovingWallpaper.There != _engineThere) Facts("facts"); LookAtEngine(); break;                                                     // the user is back in our window. Maybe it was installed in the meantime
            case "report": Report("page"); break;
            case "canvas": _canvas.Toggle(); break;
            case "launcher": _bars.Launch(); break; case "snap": Shoot(); break;
            case "apps": SendApps(); break;
            case "setApps": var list = m.GetProperty("apps").EnumerateArray().Select(a => a.GetString() ?? "").Where(a => a.Length is > 0 and < 600).Distinct(StringComparer.OrdinalIgnoreCase).Take(60).ToList(); var known = Bars.Bars.Programs(_folder).All.Select(a => a.Target).Concat(_bars.Shown().Select(a => a.Target)).ToHashSet(StringComparer.OrdinalIgnoreCase); if (!list.TrueForAll(known.Contains)) { Log.Warn("The window named an app that is not in the list"); Tell("refused"); break; } Set(_switches with { Apps = list }); _bars.AppsAgain(); SendApps(); break;      // the page can only choose from what we have shown it
            case "ownApps": Set(_switches with { Apps = null }); _bars.AppsAgain(); SendApps(); break;
            case "set": Choose(Word("name"), m.GetProperty("value")); break;
            case "apply": var look = LookCheck.Read(m.GetProperty("look")); if (m.TryGetProperty("real", out var yes) && yes.ValueKind == JsonValueKind.True && Practice) { _desk.StartReal(); SetReal(true); } _desk.Apply(look); SetTimer(_hub.Hwnd, KeepTimer, 1000, 0); Tell("apply"); break;
            case "keep": KillTimer(_hub.Hwnd, KeepTimer); _desk.Keep(Title(m)); if (!Practice && !_hidden && _bars.Any && _store.Read<Asked>("asked.json") == null) { Autostart.On = true; _store.Write("asked.json", new Asked(true)); } if (!Practice && !_hidden && !_desk.Active.IsMyWindows && _store.Read<Asked>("icon.json") == null) { Icon(true); _store.Write("icon.json", new Asked(true)); } Facts("keep"); break;   // a bar that is missing after the next start would be a surprise. Only the first time, afterwards the switch counts
            case "revert": KillTimer(_hub.Hwnd, KeepTimer); _desk.Revert(); Tell("revert"); break;
            case "undoLast": _desk.UndoLast(); Tell("undo"); break;
            case "putBack": _desk.PutBack(LookCheck.Values(m.GetProperty("values"))); Tell("undo"); break;
            case "putAllBack": KillTimer(_hub.Hwnd, KeepTimer); _desk.PutAllBack(); Tell("undo"); break;
            case "plan": if (!_changer.Busy) _changer.Ask(new(LookCheck.Read(m.GetProperty("look")), true, false, true, _walls), a => Tell("plan", a?.List)); break;
            case "real": bool real = m.GetProperty("on").GetBoolean(); var worn = _desk.Active; if (real && Practice && _desk.KeepLeft == 0) { _desk.StartReal(); SetReal(true); if (!Practice && !worn.IsMyWindows) { _desk.Apply(worn); SetTimer(_hub.Hwnd, KeepTimer, 1000, 0); Facts("apply"); break; } } else if (!real) SetReal(false); Facts("facts"); break;   // what was practiced becomes real, with the question and its 15 seconds
            case "switch": bool on = m.GetProperty("on").GetBoolean(); switch (Word("name")) { case "autostart": if (!_hidden) Autostart.On = on; _store.Write("asked.json", new Asked(true)); break; case "icon": Icon(on); _store.Write("icon.json", new Asked(true)); break; case "endless" or "beside" or "together" or "dots" or "icons": Set(Word("name") switch { "endless" => _switches with { Endless = on }, "beside" => _switches with { Beside = on }, "together" => _switches with { Together = on }, "dots" => _switches with { Dots = on }, _ => _switches with { Icons = on } }); Ground(); _bars.Again(); break; } Facts("facts"); break;
            case "key": Key(Word("name"), Word("keys")); break;
            case "sleepKeys": _asleep = m.GetProperty("on").GetBoolean(); BindKeys(); break;                                                       // while the user types a new hotkey, the old ones must not answer
            case "saveLook": Save(LookCheck.Read(m.GetProperty("look")), Word("name")); break;
            case "deleteLook": Delete(Word("id")); break;
            case "added": _store.Load(_engine); Facts("added", Word("id")); break;
            case "removePicture": Remove(Word("id")); break;
            case "goodbye": KillTimer(_hub.Hwnd, KeepTimer); _desk.PutAllBack(); Autostart.On = false; Icon(false); foreach (string asked in new[] { "asked.json", "icon.json" }) File.Delete(Path.Combine(_folder, asked)); Tell("undo"); break;
#if DEBUG
            case "mine" when _hidden: foreach (var id in m.GetProperty("ids").EnumerateArray()) _mine.Add(id.GetUInt32()); break;
            case "slow" when _hidden: Thread.Sleep(400); break;
            case "crash" when _hidden: new Thread(() => throw new InvalidOperationException("a test")).Start(); break;
#endif
            default: Log.Write("The window asked for something unknown: " + cmd); break;
        }
    }
    /// <summary>A choice that is no yes or no. Only these names and values are known, everything else is refused.</summary>
    void Choose(string name, JsonElement v)
    {
        string? text = v.ValueKind == JsonValueKind.String ? v.GetString() : null; bool show = text is "always" or "room" or "edge", on = text is "all" or "main" || text is { Length: > 0 and < 18 } && text.Split(',').All(p => p.Length == 1 && p[0] is >= '1' and <= '9') || text == "none"; var before = _switches;
        var s = (name, show, on) switch { ("barShow", true, _) => before with { BarShow = text! }, ("dockShow", true, _) => before with { DockShow = text! }, ("barOn", _, true) => before with { BarOn = text! }, ("dockOn", _, true) => before with { DockOn = text! }, ("range", _, _) when v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out int r) && r is >= 20 and <= 100 => before with { Range = r }, _ => null };
        if (s == null) { Log.Warn($"The window asked for an unknown choice: {name}"); Tell("refused"); return; } Set(s); if (name == "range") Ground(); else if (!_desk.Active.IsMyWindows) { if (Practice) Dress(_look); else Wear(_desk.Active); } Facts("facts");
    }
    /// <summary>The icon on the desktop and in the Start menu.</summary>
    void Icon(bool on) { if (!_hidden) try { using var p = Helper($"--shortcut \"{_folder}\" {(on ? "on" : "off")}"); p?.WaitForExit(8000); } catch (System.ComponentModel.Win32Exception e) { Log.Error("The icon of the app", e); } }

    /// <summary>The page with the apps in the dock: what is in it, and all programs to choose from. The list is made by a short helper run, so it may come a moment later once more.</summary>
    void SendApps(bool again = true)
    {
        var (all, old) = Bars.Bars.Programs(_folder); Hub.Tell(Hub.Window, JsonSerializer.Serialize(new { why = "apps", state = new { }, apps = new { mine = _bars.Shown().Select(a => new { name = a.Name, target = a.Target, icon = a.Icon }), all = all.Take(1500).Select(a => new { name = a.Name, target = a.Target, about = a.About, icon = a.Icon }), own = _switches.Apps != null, making = old && again } }, Json));
        if (!old || !again) return; string what = Bars.Bars.MakePrograms(_folder); ThreadPool.UnsafeQueueUserWorkItem(_ => { try { using var p = Helper(what); p?.WaitForExit(90000); } catch (Exception e) { Log.Error("The list of programs", e); } _hub.Post(_ => { if (!_ending) SendApps(false); }, null); }, null);
    }
    /// <summary>Each version has a folder of its own. So when another copy is used than the last time, autostart and icon have to open this one.</summary>
    void Moved()
    {
        string file = Path.Combine(_folder, "exe.txt"), now = Environment.ProcessPath ?? ""; try { if (File.Exists(file) && File.ReadAllText(file) == now) return; File.WriteAllText(file, now); } catch (IOException e) { Log.Quiet(e); return; }
        bool line = Autostart.Follow(), icon = Shortcut.On; if (icon) try { Helper($"--shortcut \"{_folder}\" on")?.Dispose(); } catch (System.ComponentModel.Win32Exception e) { Log.Error("The icon of the app", e); } Log.Write($"This copy of the app is used for the first time{(line ? ", it starts with Windows now instead of the other one" : "")}{(icon ? ", the icon opens it" : "")}");
    }
    sealed record Asked(bool Yes);
    static string Title(JsonElement m) { string t = m.TryGetProperty("title", out var v) ? v.GetString() ?? "" : ""; return t.Length is > 0 and < 60 ? t : "A look"; }

    /// <summary>From practice to real changes, or back. Back means: everything in Windows returns, only our own parts stay.</summary>
    void SetReal(bool real)
    {
        if (real == _switches.Real) return; if (real && _hidden && Live.Os is WindowsItself) { Log.Write("A test asked for real changes and was refused"); return; }
        _switches = _switches with { Real = real }; _store.Switches = _switches; Log.Write(real ? "From now on the changes are real" : "Practice mode"); if (real) return; KillTimer(_hub.Hwnd, KeepTimer); if (_desk.KeepLeft > 0) _desk.Revert();
        _bars.Show(new Style("taskbar", "none", false, 0, 0, 0, 0)); _changing = false; WindowsBack();
    }
    void Key(string name, string keys)
    {
        keys = keys.Trim(); if (keys.Length > 0 && HotKeys.Read(keys, name == "fly") == null) { Facts("badKey"); return; }
        _switches = name switch { "canvas" => _switches with { CanvasKey = keys }, "launcher" => _switches with { LauncherKey = keys }, "fly" => _switches with { FlyKeys = keys }, "open" => _switches with { OpenKey = keys }, "home" => _switches with { HomeKey = keys }, "report" => _switches with { ReportKey = keys }, "snap" => _switches with { SnapKey = keys }, _ => _switches }; _store.Switches = _switches; _asleep = false; BindKeys(); Facts("facts");
    }
    void Save(Chosen look, string name)
    {
        name = new string([.. name.Where(c => !char.IsControl(c) && c is not ('<' or '>'))]).Trim(); if (name.Length is < 1 or > 30) { Tell("refused"); return; } var state = Looks.Mine.FirstOrDefault(l => l.Id == look.Id) is { } old ? old.State with { Tunes = Merge(old.State.Tunes, look.Tunes) } : look;
        string id = "look-" + Guid.NewGuid().ToString("N")[..8]; _store.Looks = [.. Looks.Mine, new(id, name, state)]; _store.Load(_engine); Facts("saved", id);
    }
    static Dictionary<string, JsonElement> Merge(Dictionary<string, JsonElement> a, Dictionary<string, JsonElement> b) { var all = new Dictionary<string, JsonElement>(a); foreach (var (k, v) in b) all[k] = v; return all; }
    void Delete(string id) { if (Looks.Mine.FirstOrDefault(l => l.Id == id) is not { } gone) { Tell("refused"); return; } _desk.Resolve(c => c.Id != id ? c : gone.State with { Tunes = Merge(gone.State.Tunes, c.Tunes) }); _store.Looks = [.. Looks.Mine.Where(l => l.Id != id)]; _store.Load(_engine); Facts("facts"); }
    void Remove(string id)
    {
        if (Looks.Pictures.FirstOrDefault(p => p.Id == id && id is not ("own" or Looks.Engine)) is not { } gone || _look.Wall == id) { Tell("refused"); return; } bool Uses(Chosen c) => c.Tunes.TryGetValue("wall", out var w) && w.GetString() == id; if (Looks.Mine.Any(l => Uses(l.State))) { Tell("refused"); return; }
        _desk.Resolve(c => Uses(c) ? c with { Tunes = c.Tunes.Where(t => t.Key != "wall").ToDictionary() } : c); _store.ChangePictures(all => all.RemoveAll(p => p.Id == id)); try { File.Delete(gone.File); File.Delete(Path.Combine(_store.PicturesFolder, id + "-small.jpg")); } catch (IOException oops) { Log.Quiet(oops); } _store.Load(_engine); Facts("facts");
    }

    // ---- what the window knows

    static string Hex(uint c) => "#" + c.ToString("x6", CultureInfo.InvariantCulture); static string Rgb(uint c) => $"{c >> 16} {c >> 8 & 255} {c & 255}";
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Card { public int Size; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Text; public int Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Id, Key; } [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string? no, uint i, ref Card c, uint flags);
    /// <summary>No graphics card draws the screen: a virtual machine, or a remote session. Then everything that moves costs the processor a lot.</summary>
    static bool Weak { get { bool any = false; for (uint i = 0; ; i++) { var c = new Card { Size = Marshal.SizeOf<Card>() }; if (!EnumDisplayDevices(null, i, ref c, 0)) return any; if ((c.Flags & 1) == 0) continue; any = new[] { "Basic", "Hyper-V", "Remote" }.Any(c.Text.Contains); if (!any) return false; } } }
    [StructLayout(LayoutKind.Sequential)] struct MemoryStatus { public uint Size, Load; public ulong All, Free, A, B, C, D, E; } [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus m);
    /// <summary>The state together with everything the window has to know about this PC.</summary>
    void Facts(string why, string? id = null)
    {
        _engineThere = MovingWallpaper.There; var memory = new MemoryStatus { Size = 64 }; GlobalMemoryStatusEx(ref memory); string Small(Wall w) { string f = w.Id is "own" or Looks.Engine ? w.File : Path.Combine(_store.PicturesFolder, w.Id + "-small.jpg"); return File.Exists(f) ? Path.GetFileName(f) + "?" + File.GetLastWriteTimeUtc(f).Ticks / 10000000 : ""; }
        Send(why, new
        {
            pc = new { memoryGB = (int)Math.Round(memory.All / 1073741824.0), screens = Bars.Bars.Screens(), engine = _engineThere, engineOwn = _moving.Own, engineRuns = MovingWallpaper.Runs, terminal = Terminal.There, weak = Weak, layer = Canvas.CanvasView.IconsCanMove },
            own = new { accent = Hex(Looks.Own.Accent), dark = Looks.Own.Dark, glass = Looks.Own.Glass, motion = Looks.Own.Motion ? "soft" : "off" },
            walls = Looks.Pictures.Select(w => new { id = w.Id, name = w.Name, accent = Hex(w.Accent), on = Hex(w.On), tint = Rgb(w.Tint), ground = Hex(w.Ground), veil = w.Veil, src = Small(w) }), mine = Looks.Mine,
            app = new { real = _switches.Real, autostart = Autostart.On, icon = Shortcut.On, endless = _switches.Endless, beside = _switches.Beside, together = _switches.Together, dots = _switches.Dots, icons = _switches.Icons, range = _switches.Range, barShow = _switches.BarShow, dockShow = _switches.DockShow, barOn = _switches.BarOn, dockOn = _switches.DockOn, openKey = _switches.OpenKey, homeKey = _switches.HomeKey, snapKey = _switches.SnapKey, canvasKey = _switches.CanvasKey, launcherKey = _switches.LauncherKey, flyKeys = _switches.FlyKeys, reportKey = _switches.ReportKey, taken = _taken, version = typeof(JarvisApp).Assembly.GetName().Version?.ToString(3), folder = AppContext.BaseDirectory.TrimEnd('\\') }, changes = _changes, refused = _refused, id
        });
    }
    void Tell(string why, List<Line>? plan = null) => Send(why, null, plan);
    void Send(string why, object? facts, List<Line>? plan = null) { _bars.Present = _desk.KeepLeft > 0; Hub.Tell(Hub.Window, JsonSerializer.Serialize(new { why, state = new { active = _desk.Active, before = _desk.Before, keepLeft = _desk.KeepLeft, history = _desk.History, practice = Practice, changing = _changing }, facts, plan }, Json)); }

    // ---- the end

    /// <summary>Windows is about to end. No helper can start any more. Without us at the next start, the taskbar must be where it always was.</summary>
    void SessionEnds() { _ending = true; _canvas.SessionEnds(); try { File.Delete(Running); } catch (IOException e) { Log.Quiet(e); } if (_desk.KeepLeft > 0) _desk.Revert(); if (_hidden || Autostart.On && !Practice) return; foreach (var was in _engine.Originals) if (was.Id == "taskbarHides") Live.Write(was); else if (was.Id == "taskbarBlinks") Reg.Write(was); }

    public void Dispose()
    {
        _ending = true; bool change = _changer.Busy || _engine.Originals.Count > 0; if (_desk.KeepLeft > 0) _desk.Revert(); Hub.Tell(Hub.Window, "close"); _canvas.Dispose(); _bars.Dispose(); _paint.Dispose(); _watch?.Dispose(); if (!(_hidden && Live.Os is WindowsItself) && _moving.Own && _moving.Touched) _moving.Tell("play"); _changer.Close();
        if (change) try { _store.Write("order.json", new Order(Practice ? Chosen.MyWindows : _desk.Active, false, false, false, _walls)); Changer.Start(_folder).Dispose(); } catch (Exception e) { Log.Error("At the end", e); }          // the Windows taskbar comes back, colors and picture of a kept look stay
        _tray.Dispose(); for (int i = 1; i <= 10; i++) UnregisterHotKey(_hub.Hwnd, i); Self(); Log.Write("End, as it should be"); try { File.Delete(Running); } catch (IOException e) { Log.Quiet(e); }
    }
}
