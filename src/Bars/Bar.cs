using System.Globalization;
using System.Runtime.InteropServices;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Bars;

/// <summary>What is on the bar and what a click does. Sound, network and notifications open Windows' own panels, so nothing is built twice.</summary>
sealed class Bar : IDisposable
{
    [StructLayout(LayoutKind.Sequential)] struct MemoryStatus { public uint Size, Load; public ulong All, Free, A, B, C, D, E; } [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus m);
    const uint Ink1 = 0xFFF1F3F0, Soft = 0xD1F1F3F0, Warm = 0xFFFFB59C; const ushort Win = 0x5B, Ctrl = 0x11;
    static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-GB");

    readonly Bars _all; readonly Stage _at; readonly Shared _facts; readonly List<Strip> _strips = []; readonly Sound _sound; readonly Net _net; readonly Desktops? _desks; readonly Media? _media; readonly Load? _load; Picture? _cover; byte[]? _coverOf; string _title = ""; readonly Strip _main; readonly Part _power = null!; (List<(Canvas.Layout.Rect Place, bool Front)> Windows, Canvas.Layout.Rect View)? _map; string _mapOf = "";

    float U(double n) => (float)(n * _at.Unit); Font F(double size, int weight = 400) => new(size > 18 ? "Segoe UI Variable Display" : "Segoe UI Variable Text", weight, MathF.Round(U(size)));
    static string Time => DateTime.Now.ToString("HH:mm", English);

    public Bar(Bars all, Stage at, Shared facts)
    {
        (_all, _at, _facts, _sound, _net, _desks, _media, _load) = (all, at, facts, facts.Sound, facts.Net, facts.Desks, facts.Media, facts.Load); string kind = all.Style.Bar; bool strip = kind == "strip", corners = kind == "corners";
        var clock = new Part { Width = () => Ink.Measure("00:00", F(21, 700)) + U(7) + MathF.Max(Ink.Measure(Day, F(11.5)), Ink.Measure(Date, F(11.5))), Tip = () => DateTime.Now.ToString("dddd d MMMM yyyy", English), Click = () => Keys.Press(Win, 'N'), Draw = (p, x, y, _) => { float w = Ink.Measure("00:00", F(21, 700)); p.Text(Time, F(21, 700), Box.At(x, y - U(16), w + 4, U(31)), Ink1); p.Text(Day, F(11.5), Box.At(x + w + U(7), y - U(14.6), U(120), U(15)), Soft); p.Text(Date, F(11.5), Box.At(x + w + U(7), y - U(.8), U(120), U(15)), Soft); } };
        var net = Icon(() => _net.Link switch { Link.Wifi => "wifi", Link.Cable => "cable", _ => "offline" }, () => _net.Link switch { Link.Wifi => "Wi-Fi", Link.Cable => "Network cable", _ => "No network" }, () => Apps.Start(_net.Link == Link.Cable ? "ms-settings:network" : "ms-availablenetworks:"));
        var volume = Number(() => !_sound.Available || _sound.Muted ? "mute" : _sound.Volume < 34 ? "quiet" : "volume", () => _sound.Volume.ToString(English), "88", () => !_sound.Available ? "No sound output" : _sound.Muted ? "Sound is off. Middle click: on" : "Sound. Wheel: louder, quieter. Middle click: off", () => Keys.Press(Ctrl, Win, 'V')); volume.Wheel = _sound.Change; volume.Middle = _sound.ToggleMute;
        var cpu = Number(() => "cpu", () => _load?.Percent + "%", "88%", () => "Processor. Click: Task Manager", () => Apps.Start("taskmgr.exe")); var tray = Icon(() => "down", () => "Windows taskbar with its small icons", () => Keys.Press(Win, 'B'));
        _power = Icon(() => "power", () => "Lock, sleep, shut down", Power, Warm);

        _map = all.Map(at.Monitor); var ground = new Part { Plain = true, There = () => _map != null, Width = () => U(48), Tip = () => "Your desktop. Click: all windows. Wheel: zoom", Click = all.AllWindows, Draw = Map };

        if (corners) { Add(new(all, at, Shape.Pill, Side.Left, [clock])); Add(_main = new(all, at, Shape.Pill, Side.Right, [net, volume, _power])); }
        else if (strip)
        {
            var spaces = Enumerable.Range(0, 9).Select(i => new Part { Gap = 4, Plain = true, There = () => i < _desks!.Count && (_map == null || _desks.Count > 1), Width = () => U(26), Tip = () => i == _desks!.Current ? "All windows" : "Desktop " + (i + 1), Click = () => Space(i), Draw = (p, x, y, over) => { bool on = i == _desks!.Current; var b = Box.At(x, y - U(11), U(26), U(22)); if (on || over) p.Fill(b, 0, on ? 0xFF000000 | all.Style.Accent : 0x22FFFFFF); p.Text((i + 1).ToString(English), F(13, on ? 600 : 400), b, on ? 0xFF000000 | all.Style.On : Soft, Side.Middle); } }).ToList();
            var title = new Part { Plain = true, There = () => _title.Length > 0, Width = () => MathF.Min(Ink.Measure(_title, F(14)) + 2, at.Screen.Width * .4f), Draw = (p, x, y, _) => p.Text(_title, F(14), Box.At(x, y - U(12), MathF.Min(Ink.Measure(_title, F(14)) + 2, at.Screen.Width * .4f), U(24)), Soft) };
            var memory = Number(() => "memory", () => Memory, "88.8 GB", () => "Memory in use. Click: Task Manager", () => Apps.Start("taskmgr.exe")); var time = new Part { Width = () => Ink.Measure("00:00", F(16, 700)), Tip = clock.Tip, Click = clock.Click, Draw = (p, x, y, _) => p.Text(Time, F(16, 700), Box.At(x, y - U(13), U(90), U(25)), Ink1) };
            Add(_main = new(all, at, Shape.Full, Side.Middle, [.. spaces, ground], [title], [cpu, memory, tray, net, volume, time, _power]));
        }
        else
        {
            var dots = Enumerable.Range(0, 9).Select(i => new Part { Gap = i == 0 ? 20 : 8, Plain = true, There = () => i < _desks!.Count && (_map == null || _desks.Count > 1), Width = () => U(i == _desks!.Current ? 28 : 9), Tip = () => i == _desks!.Current ? "All windows" : "Desktop " + (i + 1), Click = () => Space(i), Wheel = Turn, Draw = (p, x, y, over) => { bool on = i == _desks!.Current; float d = U(9); p.Fill(Box.At(x, y - d / 2, on ? U(28) : d, d), d / 2, on ? 0xFF000000 | (over ? Menu.Mix(all.Style.Accent, 0xFFFFFF, .3) : all.Style.Accent) : over ? 0xB0FFFFFF : 0x52FFFFFF); } });
            var song = new Part { There = () => facts.Song, Width = () => U(33) + MathF.Min(Ink.Measure(_media!.Title, F(14)) + 2, U(170)), Tip = () => (_media!.Artist.Length > 0 ? _media.Title + "  ·  " + _media.Artist : _media.Title) + (_media.Playing ? "  (click: pause)" : "  (click: play)"), Click = () => _media!.PlayPause(), Middle = () => _media!.Next(), Draw = Song };
            Add(_main = new(all, at, Shape.Island, Side.Middle, [Icon(() => "sliders", () => "Jarvis Desktop", all.OpenWindow), Icon(() => "search", () => "Search and start", () => all.Launch(at)), clock, .. dots, ground, song, tray, Icon(() => "bluetooth", () => "Bluetooth", () => Apps.Start("ms-settings:bluetooth"), there: () => facts.Bluetooth), cpu, Icon(() => "bell", () => "Notifications", () => Keys.Press(Win, 'N')), net, volume, _power]));
        }
        Refresh(); void Add(Strip s) => _strips.Add(s);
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

    /// <summary>The ground as a small map: every window as a plate, the one in front in the accent color, and a frame around the part that is in view.</summary>
    void Map(Paper p, float x, float y, bool over)
    {
        if (_map is not { } m) return; var v = m.View; double l = v.X, t = v.Y, r = v.Right, b = v.Bottom; foreach (var (w, _) in m.Windows) (l, t, r, b) = (Math.Min(l, w.X), Math.Min(t, w.Y), Math.Max(r, w.Right), Math.Max(b, w.Bottom));
        double k = Math.Min(Math.Min(U(48) / (r - l), U(24) / (b - t)), U(27) / v.Width), ox = x + U(24) - (l + r) / 2 * k, oy = y - (t + b) / 2 * k; Box At(Canvas.Layout.Rect w) => new((float)(ox + w.X * k), (float)(oy + w.Y * k), (float)Math.Max(ox + w.Right * k, ox + w.X * k + 2), (float)Math.Max(oy + w.Bottom * k, oy + w.Y * k + 2));
        foreach (var (w, front) in Enumerable.Reverse(m.Windows)) p.Fill(At(w), U(1.5), front ? 0xFF000000 | _all.Style.Accent : 0x80FFFFFF); p.Line(At(v), U(2.5), MathF.Max(1, U(1.1)), over ? 0xFFFFFFFF : 0xA0FFFFFF);
    }
    /// <summary>Windows have come, gone or moved: is the map still right?</summary>
    public void Look() { var now = _all.Map(_at.Monitor); string of = now is { } m ? string.Join(' ', m.Windows) + m.View : ""; if (of == _mapOf) return; _map = now; _mapOf = of; Refresh(); }

    void Space(int i) { if (i == _desks!.Current) _all.AllWindows(); else _desks.Go(i); }
    void Turn(int steps) => _desks!.Go(_desks.Current - Math.Sign(steps));
    void Power() => _all.Ask(_at, _main.Spot(_power), false, null, new("lock", "Lock", () => _all.Command("lock")), new("moon", "Sleep", () => _all.Command("sleep")), new("leave", "Sign out", () => _all.Command("signout"), true), new("refresh", "Restart", () => _all.Command("restart"), true), new("power", "Shut down", () => _all.Command("off"), true));

    public void Title(string t) { if (t == _title || _all.Style.Bar != "strip") return; _title = t; Refresh(); }
    public void Refresh() { foreach (var s in _strips) s.Refresh(); }
    public void ForgetGlass() { foreach (var s in _strips) s.ForgetGlass(); }
    public void Come(bool wanted) { foreach (var s in _strips) s.Come(wanted); }
    public IEnumerable<Sheet> Sheets => _strips;
    public void Dispose() { foreach (var s in _strips) s.Dispose(); _cover?.Dispose(); }
}
