using System.Runtime.InteropServices;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Canvas;

/// <summary>One window in the view, from below to above: its shadow, a black plate (behind minimized windows), a colored plate (the outline), its live picture and those of its dialogs.</summary>
sealed class Item(Spot spot)
{
    public readonly Spot Spot = spot; public DesktopWindow Window => Spot.Window!; public RECT Shown;
    /// <summary>How far it still is from its place. It glides there by itself.</summary>
    public double OffX, OffY; public bool Gliding => Math.Abs(OffX) + Math.Abs(OffY) > .4;
    public Layout.Rect Place => Spot.Place;
    nint _shade, _black, _outline, _picture; readonly List<(nint Picture, RECT Part)> _dialogs = []; (RECT Place, bool Visible, bool Lit, bool Minimized, int Dialogs)? _last; DesktopWindow? _connected; RECT _shadePart; static readonly RECT Plate = new() { Left = Plates.Edge, Top = Plates.Edge, Right = Plates.Edge + 8, Bottom = Plates.Edge + 8 };

    /// <summary>Asks Windows for the layers again. What is asked for last lies on top.</summary>
    public void Connect(nint cover, Plates plates)
    {
        Disconnect(); _last = null; _connected = Window; uint pid = Window.ProcessId; (nint shade, _shadePart) = plates.Shade((int)Place.Width, (int)Place.Height); DwmRegisterThumbnail(cover, shade, out _shade);
        Log.Hr(DwmRegisterThumbnail(cover, plates.Black, out _black), $"View: register black thumbnail for process {pid}"); Log.Hr(DwmRegisterThumbnail(cover, plates.Accent, out _outline), $"View: register outline thumbnail for process {pid}"); Log.Hr(DwmRegisterThumbnail(cover, Window.Handle, out _picture), $"View: register window thumbnail for process {pid}");
        foreach (var (h, r) in Window.Owned) if (DwmRegisterThumbnail(cover, h, out nint t) == 0) _dialogs.Add((t, new() { Left = r.Left - Window.Place.Left, Top = r.Top - Window.Place.Top, Right = r.Right - Window.Place.Left, Bottom = r.Bottom - Window.Place.Top }));
    }
    /// <summary>It has another size or other dialogs than at the last Connect.</summary>
    public bool Old => _connected == null || _connected.Place.Width != Window.Place.Width || _connected.Place.Height != Window.Place.Height || !_connected.Owned.Select(o => o.Handle).SequenceEqual(Window.Owned.Select(o => o.Handle));
    public void Disconnect() { foreach (var t in _dialogs.Select(d => d.Picture).Concat([_shade, _black, _outline, _picture])) if (t != 0) DwmUnregisterThumbnail(t); _dialogs.Clear(); _shade = _black = _outline = _picture = 0; }

    public void Put(RECT r, bool visible, bool lit, int border, byte dim, double zoom)
    {
        Shown = r; var now = (r, visible, lit, Window.Minimized, _dialogs.Count); if (_last is { } l && l.Equals(now)) return; _last = now; int m = (int)Math.Round(Plates.Margin * zoom);
        Layer(_shade, Wider(r, m), visible && !Window.Minimized, 255, _shadePart); Layer(_black, r, visible && Window.Minimized, 255, Plate); Layer(_outline, Wider(r, border), visible && lit, 255, Plate); Layer(_picture, r, visible, Window.Minimized ? dim : (byte)255);
        foreach (var (t, p) in _dialogs) Layer(t, new() { Left = r.Left + (int)Math.Round(p.Left * zoom), Top = r.Top + (int)Math.Round(p.Top * zoom), Right = r.Left + (int)Math.Round(p.Right * zoom), Bottom = r.Top + (int)Math.Round(p.Bottom * zoom) }, visible, 255);
    }
    static RECT Wider(RECT r, int by) => new() { Left = r.Left - by, Top = r.Top - by, Right = r.Right + by, Bottom = r.Bottom + by };
    static void Layer(nint thumb, RECT r, bool visible, byte opacity, RECT? part = null) { if (thumb == 0) return; var p = new ThumbnailProperties { Flags = 1 | 4 | 8 | (part == null ? 0u : 2), Source = part ?? default, Destination = r, Opacity = opacity, Visible = visible ? 1 : 0 }; DwmUpdateThumbnailProperties(thumb, ref p); }
}

/// <summary>
/// While something moves, a screen is covered by this window: it shows live pictures of all windows exactly where they are, so nobody sees it
/// come or go, and these pictures can glide and get smaller. A camera looks at the ground of the screen.
/// </summary>
sealed class Cover : IDisposable
{
    public readonly Ground Ground; public readonly Camera Camera; public readonly nint Hwnd; public RECT Area => Ground.Area; public double Scale => Ground.Scale;
    /// <summary>In drawing order: the last one lies on top.</summary>
    public readonly List<Item> Items = [];
    public Item? Front, Hover, Selected, Goal; public (int Left, int Top, int Bottom) Room;
    /// <summary>A window that lies above the cover itself: a new one, for which the others make room.</summary>
    public nint Above;
    readonly Plates _plates; Label? _label; readonly byte _dim; readonly nint _desktop; readonly Dots _dots; readonly bool _live; double _strength; byte _light = 255; bool _wasMoving, _held;

    public Cover(string windowClass, Ground ground, Plates plates, byte dim, bool live, nint above, nint behind)
    {
        (Ground, _plates, _dim, _live, Above) = (ground, plates, dim, live, above); var area = ground.Area; Camera = new(area.Width, area.Height);
        Hwnd = CreateWindowEx(ToolWindow | (live ? NoActivate : 0), windowClass, "Jarvis Desktop canvas", Popup, area.Left, area.Top, area.Width, area.Height, 0, 0, GetModuleHandle(0), 0); Log.Ok(Hwnd != 0, $"View: create canvas window {area.Left},{area.Top} {area.Width}x{area.Height}");
        if (Hwnd == 0) throw new InvalidOperationException("The canvas window could not be created");
        Flag(Hwnd, 3, true); Flag(Hwnd, 13, true); _desktop = Desktop(behind != 0 ? behind : GetShellWindow()); _dots = new(Hwnd, plates); if (live) _dots.Connect(Dots.Near(area.Width, area.Height));
        foreach (var s in Enumerable.Reverse(ground.Present)) { var i = new Item(s); Items.Add(i); i.Connect(Hwnd, plates); } Front = Items.LastOrDefault(i => !i.Window.Minimized) ?? Items.LastOrDefault();
        var rest = Rest(live ? null : Front); Camera.Jump(rest.X, rest.Y, 1);
    }

    /// <summary>
    /// The desktop itself (also a moving wallpaper, and the icons) as a background that never moves. Its picture covers all screens, and each
    /// screen shows its own part. (Asked for the size of this picture, Windows only names the main screen. That is wrong: all parts can be shown.)
    /// </summary>
    nint Desktop(nint desktop)
    {
        if (desktop == 0 || !GetWindowRect(desktop, out var all)) { Log.Warn("View: desktop thumbnail unavailable, shell window or rectangle missing"); return 0; } int registered = DwmRegisterThumbnail(Hwnd, desktop, out var t); if (Log.Hr(registered, "View: register desktop thumbnail") != 0) return 0;
        var p = new ThumbnailProperties { Flags = 1 | 2 | 4 | 8, Opacity = 255, Visible = 1, Destination = new() { Right = Area.Width, Bottom = Area.Height }, Source = new() { Left = Area.Left - all.Left, Top = Area.Top - all.Top, Right = Area.Right - all.Left, Bottom = Area.Bottom - all.Top } };
        int updated = DwmUpdateThumbnailProperties(t, ref p); if (Log.Hr(updated, "View: set desktop thumbnail rectangle") == 0) return t;
        DwmUnregisterThumbnail(t); return 0;
    }

    /// <summary>The windows that are there now: new ones come, closed ones go, others may have a new name or size. True: something is different.</summary>
    public bool Sync()
    {
        bool changed = false; foreach (var i in Items.Where(i => !Ground.Present.Contains(i.Spot)).ToList()) { i.Disconnect(); Items.Remove(i); if (Front == i) Front = null; if (Hover == i) Hover = null; if (Selected == i) Selected = null; if (Goal == i) Goal = null; changed = true; }
        foreach (var s in Enumerable.Reverse(Ground.Present)) if (Items.Find(i => i.Spot == s) is { } i) { if (i.Old) { i.Connect(Hwnd, _plates); changed = true; } } else { i = new(s); Items.Add(i); i.Connect(Hwnd, _plates); changed = true; }
        return changed;
    }
    public void ToTop(Item i) { if (Items.Count == 0 || Items[^1] == i) return; Items.Remove(i); Items.Add(i); i.Connect(Hwnd, _plates); }

    /// <summary>The camera at real size. For the ground: where the view rests. Otherwise: where this window is exactly at its real place on the screen.</summary>
    public (double X, double Y) Rest(Item? i) => _live || i == null ? (Ground.X + Area.Width / 2.0, Ground.Y + Area.Height / 2.0) : (i.Place.X - (i.Window.Place.Left - Area.Left) + Area.Width / 2.0, i.Place.Y - (i.Window.Place.Top - Area.Top) + Area.Height / 2.0);
    /// <summary>The upper left corner of the view, in whole pixels.</summary>
    public (double X, double Y) Corner => (Math.Round(Camera.X - Area.Width / 2.0), Math.Round(Camera.Y - Area.Height / 2.0));

    (double L, double T, double R, double B) Bounds() => (Items.Min(i => i.Place.X), Items.Min(i => i.Place.Y), Items.Max(i => i.Place.Right), Items.Max(i => i.Place.Bottom));

    /// <summary>Every window fits on the screen, next to the bar and the dock.</summary>
    public (double X, double Y, double Zoom) Overview()
    {
        if (Items.Count == 0) return (Camera.X, Camera.Y, .7);
        var b = Bounds(); double air = 36 * Scale, top = Room.Top + air, bottom = Room.Bottom + air, left = Room.Left, w = (Area.Width - left) * .88, h = Area.Height - top - bottom, zoom = Math.Clamp(Math.Min(w / (b.R - b.L), h / (b.B - b.T)), Camera.MinZoom, .8);
        return ((b.L + b.R) / 2 - left / 2 / zoom, (b.T + b.B) / 2 - ((top - bottom) / 2) / zoom, zoom);
    }

    /// <summary>From further away more dots are needed. They have to lie below the windows, so the windows are asked for again.</summary>
    public void MoreDots() { if (!_live) return; _dots.Connect(Dots.Most(Area.Width, Area.Height)); foreach (var i in Items) i.Connect(Hwnd, _plates); }

    /// <summary>Windows lie side by side on the ground. One that is covered by others glides to a free place next to them. (A small one on the corner of a big one may stay.)</summary>
    public void Spread()
    {
        var above = new List<Layout.Rect>(); var all = Items.Select(i => i.Spot).ToList(); foreach (var i in Enumerable.Reverse(Items).ToList())
        {
            if (Layout.Covered(i.Place, above) > .3) { var old = i.Place; i.Spot.Place = Layout.Room(old, [.. all.Where(s => s != i.Spot).Select(s => s.Place)], Layout.Gap * Scale); (i.OffX, i.OffY) = (old.X - i.Place.X, old.Y - i.Place.Y); }
            above.Add(i.Place);
        }
    }

    /// <summary>Nobody can get lost: the windows never lie further away than one screen.</summary>
    public bool ReturnIfLost(double response)
    {
        if (Items.Count == 0) return false;
        var b = Bounds(); double mx = Area.Width / 2.0 / Camera.Zoom, my = Area.Height / 2.0 / Camera.Zoom, far = _live ? 1.7 : .6, x = Math.Clamp(Camera.X, b.L - mx * far, b.R + mx * far), y = Math.Clamp(Camera.Y, b.T - my * far, b.B + my * far);
        if (Math.Abs(x - Camera.X) < 1 && Math.Abs(y - Camera.Y) < 1) return false;
        Camera.FlyTo(x, y, Camera.Zoom, response); return true;
    }

    /// <summary>One picture further. "held" = the user holds the ground or a window with the mouse.</summary>
    public void Step(double dt, bool held)
    {
        (_wasMoving, _held) = (Camera.Moving, held); Camera.Step(dt); foreach (var i in Items) if (i.Gliding) { double e = Math.Exp(-dt / .085); i.OffX *= e; i.OffY *= e; if (!i.Gliding) i.OffX = i.OffY = 0; }
        if (_live) { var v = Camera.Speed; double want = held || Camera.Zoom < .985 || Math.Abs(v.X) + Math.Abs(v.Y) > 160 ? 1 : 0; _strength += (want - _strength) * (1 - Math.Exp(-dt / (want > 0 ? .09 : .05))); if (Math.Abs(want - _strength) < .02) _strength = want; }
    }
    public bool JustStopped => _wasMoving && !Camera.Moving;
    /// <summary>Something still moves or fades.</summary>
    public bool Busy => Camera.Moving || Items.Exists(i => i.Gliding) || _live && _strength is > 0 and < 1 || _live && _strength > 0 && !_held && Camera.Zoom > .9995;

    public void Draw()
    {
        double z = Camera.Zoom; int border = Math.Max(2, (int)Math.Round(3 * Scale));
        if (_live && _desktop != 0) { double k = Math.Clamp((1 - z) / .4, 0, 1); byte light = (byte)Math.Round(255 * (1 - .42 * k * k * (3 - 2 * k))); if (light != _light) { _light = light; var p = new ThumbnailProperties { Flags = 4, Opacity = light }; DwmUpdateThumbnailProperties(_desktop, ref p); } }
        if (_live) _dots.Draw(Camera, _strength);
        foreach (var i in Items)
        {
            if (i.Window.Handle == Above) continue; double px = i.Place.X + i.OffX, py = i.Place.Y + i.OffY; if (i.Spot.Stuck && z > .9995) (px, py) = (i.Spot.Real.Left - Area.Left + Camera.X - Area.Width / 2.0, i.Spot.Real.Top - Area.Top + Camera.Y - Area.Height / 2.0);
            var (x, y) = Camera.ToScreen(px, py); int l = (int)Math.Round(x), t = (int)Math.Round(y); var r = new RECT { Left = l, Top = t, Right = l + (int)Math.Round(i.Place.Width * z), Bottom = t + (int)Math.Round(i.Place.Height * z) };
            bool asleep = _live && i.Window.Minimized && z > .97;                                                                            // it is in the dock: only from further away one sees where it will be again
            i.Put(r, !asleep && r.Right > -60 && r.Bottom > -60 && r.Left < Area.Width + 60 && r.Top < Area.Height + 60, i == Hover || i == Selected, border, _dim, z);
        }
    }

    public Item? At(int x, int y) { for (int i = Items.Count - 1; i >= 0; i--) { var r = Items[i].Shown; if (Items[i].Window.Handle != Above && x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom) return Items[i]; } return null; }

    /// <summary>The next window in a direction: first what lies clearly that way (45 degrees), then anything on that side.</summary>
    public Item? Next(Item? from, Direction d)
    {
        if (from == null) return Items.LastOrDefault();
        (double Along, double Aside) Way(Item i) { double x = i.Place.CenterX - from.Place.CenterX, y = i.Place.CenterY - from.Place.CenterY; return d switch { Direction.Left => (-x, Math.Abs(y)), Direction.Right => (x, Math.Abs(y)), Direction.Up => (-y, Math.Abs(x)), _ => (y, Math.Abs(x)) }; }
        var there = Items.Where(i => i != from).Select(i => (Item: i, Way: Way(i))).Where(c => c.Way.Along > 1).ToList();
        return there.Where(c => c.Way.Aside <= c.Way.Along).OrderBy(c => c.Way.Along + 2 * c.Way.Aside).Concat(there.OrderBy(c => c.Way.Along + 3 * c.Way.Aside)).Select(c => c.Item).FirstOrDefault();
    }

    public void ShowLabel() { var i = Hover ?? Selected; if (i == null || Camera.Zoom > .9995) { _label?.Hide(); return; } (_label ??= new(Hwnd, Scale)).Show(i.Window.Title, Area.Left + (i.Shown.Left + i.Shown.Right) / 2, Area.Top + i.Shown.Bottom + (int)(10 * Scale), Area); }
    public void HideLabel() => _label?.Hide();

    public void Dispose() { _label?.Dispose(); foreach (var i in Items) i.Disconnect(); _dots.Dispose(); if (_desktop != 0) DwmUnregisterThumbnail(_desktop); DestroyWindow(Hwnd); }
}
