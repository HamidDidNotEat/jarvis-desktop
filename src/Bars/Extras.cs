using System.Runtime.InteropServices;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Bars;

/// <summary>A nearly invisible line of pixels at the edge of the screen. When the mouse stays there for a moment, it calls the bar or the dock. A click goes on to the window below.</summary>
/// <param name="touched">True: the mouse has come. False: it has left.</param>
sealed class Edge(Action<bool> touched) : Sheet(0, 1)
{
    [DllImport("user32.dll")] static extern void mouse_event(uint what, int x, int y, int data, nint extra); bool _passing;
    public void At(RECT r) { if (Paper == null || !r.Equals(Place)) Show(r); }
    protected override void Paint(Paper p) => p.Fill(Box.At(0, 0, p.Width, p.Height), 0, 0x02000000);
    protected override void MouseAt(int x, int y) => touched(true); protected override void MouseLeft() => touched(false);
    protected override void Pressed(bool down) { if (down) Pass(2); }
    protected override void Clicked(int button, int x, int y) { if (button == 1 && !Hidden) { Pass(8); mouse_event(0x10, 0, 0, 0, 0); } }
    void Pass(uint press) { if (Hidden) return; _passing = true; touched(false); ShowWindow(Hwnd, 0); mouse_event(press, 0, 0, 0, 0); }
    /// <summary>It was out of the way for a click, and the click is over.</summary>
    public void Back() { if (!_passing || GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0) return; _passing = false; if (Wanted) ShowWindow(Hwnd, 4); } public bool Passing => _passing;
}

/// <summary>
/// The Windows taskbar while our own bar or dock is there. "Hides itself" alone is not enough: it leaves a line at the edge and comes up
/// whenever the mouse is there. So it is hidden completely, and once more each time Explorer shows it. At the end it is back as it was.
/// </summary>
sealed class Taskbars : IDisposable
{
    delegate void Event(nint hook, uint what, nint h, int thing, int child, uint thread, uint time); [DllImport("user32.dll")] static extern nint SetWinEventHook(uint from, uint to, nint module, Event e, uint process, uint thread, uint flags); [DllImport("user32.dll")] static extern bool UnhookWinEvent(nint hook);
    readonly Event _event; nint _hook; uint _of; bool _once; long _since; public Taskbars() { _event = (_, _, h, thing, _, _, _) => { if (thing == 0 && !_once && Is(h)) Hide(h); }; }
    static bool Is(nint h) => ClassOf(h) is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd"; static void Hide(nint h) => ShowWindowAsync(h, 0);
    public static List<nint> All() { var l = new List<nint>(); foreach (string c in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" }) for (nint h = 0; (h = FindWindowEx(0, h, c, null)) != 0;) l.Add(h); return l; }
    public void Hide()
    {
        _once = false; var all = All(); if (all.Count == 0) return; GetWindowThreadProcessId(all[0], out uint pid); if (pid != _of) { if (_hook != 0) UnhookWinEvent(_hook); _hook = SetWinEventHook(0x8002, 0x8002, 0, _event, _of = pid, 0, 0); Log.Write($"Bar: the Windows taskbar is hidden ({all.Count})"); } foreach (nint h in all) if (IsWindowVisible(h)) Hide(h);
    }
    /// <summary>The user wants its small icons: it may come up now.</summary>
    public void Once() { _once = true; _since = Environment.TickCount64; foreach (nint h in All()) ShowWindowAsync(h, 8); }
    /// <summary>It may be there, and has not gone back yet.</summary>
    public bool Out { get { if (!_once) return false; if (Environment.TickCount64 - _since < 1500) return true; nint front = GetForegroundWindow(); if (Is(front) || ClassOf(front) is "TopLevelWindowForOverflowXamlIsland" or "NotifyIconOverflowWindow") return true; foreach (nint h in All()) { var i = new MONITORINFOEX { Size = 104 }; if (GetWindowRect(h, out var r) && GetMonitorInfo(MonitorFromRect(ref r, 2), ref i) && r.Top < i.Monitor.Bottom - 12) return true; } return false; } }
    /// <summary>All taskbars can be seen again.</summary>
    public static void Show() { foreach (nint h in All()) if (!IsWindowVisible(h)) ShowWindowAsync(h, 8); }
    public void Dispose() { if (_hook != 0) UnhookWinEvent(_hook); _hook = 0; Show(); Log.Write("Bar: the Windows taskbar is back"); }
}

/// <summary>The small name next to the thing under the mouse. The mouse goes through it.</summary>
sealed class Tag(Bars all, bool above) : Sheet(0, above ? 1 : -1, mouse: false)
{
    string _text = ""; Stage _at = all.Main; protected override bool Fades => true;
    float U(double n) => (float)(n * _at.Unit); Font Font => new("Segoe UI Variable Text", 400, MathF.Round(U(13)));
    /// <param name="at">The middle of its lower edge (above) or of its upper edge (below).</param>
    public void Say(Stage stage, string text, POINT at)
    {
        _at = stage; if (text.Length > 70) text = text[..68] + "..."; _text = text; int w = (int)MathF.Ceiling(Ink.Measure(text, Font) + U(22)), h = (int)U(28); var m = stage.Screen; int x = Math.Clamp(at.X - w / 2, m.Left + 6, Math.Max(m.Left + 6, m.Right - w - 6)), y = above ? at.Y - h : at.Y;
        Show(new() { Left = x, Top = y, Right = x + w, Bottom = y + h }); Come(true);
    }
    protected override void Paint(Paper p) { var b = Box.At(0, 0, p.Width, p.Height); p.Fill(b, U(8), 0xF0121315); p.Line(b, U(8), 1, 0x2EFFFFFF); p.Text(_text, Font, b, 0xFFF1F3F0, Side.Middle); }
}

/// <summary>A short list of actions in the style of the bar. It takes the focus: arrows, Enter and Esc work, and a click somewhere else closes it.</summary>
sealed class Menu(Bars all, bool above) : Sheet(0, above ? 1 : -1)
{
    /// <summary>Danger = Windows would end programs: such a line has to be clicked twice.</summary>
    public sealed record Line(string Icon, string Text, Action Do, bool Danger = false);
    Stage _at = all.Main; public Stage On => _at; Line[] _lines = []; string? _title; int _over = -1, _sure = -1; nint _before; bool _open; protected override bool Fades => true; protected override (double X, double Y)? Drop => (.5, above ? 1 : 0);
    float U(double n) => (float)(n * _at.Unit); float RowHeight => U(38); float Top => U(7) + (_title == null ? 0 : U(30)); Font Font => new("Segoe UI Variable Text", 400, MathF.Round(U(14))); Font Small => new("Segoe UI Variable Text", 600, MathF.Round(U(12.5)));
    public bool IsOpen => _open;

    /// <param name="at">The middle of the edge that touches the bar or the dock.</param>
    public void Open(Stage stage, POINT at, string? title, params Line[] lines)
    {
        if (_open) { Close(true); return; } _at = stage; (_lines, _title, _over, _sure, _before, _open) = (lines, title, -1, -1, GetForegroundWindow(), true);
        float widest = Math.Max(title == null ? 0 : Ink.Measure(title, Small), lines.Max(l => Ink.Measure(l.Danger ? "Click again: " + l.Text.ToLowerInvariant() : l.Text, Font) + U(29)));
        int w = (int)Math.Clamp(widest + U(36), U(150), U(420)), h = (int)(Top + lines.Length * RowHeight + U(7)); var m = stage.Screen; int x = Math.Clamp(at.X - w / 2, m.Left + 8, m.Right - w - 8), y = above ? at.Y - h : at.Y;
        Show(new() { Left = x, Top = y, Right = x + w, Bottom = y + h }); Come(true); if (!Hidden) SetForegroundWindow(Hwnd);
    }
    public void Close(bool back) { if (!_open) return; _open = false; Come(false); if (back && !Hidden && IsWindow(_before)) SetForegroundWindow(_before); all.Soon(150); }

    protected override void Paint(Paper p)
    {
        var b = Box.At(0, 0, p.Width, p.Height); p.Fill(b, U(14), 0xFF000000 | Mix(all.Style.Tint, 0x0C0D0E, .55)); p.Line(b, U(14), MathF.Max(1, MathF.Round(U(1.5))), 0x33FFFFFF);
        if (_title != null) p.Text(_title, Small, Box.At(U(18), U(9), p.Width - U(36), U(26)), 0xB4F1F3F0);
        for (int i = 0; i < _lines.Length; i++)
        {
            var row = Box.At(U(7), Top + i * RowHeight, p.Width - U(14), RowHeight); bool sure = i == _sure; uint ink = _lines[i].Danger ? 0xFFFFB59Cu : 0xFFF1F3F0u; if (i == _over || sure) p.Fill(row, U(8), sure ? 0xFFFFB59Cu : 0x20FFFFFFu); if (sure) ink = 0xFF2A0F07;
            p.Icon(_lines[i].Icon, row.Left + U(10), row.CenterY - U(9.5), U(19), ink); p.Text(sure ? "Click again: " + _lines[i].Text.ToLowerInvariant() : _lines[i].Text, Font, new(row.Left + U(39), row.Top, row.Right, row.Bottom), ink);
        }
    }
    internal static uint Mix(uint a, uint b, double k) { uint One(int s) => (uint)Math.Round((a >> s & 255) * (1 - k) + (b >> s & 255) * k) << s; return One(16) | One(8) | One(0); }
    int At(int y) { int i = (int)MathF.Floor((y - Top) / RowHeight); return i >= 0 && i < _lines.Length ? i : -1; }
    void Over(int i) { if (i == _over) return; _over = i; _sure = -1; Show(Place); }
    void Take(int i) { if (i < 0 || !_open) return; if (_lines[i].Danger && _sure != i) { _over = _sure = i; Show(Place); return; } var what = _lines[i].Do; Close(true); what(); }
    protected override void MouseAt(int x, int y) => Over(At(y));
    protected override void MouseLeft() => Over(-1);
    protected override void Clicked(int button, int x, int y) { if (button == 0) Take(At(y)); }
    protected override void Key(int key) { int n = _lines.Length; switch (key) { case 0x1B: Close(true); break; case 0x26: Over((_over < 0 ? n : _over + n - 1) % n); break; case 0x28: Over((_over + 1) % n); break; case 0x0D or 0x20: Take(_over); break; } }
    protected override void Left() => Close(false);
}
