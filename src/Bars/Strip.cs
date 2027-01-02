using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Bars;

/// <summary>How the bar and the dock look. Colors are 0xRRGGBB. Response = how long a movement takes, 0 = none.</summary>
public sealed record Style(string Bar, string Dock, bool Glass, uint Accent, uint On, uint Tint, double Response)
{
    /// <summary>On which screens: "all", "main", or their numbers from left to right, like "1,3".</summary>
    public string BarOn { get; init; } = "all"; public string DockOn { get; init; } = "main";
    /// <summary>"always": it has a strip of its own, windows end next to it. "room": it leaves when a window needs its place. "edge": only there while the mouse is at the edge.</summary>
    public string BarShow { get; init; } = "room"; public string DockShow { get; init; } = "room";
    internal static bool Here(string on, Stage s, List<Stage> all) => on switch { "all" => true, "main" => s.Main, _ => on.Split(',').Contains((all.Count(o => o.Screen.Left < s.Screen.Left) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)) };
    public bool Empty => Bar == "taskbar" && Dock == "none";
}

/// <summary>One thing on the bar: an icon, the clock, a number.</summary>
sealed class Part
{
    /// <summary>Distance to the part before, in units of the design (1 unit = 1 pixel on a screen that is 1920 wide).</summary>
    public float Gap = 20; public Func<bool> There = () => true; public required Func<float> Width;
    /// <summary>Gets the paper, the left edge, the middle of the height, and whether the mouse is on it.</summary>
    public required Action<Paper, float, float, bool> Draw;
    public Func<string>? Tip; public Action? Click, Middle; public Action<int>? Wheel; public bool Plain;
    public Box Place;
}

enum Shape { Island, Full, Pill }

/// <summary>A piece of the bar: the island in the middle of the top edge, the bar over the full width, or one of the two pills in the corners.</summary>
sealed class Strip(Bars all, Stage at, Shape shape, Side side, List<Part> left, List<Part>? middle = null, List<Part>? right = null) : Sheet(0, -1)
{
    readonly Part[] _parts = [.. left, .. middle ?? [], .. right ?? []]; Part? _over; Picture? _glass; Box _glassAt; (int, int, int, int, uint)? _glassOf; bool _logged;
    float U(double n) => (float)(n * at.Unit); int Pad => (int)MathF.Round(U(shape == Shape.Island ? 22 : shape == Shape.Pill ? 18 : 14));
    protected override int Margin => shape == Shape.Pill ? (int)U(14) : 0;

    /// <summary>Puts all parts at their place and draws them again.</summary>
    public override void Refresh()
    {
        if (Sleeps()) return; var m = at.Screen; int h = (int)MathF.Round(U(shape == Shape.Full ? 34 : 42)); float Row(List<Part> parts, float x) { bool first = true; foreach (var p in parts) { if (!p.There()) { p.Place = default; continue; } if (!first) x += U(p.Gap); first = false; float w = p.Width(); p.Place = Box.At(x, 0, w, h); x += w; } return x; }
        float end = Row(left, Pad); int width = shape == Shape.Full ? m.Width : (int)MathF.Ceiling(end) + Pad;
        if (middle != null) { float w = Row(middle, 0); Row(middle, (width - w) / 2); } if (right != null) { float w = Row(right, 0); Row(right, width - Pad - w); }
        int gap = (int)MathF.Round(U(14)), x = shape == Shape.Full ? m.Left : side == Side.Middle ? m.Left + (m.Width - width) / 2 : side == Side.Left ? m.Left + gap : m.Right - gap - width, y = shape == Shape.Pill ? m.Top + (int)MathF.Round(U(7)) : m.Top;
        Show(new() { Left = x, Top = y, Right = x + width, Bottom = y + h }); if (!_logged) { _logged = true; Log.Write($"Bar: window created on screen {m.Left},{m.Top} {m.Width}x{m.Height}, rectangle {x},{y} {width}x{h}, scale {at.Unit:0.00}"); }
    }

    protected override void Paint(Paper p)
    {
        float w = p.Width, h = p.Height, r = shape == Shape.Full ? 0 : shape == Shape.Pill ? h / 2 : U(20), line = MathF.Max(1, MathF.Round(U(shape == Shape.Island ? 2 : 1.5))); var body = shape == Shape.Pill ? Box.At(0, 0, w, h) : shape == Shape.Island ? new Box(0, -2 * r, w, h) : new Box(-9, -9, w + 9, h);
        if (all.Style.Glass && all.Glass != null) { var key = (Place.Left, Place.Top, p.Width, p.Height, all.Style.Tint); if (_glass == null || _glassOf != key) { _glass?.Dispose(); _glass = all.Glass.Piece(Place.Left, Place.Top, p.Width, p.Height, all.Style.Tint, out _glassAt); _glassOf = key; } p.Fill(body, r, _glass, _glassAt); }
        else p.Fill(body, r, 0xFF000000 | all.Style.Tint);
        p.Line(body, r, line, shape == Shape.Island ? 0x42FFFFFFu : 0x33FFFFFFu);
        foreach (var part in _parts) { if (part.Place.Width <= 0) continue; if (part == _over && !part.Plain) { float side = U(8), top = U(shape == Shape.Full ? 3 : 5); p.Fill(new(part.Place.Left - side, top, part.Place.Right + side, h - top - (shape == Shape.Full ? 0 : line)), U(10), 0x22FFFFFF); } part.Draw(p, part.Place.Left, (h - (shape == Shape.Pill ? 0 : line)) / 2, part == _over); }
    }
    public void ForgetGlass() { _glass?.Dispose(); _glass = null; }

    /// <summary>The part under the mouse. Half of the distance to the neighbour belongs to it, so that nothing needs aiming.</summary>
    Part? At(int x) { Part? best = null; float near = U(11); foreach (var p in _parts) { if (p.Place.Width <= 0) continue; float d = MathF.Max(p.Place.Left - x, x - p.Place.Right); if (d < near) { near = d; best = p; } } return best; }
    protected override void MouseAt(int x, int y) { var p = At(x); if (p == _over) return; _over = p; Refresh(); all.Tip(at, p?.Tip?.Invoke(), p == null ? default : Spot(p), false); }
    protected override void MouseLeft() { _over = null; Refresh(); all.Tip(at, null, default, false); }
    protected override void Clicked(int button, int x, int y) { var p = At(x); if (button == 0) p?.Click?.Invoke(); else if (button == 2) p?.Middle?.Invoke(); all.Tip(at, null, default, false); }
    protected override void Wheel(int steps, int x, int y) => (At(x)?.Wheel ?? all.Zoom).Invoke(steps);
    /// <summary>For tests: the parts in which nothing bright can be seen, although they should be there.</summary>
    public List<string> Missing()
    {
        var list = new List<string>(); if (Paper is not { } p) return list; var px = p.Pixels;
        for (int n = 0; n < _parts.Length; n++) { var b = _parts[n].Place; if (b.Width <= 0) continue; int bright = 0; for (int y = 4; y < p.Height - 6; y++) for (int x = (int)b.Left; x < Math.Min(b.Right, p.Width); x++) { int i = (y * p.Width + x) * 4; if (px[i] + px[i + 1] + px[i + 2] > 250) bright++; } if (bright < 12) list.Add($"part {n} ({_parts[n].Tip?.Invoke()}) at {b.Left:0}"); }
        return list;
    }
    /// <summary>For tests: what is at this place.</summary>
    public string? TipAt(int x) => At(x)?.Tip?.Invoke();
    /// <summary>Where a menu or a name tag for this part belongs: the middle of the part, and the lower edge of the bar.</summary>
    public POINT Spot(Part p) => new() { X = Place.Left + (int)p.Place.CenterX, Y = Place.Bottom + (int)U(8) };
    public override void Dispose() { Log.Write($"Bar: window removed, rectangle {Place.Left},{Place.Top} {Place.Width}x{Place.Height}, scale {at.Unit:0.00}"); base.Dispose(); _glass?.Dispose(); _glass = null; }
}
