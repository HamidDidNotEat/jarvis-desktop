using JarvisDesktop.Canvas;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Bars;

/// <summary>The dock: the apps the user has chosen (at first those of the Windows taskbar), then everything else that is open. Floating at the bottom, or along the left side.</summary>
sealed class Dock(Bars all, Stage at, bool side) : Sheet(side ? -1 : 0, side ? 0 : 1)
{
    sealed class Item(AppEntry app, bool pinned) { public readonly AppEntry App = app; public readonly bool Pinned = pinned; public List<nint> Windows = []; public bool Active, Calls; public double Hop = -1; public Box Place; }
    readonly List<Item> _items = []; readonly Dictionary<nint, AppEntry?> _owners = []; Item? _over, _down; Picture? _glass; Box _glassAt; (int, int, int, int, uint)? _glassOf; double _small = 1; nint _front; bool _hopping, _logged;
    (Item Item, int At)? _hold; bool _pulled;
    float U(double n) => (float)(n * at.Unit * _small); int IconSize => (int)MathF.Round(U(37)); protected override int Margin => side ? 0 : (int)U(12);
    public int Count => _items.Count; public int Open => _items.Count(i => i.Windows.Count > 0); public bool Ready => _items.All(i => all.Icons.Get(i.App.Target, IconSize) != null);

    public void Pins(List<AppEntry> pins) { _items.Clear(); _items.AddRange(pins.Select(p => new Item(p, true))); _over = _down = null; }

    /// <summary>Which windows are open, and which one is in front. The first window of an app is the one used last.</summary>
    public void Update(List<DesktopWindow> windows, nint front)
    {
        foreach (var gone in _owners.Keys.Where(h => !windows.Any(w => w.Handle == h)).ToList()) _owners.Remove(gone);
        var before = _items.Select(i => (i.App, i.Windows.Count, i.Active, i.Calls)).ToList(); foreach (var i in _items) i.Windows = [];
        foreach (var w in windows)
        {
            if (!_owners.TryGetValue(w.Handle, out var app)) _owners[w.Handle] = app = Apps.Of(w.Handle, w.Title); if (app == null) continue;
            var item = _items.FirstOrDefault(i => Apps.Same(i.App, app)); if (item == null) _items.Add(item = new(app, false)); item.Windows.Add(w.Handle);
        }
        _items.RemoveAll(i => !i.Pinned && i.Windows.Count == 0); if (front != 0) _front = front;
        foreach (var i in _items) { i.Active = i.Windows.Contains(front); if (i.Active || i.Windows.Count == 0) i.Calls = false; }
        if (Paper == null || !before.SequenceEqual(_items.Select(i => (i.App, i.Windows.Count, i.Active, i.Calls)))) Refresh();
    }
    /// <summary>A program wants to be seen (Windows would let its button blink).</summary>
    public void Call(nint window) { if (_items.FirstOrDefault(i => i.Windows.Contains(window)) is { Active: false, Calls: false } i) { i.Calls = true; Refresh(); } }

    public override void Refresh()
    {
        if (Sleeps()) return; var m = at.Screen; var work = at.Work; if (at.Foot != null) work.Bottom = at.Foot.Place.Bottom; else if (all.OwnEdge) work.Bottom = m.Bottom; int n = Math.Max(1, _items.Count); double room = side ? work.Height - 90 * at.Unit : m.Width * .86; _small = 1; _small = Math.Min(1, room / (n * U(side ? 54 : 60) + U(20)));
        int w, h, x, y;
        if (side) { x = m.Left; y = m.Top + (int)(at.Bar == null ? 0 : all.Style.Bar switch { "strip" => 34 * at.Unit, "corners" => 70 * at.Unit, _ => 0 }); w = (int)(60 * at.Unit); h = work.Bottom - y; for (int i = 0; i < _items.Count; i++) _items[i].Place = Box.At(0, U(10) + i * U(54), w, U(54)); }
        else { w = (int)(n * U(60) + U(20)); h = (int)U(69); x = m.Left + (m.Width - w) / 2; y = work.Bottom - (int)(12 * at.Unit) - h; for (int i = 0; i < _items.Count; i++) _items[i].Place = Box.At(U(10) + i * U(60), (h - U(58)) / 2, U(60), U(58)); }
        Show(new() { Left = x, Top = y, Right = x + w, Bottom = y + h }); if (!_logged) { _logged = true; Log.Write($"Dock: window created on screen {m.Left},{m.Top} {m.Width}x{m.Height}, rectangle {x},{y} {w}x{h}, scale {at.Unit * _small:0.00}"); } all.Icons.Fetch();
    }

    protected override void Paint(Paper p)
    {
        float r = side ? 0 : U(21), line = MathF.Max(1, MathF.Round(U(side ? 1.5 : 2))); var body = side ? new Box(-9, -9, p.Width, p.Height + 9) : Box.At(0, 0, p.Width, p.Height);
        if (all.Style.Glass && all.Glass != null) { var key = (Place.Left, Place.Top, p.Width, p.Height, all.Style.Tint); if (_glass == null || _glassOf != key) { _glass?.Dispose(); _glass = all.Glass.Piece(Place.Left, Place.Top, p.Width, p.Height, all.Style.Tint, out _glassAt); _glassOf = key; } p.Fill(body, r, _glass, _glassAt); }
        else p.Fill(body, r, 0xFF000000 | all.Style.Tint);
        p.Line(body, r, line, side ? 0x29FFFFFFu : 0x42FFFFFFu);
        foreach (var i in _items)
        {
            var b = i.Place; int size = IconSize; if (i.Active || i == _over) p.Fill(b.Inset(U(1)), side ? U(0) : U(13), i.Active ? 0x29FFFFFFu : 0x17FFFFFFu);
            float hop = i.Hop < 0 ? 0 : U(13) * MathF.Abs(MathF.Sin((float)(i.Hop * Math.PI / .32))) * MathF.Exp(-2.4f * (float)i.Hop), x = MathF.Round(b.CenterX - size / 2f), y = MathF.Round(b.CenterY - size / 2f - (side ? 0 : U(1)) - hop);
            if (all.Icons.Get(i.App.Target, size) is { } icon) p.Show(icon, Box.At(x, y, size, size), i == _down ? .7f : 1);
            else { p.Fill(Box.At(x, y, size, size), size * .24f, 0x26FFFFFF); p.Text(i.App.Name.Length > 0 ? i.App.Name[..1].ToUpperInvariant() : "?", new("Segoe UI Variable Display", 600, MathF.Round(size * .5f)), Box.At(x, y, size, size), 0xFFF1F3F0, Side.Middle); }
            if (i.Windows.Count == 0) continue; uint dot = i.Active || i.Calls ? 0xFF000000 | all.Style.Accent : 0xD9FFFFFF; float d = U(5);
            if (side) p.Fill(Box.At(0, b.CenterY - U(i.Active ? 12 : 4), U(4), U(i.Active ? 24 : 8)), 0, dot); else { float w = i.Active || i.Calls ? U(14) : d; p.Fill(Box.At(b.CenterX - w / 2, b.Bottom - U(1) - d, w, d), d / 2, dot); }
        }
    }
    public void ForgetGlass() { _glass?.Dispose(); _glass = null; }

    Item? At(int x, int y) => _items.FirstOrDefault(i => side ? y >= i.Place.Top && y < i.Place.Bottom : x >= i.Place.Left && x < i.Place.Right);
    protected override void MouseAt(int x, int y)
    {
        if (_hold is { } hold) { int now = side ? y : x; if (!_pulled && Math.Abs(now - hold.At) < U(9)) return; if (!_pulled) { _pulled = true; all.Tip(at, null, default, true); } int from = _items.IndexOf(hold.Item), to = Math.Clamp((int)((now - U(10)) / U(side ? 54 : 60)), 0, _items.Count - 1); if (from >= 0 && from != to) { _items.RemoveAt(from); _items.Insert(to, hold.Item); Refresh(); } return; }
        var i = At(x, y); if (i == _over) return; _over = i; Refresh(); all.Tip(at, i == null || all.MenuOpen ? null : i.App.Name, i == null ? default : Spot(i), true); }
    protected override void MouseLeft() { _over = _down = null; Refresh(); all.Tip(at, null, default, true); all.Soon(400); }
    /// <summary>An icon that is held and pulled changes its place.</summary>
    protected override void Pressed(bool down)
    {
        _down = down ? _over : null; if (down && _over is { } i) { GetCursorPos(out var p); _hold = (i, side ? p.Y - Place.Top : p.X - Place.Left); _pulled = false; if (!Hidden) SetCapture(Hwnd); } else if (_hold is { } hold) { _hold = null; if (!Hidden) ReleaseCapture(); if (_pulled) { int last = _items.FindLastIndex(i => i.Pinned && i != hold.Item); all.Choose([.. _items.Where((i, n) => i.Pinned || i == hold.Item && n <= last).Select(i => i.App)]); } } Refresh();
    }
    POINT Spot(Item i) => side ? new() { X = Place.Right + (int)U(14), Y = Place.Top + (int)i.Place.CenterY + (int)U(14) } : new() { X = Place.Left + (int)i.Place.CenterX, Y = Place.Top - (int)U(8) };

    protected override void Clicked(int button, int x, int y)
    {
        if (_pulled) { _pulled = false; return; } if (At(x, y) is not { } i) return; all.Tip(at, null, default, true);
        if (button == 1)
        {
            var lines = new List<Menu.Line> { new("plus", i.Windows.Count == 0 ? "Open" : "Open a new window", () => Start(i)) }; if (i.Windows.Count > 0) lines.Add(new("close", i.Windows.Count == 1 ? "Close" : $"Close all {i.Windows.Count} windows", () => { foreach (nint h in i.Windows) PostMessage(h, 0x10, 0, 0); }));
            lines.Add(i.Pinned ? new("minus", "Take out of the dock", () => all.Choose([.. all.Chosen.Where(a => !Apps.Same(a, i.App))])) : new("dock", "Keep in the dock", () => all.Choose([.. all.Chosen, i.App]))); lines.Add(new("sliders", "Choose the apps", () => all.OpenPage("apps")));
            all.Ask(at, Spot(i), true, i.App.Name, [.. lines]); return;
        }
        if (button == 2 || i.Windows.Count == 0) { Log.Write($"Dock: click start {Path.GetFileName(i.App.Target)}"); Start(i); return; }
        if (all.FlyTo(i.Windows[0])) { Log.Write($"Dock: click brought {Path.GetFileName(i.App.Target)} into canvas view"); return; } if (i.Active && i.Windows.Count == 1) { bool ok = ShowWindowAsync(i.Windows[0], 6); Log.Write($"Dock: click minimized {Path.GetFileName(i.App.Target)}, result {ok}"); return; }                                         // like the Windows taskbar: a click on the app in front puts it away
        nint to = i.Active ? i.Windows[^1] : i.Windows[0]; if (IsIconic(to)) ShowWindowAsync(to, 9); bool front = Hidden || SetForegroundWindow(to); Log.Write($"Dock: click brought {Path.GetFileName(i.App.Target)} to front, result {front}");   // more than one window: each click takes the next one
    }
    void Start(Item i)
    {
        string target = i.App.Target.Length > 0 ? i.App.Target : i.App.Exe ?? ""; if (Hidden) { Bars.Report("Would start " + target.Length + " letters"); return; }
        Apps.Start(target); Log.Write($"Dock: start requested for {Path.GetFileName(target)}"); if (Response <= 0) return;
        i.Hop = 0; if (!_hopping) { _hopping = true; Frames.Add(Jump); Bars.Wake(); }                                                       // one small jump: "I heard you", because some programs need a moment
    }
    bool Jump(double dt) { bool any = false; foreach (var i in _items) if (i.Hop >= 0) { i.Hop += dt; if (i.Hop > .96) i.Hop = -1; else any = true; } Refresh(); if (!any) _hopping = false; return any; }
    public override void Dispose() { Log.Write($"Dock: window removed, rectangle {Place.Left},{Place.Top} {Place.Width}x{Place.Height}, scale {at.Unit * _small:0.00}"); Frames.Forget(Jump); base.Dispose(); _glass?.Dispose(); _glass = null; }
}
