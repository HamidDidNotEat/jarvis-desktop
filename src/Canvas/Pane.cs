using System.Runtime.InteropServices;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Canvas;

/// <summary>
/// The empty desktop as something one can grab: an invisible window directly above the desktop and below all other windows. It has no
/// picture at all, so it costs no memory and no power. It has holes where the desktop icons are: those belong to Explorer as always.
/// </summary>
sealed class Pane : IDisposable
{
    const uint NoPicture = 0x00200000; readonly bool _hidden; readonly Drops? _drops; List<RECT> _holes = []; bool _gone;
    public readonly nint Hwnd; public readonly Ground Ground;

    /// <param name="dragged">Something is dragged over the desktop. It is meant for Explorer, so the pane has to step aside.</param>
    public Pane(string windowClass, Ground ground, bool hidden, Action<Pane> dragged)
    {
        (Ground, _hidden) = (ground, hidden); var a = ground.Area; Hwnd = CreateWindowEx(NoPicture | ToolWindow | NoActivate, windowClass, "", Popup, a.Left, a.Top, a.Width, a.Height, 0, 0, GetModuleHandle(0), 0);
        if (!Log.Ok(Hwnd != 0, $"Ground: create the pane for {a.Left},{a.Top} {a.Width}x{a.Height}")) return; if (hidden) Flag(Hwnd, 13, true); else _drops = Drops.On(Hwnd, () => dragged(this)); ShowWindow(Hwnd, 4); Down();
    }
    /// <summary>Directly above the desktop. Explorer sometimes brings its own windows there, for example after a restart.</summary>
    public void Down() => SetWindowPos(Hwnd, 1, 0, 0, 0, 0, 0x13);
    /// <summary>Whatever Windows wants to do with the order of the windows: this one stays the lowest.</summary>
    public static void KeepLow(nint windowPos) { var p = Marshal.PtrToStructure<WINDOWPOS>(windowPos); if ((p.Flags & 0x4) != 0) return; p.After = 1; p.Flags |= 0x10; Marshal.StructureToPtr(p, windowPos, false); }

    /// <summary>Where the desktop icons are now, in pixels of the whole desktop.</summary>
    public void Holes(List<RECT> icons)
    {
        var mine = icons.Where(i => i.Meets(Ground.Area)).ToList(); if (mine.SequenceEqual(_holes)) return; _holes = mine; if (!_gone) Shape();
    }
    void Shape()
    {
        var a = Ground.Area; nint all = CreateRectRgn(0, 0, a.Width, a.Height); foreach (var h in _holes) { nint hole = CreateRectRgn(h.Left - a.Left, h.Top - a.Top, h.Right - a.Left, h.Bottom - a.Top); CombineRgn(all, all, hole, 4); DeleteObject(hole); }
        SetWindowRgn(Hwnd, all, false);                                                      // from now on the region belongs to Windows
    }
    /// <summary>Steps aside while something is dragged, and comes back.</summary>
    public bool Gone { get => _gone; set { if (_gone == value) return; _gone = value; if (value) SetWindowRgn(Hwnd, CreateRectRgn(0, 0, 0, 0), false); else { Shape(); Down(); } } }
    public bool Hidden => _hidden;
    public void Dispose() { _drops?.Dispose(); if (Hwnd != 0) DestroyWindow(Hwnd); }
}

/// <summary>The part of a window that sticks out to the neighbour screen. The real window would lie on both screens, so it waits outside, and its live picture stands here. A click brings the window in.</summary>
sealed class Peek : IDisposable
{
    public readonly nint Hwnd; public readonly Spot Spot; public readonly Ground Ground; public readonly RECT Part; readonly nint _picture;
    public Peek(string windowClass, Ground ground, Spot spot, RECT part, bool hidden)
    {
        (Ground, Spot, Part) = (ground, spot, part); var full = ground.OnScreen(spot.Place); Hwnd = CreateWindowEx(ToolWindow | NoActivate, windowClass, "", Popup, part.Left, part.Top, part.Width, part.Height, 0, 0, GetModuleHandle(0), 0); if (Hwnd == 0) return;
        int square = 1; DwmSetWindowAttribute(Hwnd, 33, ref square, 4); Flag(Hwnd, 3, true); if (hidden) Flag(Hwnd, 13, true); if (DwmRegisterThumbnail(Hwnd, spot.Key.Handle, out _picture) != 0) { _picture = 0; return; }
        var p = new ThumbnailProperties { Flags = 1 | 2 | 4 | 8, Opacity = 255, Visible = 1, Destination = new() { Right = part.Width, Bottom = part.Height }, Source = new() { Left = part.Left - full.Left, Top = part.Top - full.Top, Right = part.Right - full.Left, Bottom = part.Bottom - full.Top } }; DwmUpdateThumbnailProperties(_picture, ref p);
        SetWindowPos(Hwnd, 1, 0, 0, 0, 0, 0x13); ShowWindow(Hwnd, 4);
    }
    public void Dispose() { if (_picture != 0) DwmUnregisterThumbnail(_picture); if (Hwnd != 0) DestroyWindow(Hwnd); }
}

/// <summary>
/// Files that are dragged over the desktop must reach Explorer. Windows only asks the window under the mouse, so the pane has to notice it
/// and step aside. This is the smallest possible "drop target": it takes nothing, it only tells that something has come.
/// </summary>
sealed unsafe class Drops : IDisposable
{
    [DllImport("ole32.dll")] static extern int OleInitialize(nint no); [DllImport("ole32.dll")] static extern int RegisterDragDrop(nint h, void* target); [DllImport("ole32.dll")] static extern int RevokeDragDrop(nint h);
    static readonly void** Table = Make(); static readonly Dictionary<nint, Action> Waiting = []; readonly nint _hwnd; readonly nint* _me;
    Drops(nint hwnd, nint* me) { _hwnd = hwnd; _me = me; }

    static void** Make()
    {
        var t = (void**)NativeMemory.Alloc(7, (nuint)sizeof(void*)); t[0] = (delegate* unmanaged<void*, Guid*, void**, int>)&Ask; t[1] = (delegate* unmanaged<void*, uint>)&Count; t[2] = (delegate* unmanaged<void*, uint>)&Count;
        t[3] = (delegate* unmanaged<void*, void*, uint, long, uint*, int>)&Enter; t[4] = (delegate* unmanaged<void*, uint, long, uint*, int>)&Over; t[5] = (delegate* unmanaged<void*, int>)&Leave; t[6] = (delegate* unmanaged<void*, void*, uint, long, uint*, int>)&Dropped; return t;
    }
    public static Drops? On(nint hwnd, Action come)
    {
        int ready = OleInitialize(0); if (ready < 0) { Log.Hr(ready, "Ground: drag and drop is not available"); return null; } var me = (nint*)NativeMemory.Alloc(1, (nuint)sizeof(nint)); *me = (nint)Table; int hr = RegisterDragDrop(hwnd, me); if (Log.Hr(hr, "Ground: listen for dragged files") != 0) { NativeMemory.Free(me); return null; }
        Waiting[(nint)me] = come; return new(hwnd, me);
    }
    static readonly Guid Unknown = new("00000000-0000-0000-C000-000000000046"), Target = new("00000122-0000-0000-C000-000000000046");
    [UnmanagedCallersOnly] static int Ask(void* me, Guid* iid, void** o) { bool yes = *iid == Unknown || *iid == Target; *o = yes ? me : null; return yes ? 0 : unchecked((int)0x80004002); }
    [UnmanagedCallersOnly] static uint Count(void* me) => 1;                                 // it lives as long as the pane
    [UnmanagedCallersOnly] static int Enter(void* me, void* data, uint keys, long at, uint* effect) { *effect = 0; try { if (Waiting.TryGetValue((nint)me, out var come)) come(); } catch (Exception e) { Log.Error("Ground: dragged files", e); } return 0; }
    [UnmanagedCallersOnly] static int Over(void* me, uint keys, long at, uint* effect) { *effect = 0; return 0; }
    [UnmanagedCallersOnly] static int Leave(void* me) => 0;
    [UnmanagedCallersOnly] static int Dropped(void* me, void* data, uint keys, long at, uint* effect) { *effect = 0; return 0; }
    public void Dispose() { _ = RevokeDragDrop(_hwnd); Waiting.Remove((nint)_me); NativeMemory.Free(_me); }
}
