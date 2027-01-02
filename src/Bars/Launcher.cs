using System.Runtime.InteropServices;
using static JarvisDesktop.Canvas.Native;

namespace JarvisDesktop.Bars;

/// <summary>
/// The launcher of the video: a panel at the bottom, over the dock. Type to find a program, a setting or a command; &gt; runs, / finds files,
/// : finds emoji. It is only there while it is open. Afterwards its list and its icons are thrown away again.
/// </summary>
sealed class Launcher : Sheet
{
    [DllImport("user32.dll")] static extern bool OpenClipboard(nint h); [DllImport("user32.dll")] static extern bool CloseClipboard(); [DllImport("user32.dll")] static extern nint GetClipboardData(uint f); [DllImport("kernel32.dll")] static extern nint GlobalLock(nint m); [DllImport("kernel32.dll")] static extern bool GlobalUnlock(nint m); [DllImport("user32.dll")] static extern short GetKeyState(int k);
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint Type; public ushort Key, Scan; public uint Flags, Time; public nint Extra; public long Rest; } [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] all, int size);
    const int Rows = 7; const uint White = 0xFFF1F3F0, Soft = 0xC4F1F3F0; const string Hint = "Search apps  ·  > run  ·  : emoji  ·  / files";
    readonly Bars _all; readonly AppList _list; readonly IconStore _icons; readonly Func<string, System.Diagnostics.Process?> _start; readonly string _folder; Stage _at; string _text = ""; List<Found> _found = []; int _chosen, _first, _over = -1, _sure = -1; bool _open, _whole, _fetching; nint _before; Picture? _glass; Box _glassAt; double _wheel;
    float U(double n) => (float)(n * _at.Unit); Font F(double size, int weight = 400) => new("Segoe UI Variable Text", weight, MathF.Round(U(size))); int IconSize => (int)MathF.Round(U(28)); float RowTop => U(70); float RowHeight => U(52);
    protected override (double X, double Y)? Drop => (.5, .8);
    public bool IsOpen => _open; public Stage At => _at;

    public Launcher(Bars all, string folder, Func<string, System.Diagnostics.Process?> start) : base(0, 1)
    {
        (_all, _folder, _start, _at) = (all, Path.Combine(folder, "launcher"), start, all.Main); _list = new(_folder); _icons = new(_folder, start, () => { if (_open) Show(Place); });
        if (_list.Old) Renew();
    }
    /// <summary>A new list of programs, made on the side. The old one is used until then. While somebody waits in front of the launcher, it fills up step by step.</summary>
    void Renew()
    {
        if (_fetching) return; _fetching = true; int size = IconSize; ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            try
            {
                using var h = _start($"--apps \"{_folder}\" {size}"); var seen = _list.Written; int icons = 0;
                for (int i = 0; h != null && !h.WaitForExit(400); i++) { if (i > 600) { h.Kill(); break; } if (_list.Written is var now && now != seen) { seen = now; Bars.OnMain(Fresh); } else if (_open && ++icons % 4 == 0) Bars.OnMain(() => { if (_open) { _icons.Clear(); Show(Place); } }); }
            }
            catch (Exception e) { Log.Error("Programs", e); }
            Bars.OnMain(() => { _fetching = false; Fresh(); });
        }, null);
        void Fresh() { if (!_open) return; string? was = _chosen < _found.Count ? _found[_chosen].Target : null; _list.Load(); _icons.Clear(); int first = _first; Find(); if (was != null && _found.FindIndex(f => f.Target == was) is > 0 and var at) { _first = Math.Min(first, Math.Max(0, _found.Count - Rows)); Choose(at); } }
    }
    public void Open(Stage at)
    {
        if (_open) { Close(true); return; } (_at, _text, _open, _whole, _before) = (at, "", true, false, GetForegroundWindow()); _list.Load(); Log.Write($"Launcher: opened by keyboard or click, list age {(DateTime.UtcNow - _list.Written).TotalMinutes:0.0} minutes"); if (_list.Old) Renew(); _glass?.Dispose(); _glass = null;
        int w = (int)U(660), h = (int)(RowTop + Rows * RowHeight + U(10)); var m = at.Screen; int below = _all.OwnEdge ? m.Bottom : at.Work.Bottom, x = m.Left + (m.Width - w) / 2, y = below - (int)U(12) - h; Find(new() { Left = x, Top = y, Right = x + w, Bottom = y + h });
        Come(true); if (!Hidden) SetForegroundWindow(Hwnd); _all.Soon(1);
    }
    public void Close(bool back)
    {
        if (!_open) return; _open = false; Log.Write($"Launcher: closed {(back ? "by Escape or choice" : "by click outside")}, typed characters {_text.Length}, results {_found.Count}"); Come(false); if (back && !Hidden && IsWindow(_before)) SetForegroundWindow(_before); _list.Forget(); _found = []; _all.Soon(60);
    }

    void Find(RECT? place = null) { _found = _list.Find(_text);  (_chosen, _first, _over, _sure, _wheel) = (0, 0, -1, -1, 0); Show(place ?? Place); _icons.Fetch(); }
    void Choose(int i, bool wrap = false)
    {
        if (_found.Count == 0) return; _chosen = wrap ? (i % _found.Count + _found.Count) % _found.Count : Math.Clamp(i, 0, _found.Count - 1); _sure = -1; if (_chosen < _first) _first = _chosen; if (_chosen >= _first + Rows) _first = _chosen - Rows + 1; Show(Place); _icons.Fetch();
    }
    void Scroll(int rows) { int f = Math.Clamp(_first + rows, 0, Math.Max(0, _found.Count - Rows)); if (f == _first) return; _first = f; _chosen = Math.Clamp(_chosen, _first, _first + Rows - 1); _over = -1; Show(Place); _icons.Fetch(); }

    protected override void Paint(Paper p)
    {
        var style = _all.Style; var body = Box.At(0, 0, p.Width, p.Height); float r = U(22), line = MathF.Max(1, MathF.Round(U(2)));
        if (style.Glass && _all.Glass != null) { _glass ??= _all.Glass.Piece(Place.Left, Place.Top, p.Width, p.Height, style.Tint, out _glassAt); p.Fill(body, r, _glass, _glassAt); } else p.Fill(body, r, 0xFF000000 | style.Tint);
        p.Line(body, r, line, 0x42FFFFFF); var field = Box.At(U(12), U(12), p.Width - U(24), U(48)); p.Fill(field, U(14), 0xE6000000 | Menu.Mix(style.Tint, 0x0A0B0C, .72)); p.Icon("search", field.Left + U(15), field.CenterY - U(10), U(20), White);
        var font = F(16); float x = field.Left + U(48), room = field.Right - x - U(16); if (_text.Length == 0) p.Text(Hint, font, new(x, field.Top, field.Right - U(12), field.Bottom), Soft);
        float width = _text.Length == 0 ? 0 : Ink.Measure(_text, font); string shown = _text; while (width > room && shown.Length > 1) { shown = shown[1..]; width = Ink.Measure(shown, font); }
        if (_whole && shown.Length > 0) p.Fill(Box.At(x - U(3), field.CenterY - U(13), width + U(6), U(26)), U(5), 0x80000000 | style.Accent); if (shown.Length > 0) p.Text(shown, font, Box.At(x, field.Top, room + 4, field.Height), White); p.Fill(Box.At(x + width + (shown.Length > 0 ? 1 : -U(2)), field.CenterY - U(11), MathF.Max(2, U(1.6)), U(22)), 0, 0xFF000000 | style.Accent);

        if (_found.Count == 0) p.Text(_fetching ? "One moment, the list of programs is being made." : _text.Length > 0 && _text[0] == ':' ? "No emoji with this name." : _text.Length > 0 && _text[0] == '>' ? "Type a command, for example  > notepad" : "Nothing found.", F(14.5), Box.At(0, RowTop, p.Width, Rows * RowHeight), Soft, Side.Middle);
        for (int n = 0; n < Rows && _first + n < _found.Count; n++)
        {
            var f = _found[_first + n]; int i = _first + n; var row = Box.At(U(12), RowTop + n * RowHeight + 1, p.Width - U(24), RowHeight - 2); if (i == _chosen) p.Fill(row, U(12), 0x52000000 | style.Accent); else if (i == _over) p.Fill(row, U(12), 0x40000000);
            var tile = Box.At(row.Left + U(9), row.CenterY - U(19), U(38), U(38)); p.Fill(tile, U(11), 0x4D000000); bool sure = i == _sure;
            if (f.Kind == Kind.Emoji) p.Text(f.Target, new("Segoe UI Emoji", 400, MathF.Round(U(21))), tile, White, Side.Middle);
            else if (f.Icon != null) p.Icon(f.Icon, tile.CenterX - U(10.5), tile.CenterY - U(10.5), U(21), f.Danger ? 0xFFFFB59C : White);
            else if (_icons.Get(f.Target, IconSize) is { } icon) p.Show(icon, Box.At(MathF.Round(tile.CenterX - IconSize / 2f), MathF.Round(tile.CenterY - IconSize / 2f), IconSize, IconSize));
            else p.Text(f.Name[..1].ToUpperInvariant(), F(17, 600), tile, Soft, Side.Middle);
            float left = tile.Right + U(13); p.Text(sure ? "Press again: " + f.Name.ToLowerInvariant() : f.Name, F(15, 600), new(left, row.CenterY - U(20), row.Right - U(12), row.CenterY + U(1)), f.Danger ? 0xFFFFC9B5 : White); p.Text(sure ? "All programs will be closed" : f.Kind == Kind.App && _all.Has(f.Target) ? "In the dock  ·  " + f.About : f.About, F(12.5), new(left, row.CenterY + U(.5), row.Right - U(12), row.CenterY + U(19)), i == _chosen ? 0xE6F1F3F0 : Soft);
        }
        if (_found.Count > Rows) { float all = Rows * RowHeight - U(12), part = MathF.Max(U(26), all * Rows / _found.Count), y = RowTop + U(6) + (all - part) * _first / (_found.Count - Rows); p.Fill(Box.At(p.Width - U(8), y, U(3), part), U(1.5), 0x66FFFFFF); }
    }

    void Take(int i, bool administrator = false)
    {
        if (i < 0 || i >= _found.Count || !_open) return; var f = _found[i]; if (f.Danger && _sure != i) { _chosen = _sure = i; Show(Place); return; } Log.Write($"Launcher: choice {f.Kind} selected"); _list.Count(f); var before = _before; Close(f.Kind is Kind.Emoji or Kind.Command);
        if (Hidden && f.Target is not ("canvas" or "window")) { Bars.Report($"Would do {f.Kind} with {f.Target.Length} letters"); return; }
        switch (f.Kind)
        {
            case Kind.Command: _all.Command(f.Target); break; case Kind.Page: Apps.Start(f.Target[..f.Target.IndexOf('|')]); break; case Kind.Run: var (file, more) = Split(f.Target); Apps.Start(file, more, administrator); break;
            case Kind.Emoji: if (IsWindow(before)) Type(f.Target); break; default: Apps.Start(f.Target, null, administrator); break;
        }
    }
    /// <summary>"C:\My tools\a.exe" -x  or  notepad notes.txt: the program and the rest.</summary>
    internal static (string File, string? More) Split(string text)
    {
        text = Environment.ExpandEnvironmentVariables(text.Trim()); if (text.StartsWith('"')) { int e = text.IndexOf('"', 1); return e < 0 ? (text.Trim('"'), null) : (text[1..e], text[(e + 1)..].Trim() is { Length: > 0 } r ? r : null); }
        if (File.Exists(text) || Directory.Exists(text)) return (text, null); int s = text.IndexOf(' '); return s < 0 ? (text, null) : (text[..s], text[(s + 1)..].Trim());
    }
    /// <summary>Types a text into the window in front, letter by letter, like a keyboard.</summary>
    static void Type(string text) { var all = text.SelectMany(c => new[] { new INPUT { Type = 1, Scan = c, Flags = 4 }, new INPUT { Type = 1, Scan = c, Flags = 6 } }).ToArray(); Thread.Sleep(60); SendInput((uint)all.Length, all, Marshal.SizeOf<INPUT>()); }

    protected override void Key(int key)
    {
        bool ctrl = GetKeyState(0x11) < 0, shift = GetKeyState(0x10) < 0;
        switch (key)
        {
            case 0x1B: Close(true); break; case 0x0D: Take(_chosen, ctrl && shift); break;
            case 0x26: Choose(_chosen - 1, true); break; case 0x28: Choose(_chosen + 1, true); break; case 0x09: Choose(_chosen + (shift ? -1 : 1), true); break; case 0x21: Choose(_chosen - Rows); break; case 0x22: Choose(_chosen + Rows); break; case 0x24 when _text.Length == 0 || ctrl: Choose(0); break; case 0x23 when _text.Length == 0 || ctrl: Choose(_found.Count - 1); break;
            case 0x08: if (_text.Length == 0) break; if (_whole) _text = ""; else if (ctrl) { string t = _text.TrimEnd(); int cut = t.LastIndexOf(' '); _text = cut < 0 ? "" : t[..(cut + 1)]; } else _text = _text[..^(char.IsLowSurrogate(_text[^1]) && _text.Length > 1 ? 2 : 1)]; _whole = false; Find(); break;
            case 0x41 when ctrl: if (_text.Length > 0) { _whole = true; Show(Place); } break;
            case 0x56 when ctrl: if (Clip() is { Length: > 0 } c) { _text = (_whole ? "" : _text) + c; _whole = false; Find(); } break;
        }
    }
    protected override void Letter(char c) { if (c < ' ' || c == 127 || _text.Length > 200) return; _text = (_whole ? "" : _text) + c; _whole = false; Find(); }
    string? Clip()
    {
        if (!OpenClipboard(Hwnd)) return null; try { nint m = GetClipboardData(13); if (m == 0) return null; nint p = GlobalLock(m); if (p == 0) return null; try { string t = Marshal.PtrToStringUni(p) ?? ""; int end = t.AsSpan().IndexOfAny('\r', '\n'); return (end >= 0 ? t[..end] : t)[..Math.Min(200, end >= 0 ? end : t.Length)]; } finally { GlobalUnlock(m); } } finally { CloseClipboard(); }
    }

    int RowAt(int x, int y) { if (y < RowTop || x < 0 || x >= Place.Width) return -1; int i = _first + (int)((y - RowTop) / RowHeight); return i < _first + Rows && i < _found.Count ? i : -1; }
    protected override void MouseAt(int x, int y) { int i = RowAt(x, y); if (i == _over) return; _over = i; Show(Place); }
    protected override void MouseLeft() { if (_over < 0) return; _over = -1; if (_open) Show(Place); }
    /// <summary>A right click takes a program into the dock, or out of it.</summary>
    protected override void Clicked(int button, int x, int y) { if (button == 1 && RowAt(x, y) is >= 0 and var r && _found[r].Kind == Kind.App) { _all.Toggle(_found[r].Target); _chosen = r; Show(Place); } if (button == 0) { int i = RowAt(x, y); if (i >= 0) { if (_sure != i) _chosen = i; Take(i); } } }
    protected override void Wheel(int steps, int x, int y) => Scroll(-steps * 2);
    protected override void Left() => Close(false);
    /// <summary>It is out of view now: nothing of it stays in memory.</summary>
    protected override void Gone() { _glass?.Dispose(); _glass = null; _icons.Clear(); Let(); }
    /// <summary>For tests: type and press keys, and see what is found.</summary>
    internal void Try(string text) { _text = text; Find(); } internal List<Found> Results => _found; internal void Press(int key) => Key(key); internal bool Busy => _fetching; internal int Chosen => _chosen;
    public override void Dispose() { base.Dispose(); _glass?.Dispose(); _glass = null; _icons.Dispose(); }
}
