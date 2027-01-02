using System.Diagnostics;
using System.Text.Json;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Canvas;

/// <summary>One window and its place on the ground.</summary>
sealed class Spot(Layout.Key key)
{
    public readonly Layout.Key Key = key; public Layout.Rect Place;
    /// <summary>Where the real window stands now, and where it stood when we saw it for the first time.</summary>
    public RECT Real, Home;
    /// <summary>Fresh: just opened, or back from the dock: its place on the ground is not decided yet.</summary>
    public bool Fresh;
    /// <summary>It was in the dock and is back.</summary>
    public bool Back;
    /// <summary>The user has moved it, so its first place does not count any more.</summary>
    public bool Touched;
    /// <summary>The view shows another part of the ground: the real window waits next to the screens.</summary>
    public bool Aside;
    /// <summary>Windows does not let us move it (a program with administrator rights). It stays where it is on the screen.</summary>
    public bool Stuck;
    /// <summary>It stands below the cover, unseen, and not at its place: in the fan, or under the mouse.</summary>
    public bool Under;
    /// <summary>It fills a whole screen (a video, a presentation) and stays there, whatever the ground does.</summary>
    public bool Fixed;
    public DesktopWindow? Window; public double X, Y; public bool Zoomed;
    public bool Minimized => Window is { Minimized: true };
}

/// <summary>One screen. Work = what taskbar and bar leave free of it.</summary>
sealed record Part(nint Monitor, string Device, RECT Area, RECT Work, double Scale);

/// <summary>
/// An endless ground, and the screens that look at it: all screens together like one big window, or each one at a ground of its own. The
/// windows lie on the ground, the screens show a part of it. While nothing moves, every window in that part is the real one, at exactly this
/// place, and works as always. The others wait next to the screens.
/// </summary>
sealed class Ground
{
    public List<Part> Parts { get; private set; } = [];
    /// <summary>All its screens together. Everything here is measured from the upper left corner of it.</summary>
    public RECT Area { get; private set; } public double Scale { get; private set; } = 1; public string Device => string.Join('+', Parts.Select(p => p.Device)); public bool Shared;
    /// <summary>The point of the ground in the upper left corner of the area while the view rests. Whole pixels.</summary>
    public double X, Y;
    public readonly Dictionary<Layout.Key, Spot> Spots = [];
    /// <summary>The windows that are open now, the front one first.</summary>
    public readonly List<Spot> Present = [];
    public readonly List<Peek> Peeks = [];

    public Ground(List<Part> parts, bool shared) { Shared = shared; Use(parts); }
    /// <summary>The screens as they are now. When one comes or goes, what the others show stays where it is.</summary>
    public void Use(List<Part> parts)
    {
        var old = Area; bool first = Parts.Count == 0; Parts = parts; Area = new() { Left = parts.Min(p => p.Area.Left), Top = parts.Min(p => p.Area.Top), Right = parts.Max(p => p.Area.Right), Bottom = parts.Max(p => p.Area.Bottom) }; Scale = (parts.Find(p => p.Area is { Left: 0, Top: 0 }) ?? parts[0]).Scale;
        if (!first && Shared) { X += Area.Left - old.Left; Y += Area.Top - old.Top; }
    }
    /// <summary>Another free area, still the same screens.</summary>
    public void Renew() => Parts = [.. Parts.Select(p => { var i = new MONITORINFOEX { Size = 104 }; return GetMonitorInfo(p.Monitor, ref i) ? p with { Work = i.Work } : p; })];
    public bool Meets(RECT r) => Parts.Exists(p => p.Area.Meets(r));
    public bool Has(nint monitor) => Parts.Exists(p => p.Monitor == monitor);
    /// <summary>The screen on which most of this place lies. If it lies on none: the nearest one.</summary>
    public Part On(RECT r)
    {
        Part best = Parts[0]; double most = double.MinValue; foreach (var p in Parts) { double w = Math.Min(r.Right, p.Area.Right) - Math.Max(r.Left, p.Area.Left), h = Math.Min(r.Bottom, p.Area.Bottom) - Math.Max(r.Top, p.Area.Top), much = w > 0 && h > 0 ? w * h : Math.Min(0, w) + Math.Min(0, h); if (much > most) (best, most) = (p, much); } return best;
    }
    public Part On(int x, int y) => On(new RECT { Left = x, Top = y, Right = x + 1, Bottom = y + 1 });

    public Layout.Rect OnGround(RECT real) => new(real.Left - Area.Left + X, real.Top - Area.Top + Y, real.Width, real.Height);
    public RECT OnScreen(Layout.Rect p) { int l = Area.Left + (int)Math.Round(p.X - X), t = Area.Top + (int)Math.Round(p.Y - Y); return new() { Left = l, Top = t, Right = l + (int)Math.Round(p.Width), Bottom = t + (int)Math.Round(p.Height) }; }
    public List<Layout.Rect> Others(Spot? self) => [.. Present.Where(s => s != self && !s.Fresh && !s.Fixed).Select(s => s.Place)];
    public bool Free(Layout.Rect r, Spot? self) => Layout.Free(r, Others(self), -2);
    public Layout.Rect Room(Layout.Rect wish, Spot? self) => Layout.Room(wish, Others(self), Layout.Gap * Scale);
    /// <summary>How much of a window can be seen: 1 = all of it, or it fills a screen.</summary>
    public double Seen(Spot s)
    {
        if (s.Minimized || s.Under) return 0; var r = s.Real; double much = 0, screen = 1; foreach (var p in Parts) { double w = Math.Min(r.Right, p.Area.Right) - Math.Max(r.Left, p.Area.Left), h = Math.Min(r.Bottom, p.Area.Bottom) - Math.Max(r.Top, p.Area.Top); if (w > 0 && h > 0) much += w * h; screen = Math.Max(screen, (double)p.Area.Width * p.Area.Height); }
        return Math.Min(1, much / Math.Min((double)r.Width * r.Height, screen));
    }

    /// <summary>
    /// The part of the ground to show, so that this window is well in view, on the screen that is nearest to it. A maximized window lies exactly
    /// where Windows itself would put it. A window that can be seen partly comes in only as far as needed, one from far away comes to the middle.
    /// </summary>
    public (double X, double Y) Show(Spot s, bool middle)
    {
        var p = s.Place; var on = On(OnScreen(p)); var free = p.Width >= on.Area.Width - 2 && p.Height >= on.Area.Height - 2 ? on.Area : on.Work; double left = free.Left - Area.Left, top = free.Top - Area.Top, w = free.Width, h = free.Height; if (!s.Minimized && IsZoomed(s.Key.Handle)) return (Math.Round(p.X - left), Math.Round(p.Y - top));
        double air = 24 * Scale, x = p.CenterX - left - w / 2, y = p.CenterY - top - h / 2;
        if (!middle) { double ax = Math.Min(air, Math.Max(0, (w - p.Width) / 2)), ay = Math.Min(air, Math.Max(0, (h - p.Height) / 2)); x = Math.Clamp(X, Math.Min(p.Right + ax - left - w, p.X - ax - left), Math.Max(p.Right + ax - left - w, p.X - ax - left)); y = Math.Clamp(Y, Math.Min(p.Bottom + ay - top - h, p.Y - ay - top), Math.Max(p.Bottom + ay - top - h, p.Y - ay - top)); }
        if (p.Width > w) x = p.X - left; if (p.Height > h) y = p.Y - top;                             // bigger than the screen: its upper left corner has to be there
        return (Math.Round(x), Math.Round(y));
    }

    /// <summary>A place next to all screens, but nearest to the one it comes from: another screen may have another scale, and Windows would change the size of the window.</summary>
    static RECT Outside(int w, int h, Part from)
    {
        int l = GetSystemMetrics(76), t = GetSystemMetrics(77), r = l + GetSystemMetrics(78), b = t + GetSystemMetrics(79); const int far = 400; RECT At(int x, int y) => new() { Left = x, Top = y, Right = x + w, Bottom = y + h };
        foreach (var place in new[] { At(r + far, from.Area.Top), At(l - far - w, from.Area.Top), At(from.Area.Left, b + far), At(from.Area.Left, t - far - h) }) { var c = place; if (MonitorFromRect(ref c, 2) == from.Monitor) return place; }
        return At(r + far, from.Area.Top);
    }

    /// <summary>Brings the real windows to where the view has them now. Windows does it a moment later, see World.Arrived.</summary>
    /// <param name="others">The screens that look at another ground: a window that sticks out to one of them would lie on both.</param>
    /// <param name="peek">Makes the picture for the part of such a window that is on this screen.</param>
    public List<Spot> Settle(IReadOnlyList<RECT> others, Func<Spot, RECT, Peek?> peek)
    {
        var moved = new List<Spot>(); foreach (var p in Peeks) p.Dispose(); Peeks.Clear();
        foreach (var s in Present)
        {
            (s.X, s.Y) = (X, Y); if (s.Minimized || s.Fresh) continue; if (s.Stuck || FillsScreen(s.Key.Handle)) { s.Place = OnGround(s.Real); s.Under = false; continue; }
            var to = OnScreen(s.Place); bool seen = Meets(to), both = seen && (s.Under || !to.Like(s.Real)) && others.Any(to.Meets);
            if (both) { var part = new RECT { Left = Math.Max(to.Left, Area.Left), Top = Math.Max(to.Top, Area.Top), Right = Math.Min(to.Right, Area.Right), Bottom = Math.Min(to.Bottom, Area.Bottom) }; if (peek(s, part) is { } p) Peeks.Add(p); }
            if (!seen || both) { if (s.Aside && !s.Under) continue; to = Outside(to.Width, to.Height, On(s.Real)); }
            if (Move(s, to)) moved.Add(s); s.Aside = !seen || both; s.Under = false;
        }
        return moved;
    }

    /// <summary>
    /// All real windows stand below the cover like a fan, at the left or at the right edge: a little of each can be seen there, so that a
    /// browser goes on drawing. Returns how many, 0 when none is hidden anyway.
    /// </summary>
    /// <param name="but">The window the user is working in. It stays where it is.</param>
    public int Fan(bool right = false, Spot? but = null)
    {
        var up = Present.Where(s => !s.Minimized && !s.Stuck && !s.Fresh && !s.Fixed).ToList(); if (!up.Exists(s => s.Aside || s.Under)) return 0; int n = 0; if (!Shared) right = false; var on = right ? Parts.MaxBy(p => p.Area.Right)! : Parts.MinBy(p => p.Area.Left)!;
        foreach (var s in Enumerable.Reverse(up)) { n++; if (s == but) continue; int l = right ? on.Area.Right - 6 * (up.Count - n + 2) : on.Area.Left + 6 * n - 6, t = on.Area.Top + 6 * n - 6; if (right) l = Math.Max(l, on.Area.Left); else if (!Shared) l = Math.Min(l, Math.Max(on.Area.Left, on.Area.Right - s.Real.Width)); Move(s, new() { Left = l, Top = t, Right = l + s.Real.Width, Bottom = t + s.Real.Height }); s.Aside = false; s.Under = true; } return n;
    }

    /// <summary>Moves the real window and its dialogs, never its size. Nobody waits: a program that hangs must not stop the view.</summary>
    public static bool Move(Spot s, RECT to)
    {
        if (s.Window == null || !GetWindowRect(s.Key.Handle, out var all) || DwmGetWindowRect(s.Key.Handle, 9, out var now, 16) != 0) return false; int dx = to.Left - now.Left, dy = to.Top - now.Top; bool stays = dx == 0 && dy == 0 && s.Real.Left == to.Left && s.Real.Top == to.Top; s.Real = new() { Left = to.Left, Top = to.Top, Right = to.Left + now.Width, Bottom = to.Top + now.Height }; if (stays) return false;
        foreach (var h in s.Window.Owned.Select(o => o.Handle).Prepend(s.Key.Handle))
        {
            if (!GetWindowRect(h, out var r)) continue; if (SetWindowPos(h, 0, r.Left + dx, r.Top + dy, 0, 0, Quietly) || h != s.Key.Handle) continue;
            s.Stuck = true; s.Real = now; Log.Write($"Ground: Windows does not let us move {Reports.ScreenNow.ProgramOf(s.Key.ProcessId)} (administrator rights): it stays on the screen"); return false;
        }
        return true;
    }
    /// <summary>No size, no order, no focus, later: nobody waits for the other program.</summary>
    public const uint Quietly = 0x1 | 0x4 | 0x10 | 0x200 | 0x4000;
}

/// <summary>All screens with their grounds, and what is remembered about them on the disk, so that a crash never leaves a window out of sight.</summary>
sealed class World(string? folder, Func<uint, bool>? only)
{
    public readonly List<Ground> Grounds = [];
    /// <summary>Windows has put maximized windows back onto the screen (it does that when the free area of a screen changes). They have to go to their places again.</summary>
    public bool Untidy;
    string? File => folder == null ? null : Path.Combine(folder, "ground.json"); string _written = "";

    /// <summary>True: all screens look at the same ground, like one big window. False: each one has its own.</summary>
    public bool Together;
    /// <summary>The screens as they are now. A screen that was there before keeps its ground.</summary>
    public void Screens()
    {
        var old = Grounds.ToList(); Grounds.Clear(); var parts = new List<Part>(); EnumDisplayMonitors(0, 0, (m, _, _, _) => { var i = new MONITORINFOEX { Size = 104 }; if (GetMonitorInfo(m, ref i)) { GetDpiForMonitor(m, 0, out uint dpi, out _); parts.Add(new(m, i.Device, i.Monitor, i.Work, dpi / 96.0)); } return true; }, 0); if (parts.Count == 0) { Grounds.AddRange(old); return; }
        foreach (var mine in Together ? [parts] : parts.Select(p => new List<Part> { p })) { var g = old.Find(g => g.Shared == Together && (Together || g.Device == mine[0].Device)); if (g == null) g = new(mine, Together); else { old.Remove(g); g.Use(mine); } Grounds.Add(g); }
        foreach (var gone in old) { foreach (var p in gone.Peeks) p.Dispose(); gone.Peeks.Clear(); }          // Windows has moved their windows to another screen: there they are found again
    }
    public List<RECT> Areas => [.. Grounds.SelectMany(g => g.Parts).Select(p => p.Area)];
    /// <summary>The screens that look at another ground.</summary>
    public List<RECT> Beside(Ground g) => [.. Grounds.Where(o => o != g).SelectMany(o => o.Parts).Select(p => p.Area)];
    /// <summary>The ground below this point of the screens.</summary>
    public Ground? At(int x, int y) => Grounds.Find(g => g.Parts.Exists(p => x >= p.Area.Left && x < p.Area.Right && y >= p.Area.Top && y < p.Area.Bottom));
    public (Ground Ground, Spot Spot)? Find(nint h) { foreach (var g in Grounds) foreach (var s in g.Present) if (s.Key.Handle == h) return (g, s); return null; }

    /// <summary>
    /// Looks at all open windows. A window that stands where we have put it keeps its place on the ground. If somebody else has moved it (the
    /// user, or the program), the real place counts.
    /// </summary>
    /// <param name="live">True: the desktop itself is the ground. False: only the view of all windows uses places, the real windows stay.</param>
    public void Read(bool live)
    {
        foreach (var g in Grounds) { g.Present.Clear(); g.Renew(); }
        if (Grounds.Count == 0) return; var areas = Areas;
        foreach (var w in WindowList.Read(only))
        {
            if (live && (GetWindowLongPtr(w.Handle, -20) & 8) != 0) continue;                             // always on top (a small video, the task manager): it belongs to the screen and stays when the ground moves
            var there = Grounds.Find(g => g.Has(w.Monitor)) ?? Grounds[0]; var at = Grounds.Find(g => g.Spots.ContainsKey(w.Key)); Spot s;
            if (at == null || !live && at != there) { at?.Spots.Remove(w.Key); at = there; s = at.Spots[w.Key] = new(w.Key) { Place = at.OnGround(w.Place), Real = w.Place, Home = w.Place, Fresh = true, X = at.X, Y = at.Y }; }
            else
            {
                s = at.Spots[w.Key]; bool back = s.Minimized && !w.Minimized; if (s.X != at.X || s.Y != at.Y) { s.Place = s.Place.At(s.Place.X + at.X - s.X, s.Place.Y + at.Y - s.Y); (s.X, s.Y) = (at.X, at.Y); }   // it was on another virtual desktop while the view has moved: it comes along
                if (w.Minimized || !live) { if (s.Place.Width != w.Place.Width || s.Place.Height != w.Place.Height) s.Place = new(s.Place.CenterX - w.Place.Width / 2.0, s.Place.CenterY - w.Place.Height / 2.0, w.Place.Width, w.Place.Height); s.Real = w.Place; }
                else if (back) { s.Fresh = s.Back = true; s.Aside = s.Under = false; s.Real = w.Place; }
                else if (s.Under) { if (s.Place.Width != w.Place.Width || s.Place.Height != w.Place.Height) s.Place = s.Place with { Width = w.Place.Width, Height = w.Place.Height }; s.Real = w.Place; }      // below the cover it may stand anywhere, only its size counts
                else if (!w.Place.Like(s.Real) && s.Zoomed && IsZoomed(w.Handle) && (s.Aside || at.On(s.Real).Area is var full && (Math.Abs(s.Real.Left - full.Left) > 100 || Math.Abs(s.Real.Top - full.Top) > 120))) { s.Place = s.Place with { Width = w.Place.Width, Height = w.Place.Height }; s.Real = w.Place; s.Aside = false; Untidy = true; }
                else if (!w.Place.Like(s.Real))
                {
                    bool seen = areas.Any(a => a.Meets(w.Place)); if (!seen && s.Aside) s.Place = s.Place with { Width = w.Place.Width, Height = w.Place.Height };
                    else { if (seen && at != there) { at.Spots.Remove(w.Key); at = there; at.Spots[w.Key] = s; (s.X, s.Y) = (at.X, at.Y); } s.Place = at.OnGround(w.Place); s.Aside = !seen; s.Touched |= !s.Fresh; }
                    s.Real = w.Place;
                }
            }
            s.Window = w; s.Zoomed = !w.Minimized && IsZoomed(w.Handle); s.Fixed = live && !w.Minimized && !s.Aside && FillsScreen(w.Handle); if (s.Fixed) { s.Place = at.OnGround(w.Place); s.Real = w.Place; s.Fresh = s.Under = false; } at.Present.Add(s);
        }
        foreach (var g in Grounds) foreach (var s in g.Spots.Values.Where(s => !g.Present.Contains(s)).ToList()) { GetWindowThreadProcessId(s.Key.Handle, out uint pid); if (pid != s.Key.ProcessId) g.Spots.Remove(s.Key); }
    }

    /// <summary>Waits until the windows are where they were sent. Usually that takes a few thousandths of a second.</summary>
    public static double Arrived(IReadOnlyList<Spot> moved, int longest = 250)
    {
        long start = Stopwatch.GetTimestamp(); double Ms() => Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        while (Ms() < longest) { if (moved.All(s => DwmGetWindowRect(s.Key.Handle, 9, out var r, 16) != 0 || r.Like(s.Real))) return Ms(); Thread.Sleep(1); }
        foreach (var s in moved) if (DwmGetWindowRect(s.Key.Handle, 9, out var r, 16) == 0 && !r.Like(s.Real)) Log.Write($"Ground: {Reports.ScreenNow.ProgramOf(s.Key.ProcessId)} is not where it should be: {r.Left},{r.Top} instead of {s.Real.Left},{s.Real.Top}"); return Ms();
    }

    // ---- the way back: every window onto the screen again

    /// <summary>
    /// The end of the endless ground: a window that nobody has moved goes back to where it was at the beginning, any other one that is not
    /// well in view comes onto its screen. Also windows in the dock and on other virtual desktops.
    /// </summary>
    public int Gather()
    {
        var areas = Areas; var moved = new List<Spot>(); int n = 0; foreach (var g in Grounds)
        {
            foreach (var p in g.Peeks) p.Dispose(); g.Peeks.Clear(); int step = 0;
            foreach (var s in g.Spots.Values)
            {
                if (s.Stuck || s.Window == null) continue; nint h = s.Key.Handle; bool home = !s.Touched && areas.Any(a => a.Meets(s.Home)); RECT to;
                if (IsIconic(h)) { var p = new WINDOWPLACEMENT { Length = 44 }; if (GetWindowPlacement(h, ref p) && !areas.Any(a => a.Meets(p.Normal))) { int w = p.Normal.Width, ht = p.Normal.Height; p.Normal = home ? s.Home with { Right = s.Home.Left + w, Bottom = s.Home.Top + ht } : Inside(w, ht, g.On(p.Normal).Work); p.Show = 7; SetWindowPlacement(h, ref p); n++; } continue; }
                if (DwmGetWindowRect(h, 9, out var now, 16) == 0) s.Real = now; s.Under = false; var on = g.On(s.Real).Work; if (IsZoomed(h)) { if (s.Real.Width > on.Width + 2 || s.Real.Height > on.Height + 2) on = g.On(s.Real).Area; to = new() { Left = on.Left, Top = on.Top }; } else if (home) to = s.Home; else if (g.Seen(s) > .6) continue; else to = Inside(s.Real.Width, s.Real.Height, on);
                if (Ground.Move(s, to)) { n++; moved.Add(s); } s.Aside = false;
                RECT Inside(int w, int ht, RECT k) { int d = 40 * (step++ % 8), l = Math.Max(k.Left, Math.Min(k.Left + (k.Width - w) / 2 + d, k.Right - w)), t = Math.Max(k.Top, Math.Min(k.Top + (k.Height - ht) / 2 + d, k.Bottom - ht)); return new() { Left = l, Top = t, Right = l + w, Bottom = t + ht }; }
            }
            (g.X, g.Y) = (0, 0);
        }
        Arrived(moved); Forget(); return n;
    }

    // ---- the memory on the disk

    sealed record Note(long Window, uint Process, string Screen, double[] Place, int[] Real, int[] Home, bool Touched, bool Aside); sealed record Notes(Dictionary<string, double[]> Views, List<Note> Windows);
    static int[] Four(RECT r) => [r.Left, r.Top, r.Right, r.Bottom]; static RECT Four(int[] a) => new() { Left = a[0], Top = a[1], Right = a[2], Bottom = a[3] };
    public void Save()
    {
        if (File == null) return; if (Grounds.All(g => g.X == 0 && g.Y == 0 && g.Spots.Values.All(s => !s.Aside))) { Forget(); return; }
        string text = JsonSerializer.Serialize(new Notes(Grounds.ToDictionary(g => g.Device, g => new[] { g.X, g.Y }), [.. Grounds.SelectMany(g => g.Spots.Values.Select(s => new Note(s.Key.Handle, s.Key.ProcessId, g.Device, [s.Place.X, s.Place.Y, s.Place.Width, s.Place.Height], Four(s.Real), Four(s.Home), s.Touched, s.Aside)))]));
        if (text == _written) return; try { System.IO.File.WriteAllText(File, text); _written = text; } catch (IOException e) { Log.Quiet(e); }
    }
    void Forget() { _written = ""; if (File != null) try { System.IO.File.Delete(File); } catch (IOException e) { Log.Quiet(e); } }
    /// <summary>What the last run has left, for example after a crash. True: there are windows of it.</summary>
    public bool Load()
    {
        if (File == null || !System.IO.File.Exists(File)) return false;
        try
        {
            var all = JsonSerializer.Deserialize<Notes>(System.IO.File.ReadAllText(File)); bool any = false; if (all == null) return false;
            foreach (var n in all.Windows)
            {
                nint h = (nint)n.Window; GetWindowThreadProcessId(h, out uint pid); if (pid != n.Process || !IsWindow(h)) continue; var g = Grounds.Find(g => g.Device == n.Screen) ?? Grounds[0]; if (all.Views.TryGetValue(g.Device, out var v)) (g.X, g.Y) = (v[0], v[1]);
                var key = new Layout.Key(h, pid); g.Spots[key] = new(key) { Place = new(n.Place[0], n.Place[1], n.Place[2], n.Place[3]), Real = Four(n.Real), Home = Four(n.Home), Touched = n.Touched, Aside = n.Aside, X = g.X, Y = g.Y }; any = true;
            }
            if (!any) Forget(); else Log.Write($"Ground: found the places of the last run, {all.Windows.Count} windows"); return any;
        }
        catch (Exception e) when (e is IOException or JsonException or IndexOutOfRangeException) { Log.Error("Ground: the notes of the last run cannot be read", e); return false; }
    }
}
