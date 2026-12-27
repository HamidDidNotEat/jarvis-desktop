using System.Globalization;
using System.Runtime.InteropServices;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Bars;

/// <summary>What is on the bar and what a click does. Sound, network and notifications open Windows' own panels, so nothing is built twice.</summary>
sealed class Bar : IDisposable
{
    [DllImport("user32.dll")] static extern bool LockWorkStation(); [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
    [DllImport("bthprops.cpl")] static extern nint BluetoothFindFirstRadio(ref int size, out nint radio); [DllImport("bthprops.cpl")] static extern bool BluetoothFindRadioClose(nint search); [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
    [StructLayout(LayoutKind.Sequential)] struct MemoryStatus { public uint Size, Load; public ulong All, Free, A, B, C, D, E; } [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus m);
    const uint Ink1 = 0xFFF1F3F0, Soft = 0xD1F1F3F0, Warm = 0xFFFFB59C; const ushort Win = 0x5B, Ctrl = 0x11;
    static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-GB");

    readonly Bars _all; readonly List<Strip> _strips = []; readonly Sound _sound; readonly Net _net; readonly Desktops? _desks; readonly Media? _media; readonly Load? _load; Picture? _cover; byte[]? _coverOf; DateTime _played; bool _bluetooth; string _title = ""; readonly Strip _main; readonly Part _power = null!; int _minute = -1;

    float U(double n) => (float)(n * _all.Unit); Font F(double size, int weight = 400) => new(size > 18 ? "Segoe UI Variable Display" : "Segoe UI Variable Text", weight, MathF.Round(U(size)));
    static string Time => DateTime.Now.ToString("HH:mm", English);

    public Bar(Bars all)
    {
        _all = all; _sound = new(News); _net = new(News); string kind = all.Style.Bar; bool strip = kind == "strip", corners = kind == "corners"; if (!corners) { _desks = new(News); _load = new(); } if (kind == "island") _media = new(News);
        var clock = new Part { Width = () => Ink.Measure("00:00", F(21, 700)) + U(7) + MathF.Max(Ink.Measure(Day, F(11.5)), Ink.Measure(Date, F(11.5))), Tip = () => DateTime.Now.ToString("dddd d MMMM yyyy", English), Click = () => Keys.Press(Win, 'N'), Draw = (p, x, y, _) => { float w = Ink.Measure("00:00", F(21, 700)); p.Text(Time, F(21, 700), Box.At(x, y - U(16), w + 4, U(31)), Ink1); p.Text(Day, F(11.5), Box.At(x + w + U(7), y - U(14.6), U(120), U(15)), Soft); p.Text(Date, F(11.5), Box.At(x + w + U(7), y - U(.8), U(120), U(15)), Soft); } };
        var net = Icon(() => _net.Link switch { Link.Wifi => "wifi", Link.Cable => "cable", _ => "offline" }, () => _net.Link switch { Link.Wifi => "Wi-Fi", Link.Cable => "Network cable", _ => "No network" }, () => Apps.Start(_net.Link == Link.Cable ? "ms-settings:network" : "ms-availablenetworks:"));
        var volume = Number(() => !_sound.Available || _sound.Muted ? "mute" : _sound.Volume < 34 ? "quiet" : "volume", () => _sound.Volume.ToString(English), "88", () => !_sound.Available ? "No sound output" : _sound.Muted ? "Sound is off. Middle click: on" : "Sound. Wheel: louder, quieter. Middle click: off", () => Keys.Press(Ctrl, Win, 'V')); volume.Wheel = _sound.Change; volume.Middle = _sound.ToggleMute;
        var cpu = Number(() => "cpu", () => _load?.Percent + "%", "88%", () => "Processor. Click: Task Manager", () => Apps.Start("taskmgr.exe")); var tray = Icon(() => "down", () => "Windows taskbar with its small icons", () => Keys.Press(Win, 'B'));
        _power = Icon(() => "power", () => "Lock, sleep, shut down", Power, Warm);

        if (corners) { Add(new(all, Shape.Pill, Side.Left, [clock])); Add(_main = new(all, Shape.Pill, Side.Right, [net, volume, _power])); }
        else if (strip)
        {
            var spaces = Enumerable.Range(0, 9).Select(i => new Part { Gap = 4, Plain = true, There = () => i < _desks!.Count, Width = () => U(26), Tip = () => i == _desks!.Current ? "All windows" : "Desktop " + (i + 1), Click = () => Space(i), Draw = (p, x, y, over) => { bool on = i == _desks!.Current; var b = Box.At(x, y - U(11), U(26), U(22)); if (on || over) p.Fill(b, 0, on ? 0xFF000000 | all.Style.Accent : 0x22FFFFFF); p.Text((i + 1).ToString(English), F(13, on ? 600 : 400), b, on ? 0xFF000000 | all.Style.On : Soft, Side.Middle); } }).ToList();
            var title = new Part { Plain = true, There = () => _title.Length > 0, Width = () => MathF.Min(Ink.Measure(_title, F(14)) + 2, all.Screen.Width * .4f), Draw = (p, x, y, _) => p.Text(_title, F(14), Box.At(x, y - U(12), MathF.Min(Ink.Measure(_title, F(14)) + 2, all.Screen.Width * .4f), U(24)), Soft) };
            var memory = Number(() => "memory", () => Memory, "88.8 GB", () => "Memory in use. Click: Task Manager", () => Apps.Start("taskmgr.exe")); var time = new Part { Width = () => Ink.Measure("00:00", F(16, 700)), Tip = clock.Tip, Click = clock.Click, Draw = (p, x, y, _) => p.Text(Time, F(16, 700), Box.At(x, y - U(13), U(90), U(25)), Ink1) };
            Add(_main = new(all, Shape.Full, Side.Middle, spaces, [title], [cpu, memory, tray, net, volume, time, _power]));
        }
        else
        {
            var dots = Enumerable.Range(0, 9).Select(i => new Part { Gap = i == 0 ? 20 : 8, Plain = true, There = () => i < _desks!.Count, Width = () => U(i == _desks!.Current ? 28 : 9), Tip = () => i == _desks!.Current ? "All windows" : "Desktop " + (i + 1), Click = () => Space(i), Wheel = Turn, Draw = (p, x, y, over) => { bool on = i == _desks!.Current; float d = U(9); p.Fill(Box.At(x, y - d / 2, on ? U(28) : d, d), d / 2, on ? 0xFF000000 | (over ? Menu.Mix(all.Style.Accent, 0xFFFFFF, .3) : all.Style.Accent) : over ? 0xB0FFFFFF : 0x52FFFFFF); } });
            var song = new Part { There = () => _media!.Title.Length > 0 && (_media.Playing || DateTime.UtcNow - _played < TimeSpan.FromMinutes(1)), Width = () => U(33) + MathF.Min(Ink.Measure(_media!.Title, F(14)) + 2, U(170)), Tip = () => (_media!.Artist.Length > 0 ? _media.Title + "  ·  " + _media.Artist : _media.Title) + (_media.Playing ? "  (click: pause)" : "  (click: play)"), Click = () => _media!.PlayPause(), Middle = () => _media!.Next(), Draw = Song };
            Add(_main = new(all, Shape.Island, Side.Middle, [Icon(() => "sliders", () => "Jarvis Desktop", all.OpenWindow), Icon(() => "search", () => "Search", () => Keys.Press(Win, 'S')), clock, .. dots, song, tray, Icon(() => "bluetooth", () => "Bluetooth", () => Apps.Start("ms-settings:bluetooth"), there: () => _bluetooth), cpu, Icon(() => "bell", () => "Notifications", () => Keys.Press(Win, 'N')), net, volume, _power]));
        }
        Tick(); void Add(Strip s) => _strips.Add(s);
    }

    static string Day => DateTime.Now.ToString("dddd", English); static string Date => DateTime.Now.ToString("d MMM", English);
    static string Memory { get { var m = new MemoryStatus { Size = 64 }; GlobalMemoryStatusEx(ref m); return ((m.All - m.Free) / 1073741824.0).ToString("0.0", English) + " GB"; } }
    Part Icon(Func<string> icon, Func<string> tip, Action click, uint color = Ink1, Func<bool>? there = null) => new() { There = there ?? (() => true), Width = () => U(19), Tip = tip, Click = click, Draw = (p, x, y, _) => p.Icon(icon(), x, y - U(9.5), U(19), color) };
    /// <summary>An icon with a number. The room for the number stays the same, so that the bar does not twitch with every new value.</summary>
    Part Number(Func<string> icon, Func<string> text, string room, Func<string> tip, Action click) => new() { Width = () => U(26) + MathF.Max(Ink.Measure(room, F(14)), Ink.Measure(text(), F(14))), Tip = tip, Click = click, Draw = (p, x, y, _) => { p.Icon(icon(), x, y - U(9.5), U(19), Ink1); p.Text(text(), F(14), Box.At(x + U(26), y - U(12), U(90), U(24)), Ink1); } };
    void Song(Paper p, float x, float y, bool over)
    {
        int size = (int)U(25); if (_media!.Cover != _coverOf) { _cover?.Dispose(); _coverOf = _media.Cover; _cover = _coverOf == null ? null : Picture.Square(_coverOf, size); }
        var b = Box.At(MathF.Round(x), MathF.Round(y - size / 2f), size, size); if (_cover != null) p.Fill(b, size / 2f, _cover, b); else p.Fill(b, size / 2f, 0xFF000000 | _all.Style.Accent);
        if (over || !_media.Playing) { p.Fill(b, size / 2f, 0x99000000); p.Icon(_media.Playing ? "pause" : "play", b.CenterX - U(8), b.CenterY - U(8), U(16), Ink1); }
        p.Text(_media.Title, F(14), Box.At(x + U(33), y - U(12), MathF.Min(Ink.Measure(_media.Title, F(14)) + 2, U(170)), U(24)), Ink1);
    }

    void Space(int i) { if (i == _desks!.Current) _all.AllWindows(); else _desks.Go(i); }
    void Turn(int steps) => _desks!.Go(_desks.Current - Math.Sign(steps));
    void Power() => _all.Ask(_main.Spot(_power), false, null, new("lock", "Lock", () => LockWorkStation()), new("moon", "Sleep", () => SetSuspendState(false, false, false)), new("leave", "Sign out", () => Apps.Start("shutdown.exe", "/l"), true), new("refresh", "Restart", () => Apps.Start("shutdown.exe", "/r /t 0"), true), new("power", "Shut down", () => Apps.Start("shutdown.exe", "/s /hybrid /t 0"), true));

    /// <summary>Something has changed: sound, network, music, desktops. Comes from any thread.</summary>
    void News() => Bars.OnMain(() => { if (_media?.Playing == true) _played = DateTime.UtcNow; Refresh(); });
    public void Title(string t) { if (t == _title || _all.Style.Bar != "strip") return; _title = t; Refresh(); }
    /// <summary>Every 2 seconds, or once per minute when there is no processor number. Returns the milliseconds until the next time.</summary>
    public uint Tick()
    {
        var now = DateTime.Now; bool draw = _load?.Read() == true; if (now.Minute != _minute) { _minute = now.Minute; draw = true; int size = 4; nint search = BluetoothFindFirstRadio(ref size, out nint radio); _bluetooth = search != 0; if (search != 0) { CloseHandle(radio); BluetoothFindRadioClose(search); } _media?.Retry(); }
        if (draw) Refresh(); double minute = (60 - now.Second) * 1000 - now.Millisecond + 15; return (uint)Math.Max(20, _load != null ? Math.Min(2000, minute) : minute);
    }
    public void Refresh() { foreach (var s in _strips) s.Refresh(); }
    public void ForgetGlass() { foreach (var s in _strips) s.ForgetGlass(); }
    public void Come(bool wanted) { foreach (var s in _strips) s.Come(wanted); }
    public IEnumerable<Sheet> Sheets => _strips;
    public void Dispose() { foreach (var s in _strips) s.Dispose(); _sound.Dispose(); _net.Dispose(); _desks?.Dispose(); _media?.Dispose(); _cover?.Dispose(); }
}
