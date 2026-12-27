using System.Runtime.InteropServices;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Canvas;

/// <summary>One window on the canvas, with its three layers: a black plate (behind minimized windows), a colored plate (the outline) and the live picture.</summary>
sealed class Item(DesktopWindow window, Layout.Rect place)
{
    public DesktopWindow Window = window; public Layout.Rect Place = place; public RECT Shown;
    nint _black, _outline, _picture; (RECT Place, bool Visible, bool Lit, bool Minimized)? _last;

    /// <summary>Asks Windows for the three layers again. What is asked for last lies on top.</summary>
    public void Connect(nint canvas, Plates plates)
    {
        Disconnect(); _last = null;
        int black = DwmRegisterThumbnail(canvas, plates.Black, out _black); Log.Hr(black, $"View: register black thumbnail for process {Window.ProcessId}"); int outline = DwmRegisterThumbnail(canvas, plates.Accent, out _outline); Log.Hr(outline, $"View: register outline thumbnail for process {Window.ProcessId}"); int picture = DwmRegisterThumbnail(canvas, Window.Handle, out _picture); Log.Hr(picture, $"View: register window thumbnail for process {Window.ProcessId}");
    }
    public void Disconnect() { foreach (var t in new[] { _black, _outline, _picture }) if (t != 0) DwmUnregisterThumbnail(t); _black = _outline = _picture = 0; }

    public void Put(RECT r, bool visible, bool lit, int border, byte dim)
    {
        Shown = r; var now = (r, visible, lit, Window.Minimized); if (_last is { } l && l.Equals(now)) return; _last = now;
        Layer(_black, r, visible && Window.Minimized, 255);
        Layer(_outline, new() { Left = r.Left - border, Top = r.Top - border, Right = r.Right + border, Bottom = r.Bottom + border }, visible && lit, 255);
        Layer(_picture, r, visible, Window.Minimized ? dim : (byte)255);
    }
    static void Layer(nint thumb, RECT r, bool visible, byte opacity) { if (thumb == 0) return; var p = new ThumbnailProperties { Flags = 1 | 4 | 8, Destination = r, Opacity = opacity, Visible = visible ? 1 : 0 }; DwmUpdateThumbnailProperties(thumb, ref p); }
}

/// <summary>Two tiny windows, one black and one in the accent color. Their pictures are stretched to plates. They are never seen themselves.</summary>
sealed class Plates : IDisposable
{
    public readonly nint Black, Accent; readonly nint _accentBrush, _blackBrush; static readonly WndProc Proc = DefWindowProc; static int _number;
    public Plates(uint accentBgr) { _blackBrush = CreateSolidBrush(0); _accentBrush = CreateSolidBrush(accentBgr); Black = Make(_blackBrush); Accent = Make(_accentBrush); }
    static nint Make(nint brush)
    {
        string name = "JarvisDesktop.Plate" + ++_number; var c = new WNDCLASSEX { Size = (uint)Marshal.SizeOf<WNDCLASSEX>(), Proc = Proc, Instance = GetModuleHandle(0), Name = name, Background = brush }; RegisterClassEx(ref c);
        var h = CreateWindowEx(ToolWindow | NoActivate | ClickThrough, name, "", Popup, 0, 0, 8, 8, 0, 0, c.Instance, 0);
        int square = 1; DwmSetWindowAttribute(h, 33, ref square, 4); Flag(h, 13, true); ShowWindow(h, 4); return h;   // cloaked: Windows draws it, but nobody sees it
    }
    public void Dispose() { DestroyWindow(Black); DestroyWindow(Accent); DeleteObject(_blackBrush); DeleteObject(_accentBrush); }
}

/// <summary>One screen: its own camera over its own space, with the windows that live on this screen.</summary>
sealed class MonitorCanvas : IDisposable
{
    public readonly RECT Area; public readonly Camera Camera; public readonly Layout Layout; public readonly nint Hwnd; public readonly double Scale;
    /// <summary>In drawing order: the last one lies on top.</summary>
    public readonly List<Item> Items = [];
    public Item? Front, Hover, Selected; public (int Left, int Top, int Bottom) Room;
    readonly Plates _plates; readonly Label _label; readonly byte _dim; readonly nint _background;

    public MonitorCanvas(string windowClass, RECT area, double scale, Layout layout, List<DesktopWindow> windows, Plates plates, byte dim)
    {
        (Area, Scale, Layout, _plates, _dim) = (area, scale, layout, plates, dim); Camera = new(area.Width, area.Height);
        Hwnd = CreateWindowEx(ToolWindow, windowClass, "Jarvis Desktop canvas", Popup, area.Left, area.Top, area.Width, area.Height, 0, 0, GetModuleHandle(0), 0); Log.Ok(Hwnd != 0, $"View: create canvas window {area.Left},{area.Top} {area.Width}x{area.Height}");
        if (Hwnd == 0) throw new InvalidOperationException("The canvas window could not be created");
        Flag(Hwnd, 3, true); Flag(Hwnd, 13, true); _background = Background(); _label = new(Hwnd, scale);

        Front = null; layout.KeepOnly(windows.Select(w => w.Key));
        var front = windows.FirstOrDefault(w => !w.Minimized) ?? windows.FirstOrDefault();
        if (front != null) { Front = Add(front); foreach (var w in windows) if (w != front) Add(w); Items.Reverse(); foreach (var i in Items) i.Connect(Hwnd, plates); }
        var rest = Rest(Front); Camera.Jump(rest.X, rest.Y, 1);
    }

    /// <summary>
    /// The desktop itself (also a moving wallpaper, and the icons) as a background that never zooms. Its picture covers all screens, and each
    /// screen shows its own part. (Asked for the size of this picture, Windows only names the main screen. That is wrong: all parts can be shown.)
    /// </summary>
    nint Background()
    {
        var desktop = GetShellWindow(); if (desktop == 0 || !GetWindowRect(desktop, out var all)) { Log.Warn("View: desktop thumbnail unavailable, shell window or rectangle missing"); return 0; } int registered = DwmRegisterThumbnail(Hwnd, desktop, out var t); if (Log.Hr(registered, "View: register desktop thumbnail") != 0) return 0;
        var p = new ThumbnailProperties { Flags = 1 | 2 | 4 | 8, Opacity = 255, Visible = 1, Destination = new() { Right = Area.Width, Bottom = Area.Height }, Source = new() { Left = Area.Left - all.Left, Top = Area.Top - all.Top, Right = Area.Right - all.Left, Bottom = Area.Bottom - all.Top } };
        int updated = DwmUpdateThumbnailProperties(t, ref p); if (Log.Hr(updated, "View: set desktop thumbnail rectangle") == 0) return t;
        DwmUnregisterThumbnail(t); return 0;
    }

    /// <summary>Adds a window. Where the canvas has no other window, it stands exactly where it stands on the real desktop.</summary>
    public Item Add(DesktopWindow w)
    {
        var real = new Layout.Rect(w.Place.Left - Area.Left, w.Place.Top - Area.Top, w.Place.Width, w.Place.Height);
        var near = Front?.Place ?? (Layout.Places.Count > 0 ? Layout.Places.Values.First() : real); double dx = 0, dy = 0;
        if (Front != null) { dx = Front.Place.X - (Front.Window.Place.Left - Area.Left); dy = Front.Place.Y - (Front.Window.Place.Top - Area.Top); }
        var item = new Item(w, Layout.Place(w.Key, real.At(real.X + dx, real.Y + dy), near)); Items.Add(item); return item;
    }
    public void Connect(Item i) => i.Connect(Hwnd, _plates);
    public void Remove(Item i) { i.Disconnect(); Items.Remove(i); if (Front == i) Front = null; if (Hover == i) Hover = null; if (Selected == i) Selected = null; }
    public void ToTop(Item i) { if (Items[^1] == i) return; Items.Remove(i); Items.Add(i); i.Connect(Hwnd, _plates); }

    /// <summary>The camera position in which this window is exactly at its real place on the screen, in real size.</summary>
    public (double X, double Y) Rest(Item? i) => i == null ? (Area.Width / 2.0, Area.Height / 2.0) : (i.Place.X - (i.Window.Place.Left - Area.Left) + Area.Width / 2.0, i.Place.Y - (i.Window.Place.Top - Area.Top) + Area.Height / 2.0);

    (double L, double T, double R, double B) Bounds() => (Items.Min(i => i.Place.X), Items.Min(i => i.Place.Y), Items.Max(i => i.Place.Right), Items.Max(i => i.Place.Bottom));

    /// <summary>Every window fits on the screen, next to the bar and the dock.</summary>
    public (double X, double Y, double Zoom) Overview()
    {
        if (Items.Count == 0) return (Camera.X, Camera.Y, 1);
        var b = Bounds(); double air = 36 * Scale, top = Room.Top + air, bottom = Room.Bottom + air, left = Room.Left, w = (Area.Width - left) * .88, h = Area.Height - top - bottom, zoom = Math.Clamp(Math.Min(w / (b.R - b.L), h / (b.B - b.T)), Camera.MinZoom, .86);
        return ((b.L + b.R) / 2 - left / 2 / zoom, (b.T + b.B) / 2 - ((top - bottom) / 2) / zoom, zoom);
    }

    /// <summary>Nobody can get lost: the middle of the screen never stays further away from the windows than half a screen.</summary>
    public bool ReturnIfLost(double response)
    {
        if (Items.Count == 0) return false;
        var b = Bounds(); double mx = Area.Width / 2.0 / Camera.Zoom, my = Area.Height / 2.0 / Camera.Zoom, x = Math.Clamp(Camera.X, b.L - mx * .6, b.R + mx * .6), y = Math.Clamp(Camera.Y, b.T - my * .6, b.B + my * .6);
        if (Math.Abs(x - Camera.X) < 1 && Math.Abs(y - Camera.Y) < 1) return false;
        Camera.FlyTo(x, y, Camera.Zoom, response); return true;
    }

    public void Draw()
    {
        double z = Camera.Zoom; int border = Math.Max(2, (int)Math.Round(3 * Scale));
        foreach (var i in Items)
        {
            var (x, y) = Camera.ToScreen(i.Place.X, i.Place.Y); int l = (int)Math.Round(x), t = (int)Math.Round(y);
            var r = new RECT { Left = l, Top = t, Right = l + (int)Math.Round(i.Place.Width * z), Bottom = t + (int)Math.Round(i.Place.Height * z) };
            i.Put(r, r.Right > 0 && r.Bottom > 0 && r.Left < Area.Width && r.Top < Area.Height, i == Hover || i == Selected, border, _dim);
        }
    }

    public Item? At(int x, int y) { for (int i = Items.Count - 1; i >= 0; i--) { var r = Items[i].Shown; if (x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom) return Items[i]; } return null; }

    /// <summary>The next window in a direction: first what lies clearly that way (45 degrees), then anything on that side.</summary>
    public Item? Next(Item? from, Direction d)
    {
        if (from == null) return Items.LastOrDefault();
        (double Along, double Aside) Way(Item i) { double x = i.Place.CenterX - from.Place.CenterX, y = i.Place.CenterY - from.Place.CenterY; return d switch { Direction.Left => (-x, Math.Abs(y)), Direction.Right => (x, Math.Abs(y)), Direction.Up => (-y, Math.Abs(x)), _ => (y, Math.Abs(x)) }; }
        var there = Items.Where(i => i != from).Select(i => (Item: i, Way: Way(i))).Where(c => c.Way.Along > 1).ToList();
        return there.Where(c => c.Way.Aside <= c.Way.Along).OrderBy(c => c.Way.Along + 2 * c.Way.Aside).Concat(there.OrderBy(c => c.Way.Along + 3 * c.Way.Aside)).Select(c => c.Item).FirstOrDefault();
    }

    public void ShowLabel() { var i = Hover ?? Selected; if (i == null) { _label.Hide(); return; } _label.Show(i.Window.Title, Area.Left + (i.Shown.Left + i.Shown.Right) / 2, Area.Top + i.Shown.Bottom + (int)(10 * Scale), Area); }
    public void HideLabel() => _label.Hide();

    public void Dispose() { _label.Dispose(); foreach (var i in Items) i.Disconnect(); if (_background != 0) DwmUnregisterThumbnail(_background); DestroyWindow(Hwnd); }
}
