using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace JarvisDesktop.Settings;

/// <summary>
/// What Windows has its own function for: the desktop picture, the taskbar that hides itself, the animations, the accent color.
/// The real thing is WindowsItself. Tests put something else here, so they never touch the PC.
/// </summary>
public abstract class Os
{
    public abstract bool Effect(string name); public abstract void Effect(string name, bool on);
    /// <summary>What Windows has written down for an animation, for the next sign-in. Not always the same as now: a remote session switches animations off by itself. "-" = nothing is written, "=1" = the value 1, null = not known.</summary>
    public virtual string? Noted(string effect) => null; public virtual void Note(string effect, string noted) { }
    public abstract bool TaskbarHides { get; set; }
    /// <summary>The accent color and its darker sister for the Start menu, as Windows keeps them: 0xAABBGGRR.</summary>
    public abstract (uint Start, uint Accent) Accent { get; set; }
    /// <summary>"position=4", "color=000000", "kind=picture", then one line per screen: "id|file".</summary>
    public abstract string[] Picture { get; set; }
    /// <summary>Tells all programs that something has changed.</summary>
    public abstract void Announce(bool colors, bool taskbar);
    /// <summary>Gives Explorer a moment: it does some of these things a little later.</summary>
    public abstract void Settle();
}

public static class Live
{
    public const string Root = @"WINDOWS\", Desktop = Root + "Desktop", Effects = Root + "Effects", Taskbar = Root + "Taskbar", Colors = Root + "Colors", Shell = Root + "Terminal";
    public static Os Os = new WindowsItself();

    public static Saved Read(Place p) => p.Path switch
    {
        Effects => Flag(p, Os.Effect(p.Name)), Taskbar => Flag(p, Os.TaskbarHides), Desktop => new(p.Id, p.Path, p.Name, true, "Picture", Os.Picture, p.Path),
        Colors => new(p.Id, p.Path, p.Name, true, "Accent", [Os.Accent.Start.ToString("X8", CultureInfo.InvariantCulture), Os.Accent.Accent.ToString("X8", CultureInfo.InvariantCulture)], p.Path),
        Shell => Terminal.There ? new(p.Id, p.Path, p.Name, true, "Terminal", Terminal.Values, p.Path) : new(p.Id, p.Path, p.Name, false, null, null, p.Path),
        _ => throw new NotSupportedException("Unknown place " + p.Path)
    };
    static Saved Flag(Place p, bool on) => new(p.Id, p.Path, p.Name, true, "Flag", [on ? "1" : "0"], p.Path);

    public static void Write(Saved v)
    {
        switch (v.Path)
        {
            case Effects: Os.Effect(v.Name, v.Data![0] == "1"); if (v.Data.Length > 1) Os.Note(v.Name, v.Data[1]); break;
            case Taskbar: Os.TaskbarHides = v.Data![0] == "1"; break;
            case Colors: Os.Accent = (uint.Parse(v.Data![0], NumberStyles.HexNumber, CultureInfo.InvariantCulture), uint.Parse(v.Data[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture)); break;
            case Desktop: Os.Picture = Usable(v.Data!, Os.Picture); break;
            case Shell: if (v.Exists) Terminal.Write(v.Data![..3], v.Data.Length > 3 ? v.Data[3] : null); break;
            default: throw new NotSupportedException("Unknown place " + v.Path);
        }
    }

    // ---- the desktop picture: "id|file|copy". id * = every screen. copy = our spare of the file, for the day when the file itself is gone
    static string? Head(string[] d, string name) => d.FirstOrDefault(x => x.StartsWith(name + "=", StringComparison.Ordinal))?[(name.Length + 1)..];
    static IEnumerable<string[]> Screens(string[] d) => d.Where(x => x.Contains('|')).Select(x => x.Split('|'));
    static string FileFor(string[] wanted, string screen)
    {
        var all = Screens(wanted).ToList(); var s = all.FirstOrDefault(x => x[0] == screen) ?? all.FirstOrDefault(x => x[0] == "*") ?? all.FirstOrDefault(); if (s == null) return "";
        return s.Length > 2 && s[2].Length > 0 && !File.Exists(s[1]) ? s[2] : s[1];
    }
    /// <summary>The wanted picture for the screens that are there today, and for those that were there before.</summary>
    static string[] Usable(string[] wanted, string[] now) => [.. wanted.Where(x => !x.Contains('|')), .. Screens(now).Select(s => s[0]).Union(Screens(wanted).Select(s => s[0]).Where(id => id != "*")).Select(id => id + "|" + FileFor(wanted, id))];
    /// <summary>Is it already as wanted? Pictures and files are compared by what counts, everything else exactly.</summary>
    public static bool Same(Saved now, Saved wanted) => now.Path switch { Desktop => SamePicture(now, wanted), Effects => now.Data![0] == wanted.Data![0], Shell => !now.Exists || !wanted.Exists || now.Data![..3].SequenceEqual(wanted.Data![..3]), _ => now.SameAs(wanted) };
    /// <summary>Some original values are files. A spare copy of them goes next to the original values.</summary>
    public static Saved Keep(Saved v, string folder)
    {
        if (v.Path == Desktop) return KeepPictures(v, folder); if (v.Path == Effects && Os.Noted(v.Name) is { } noted) return v with { Data = [v.Data![0], noted] }; if (v.Path != Shell || !v.Exists) return v;
        string spare = Path.Combine(folder, "originals", "terminal.json"); Directory.CreateDirectory(Path.GetDirectoryName(spare)!); File.Copy(Terminal.File, spare, true); return v with { Data = [.. v.Data!, spare] };
    }
    static bool SamePicture(Saved now, Saved wanted) => Head(now.Data!, "kind") == Head(wanted.Data!, "kind") && Head(now.Data!, "folder") == Head(wanted.Data!, "folder") && (Head(now.Data!, "kind") == "color" ? Head(now.Data!, "color") == Head(wanted.Data!, "color") : Head(now.Data!, "position") == Head(wanted.Data!, "position"))
        && (Head(now.Data!, "kind") == "slideshow" || Screens(now.Data!).All(s => string.Equals(s[1], FileFor(wanted.Data!, s[0]), StringComparison.OrdinalIgnoreCase)));
    /// <summary>Copies the pictures themselves next to the original values. Some programs (Wallpaper Engine) throw their files away later.</summary>
    static Saved KeepPictures(Saved v, string folder)
    {
        var data = v.Data!.Select(x =>
        {
            var s = x.Split('|'); if (s.Length < 2 || s[1].Length == 0 || !File.Exists(s[1])) return x;
            try { string to = Path.Combine(folder, "originals", "wallpaper-" + Math.Abs((long)s[1].ToLowerInvariant().Aggregate(17, (h, c) => unchecked(h * 31 + c))) + Path.GetExtension(s[1])); Directory.CreateDirectory(Path.GetDirectoryName(to)!); File.Copy(s[1], to, true); return s[0] + "|" + s[1] + "|" + to; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Quiet(e); return x; }
        });
        return v with { Data = [.. data] };
    }
}

/// <summary>The real Windows. Function numbers come from winuser.h and shobjidl_core.h (Windows SDK), the two color functions are checked before use.</summary>
public sealed unsafe class WindowsItself : Os
{
    [StructLayout(LayoutKind.Sequential)] struct Pref { public uint Start, Accent; }
    [StructLayout(LayoutKind.Sequential)] struct AppBar { public int Size; public nint Hwnd; public uint Message, Edge; public int L, T, R, B; public nint Value; }
    [DllImport("uxtheme.dll", EntryPoint = "#120")] static extern int GetUserColorPreference(out Pref p, [MarshalAs(UnmanagedType.Bool)] bool reload);
    [DllImport("uxtheme.dll", EntryPoint = "#122")] static extern int SetUserColorPreference(in Pref p, [MarshalAs(UnmanagedType.Bool)] bool commit);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfoW(uint what, uint number, void* value, uint how);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint SendMessageTimeoutW(nint h, uint m, nint w, string l, uint flags, uint ms, out nint result);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowW(string cls, string? title);
    [DllImport("shell32.dll")] static extern nint SHAppBarMessage(uint message, ref AppBar d);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string name, void* context, in Guid iid, out void* item); [DllImport("shell32.dll")] static extern int SHCreateShellItemArrayFromShellItem(void* item, in Guid iid, out void* array);
    [DllImport("ole32.dll")] static extern int CoCreateInstance(in Guid cls, void* outer, uint where, in Guid iid, out void* o); [DllImport("ole32.dll")] static extern int CoInitializeEx(void* no, uint how);
    static void** T(void* o) => *(void***)o; static void Drop(void* o) { if (o != null) ((delegate* unmanaged<void*, uint>)T(o)[2])(o); }
    static void Ok(int hr) { if (hr < 0) throw new COMException("Windows refused it", hr); }

    // ---- animations
    public override bool Effect(string name)
    {
        if (name == "MinimizeAnimation") { var a = stackalloc int[2] { 8, 0 }; SystemParametersInfoW(0x48, 8, a, 0); return a[1] != 0; }
        int on = 0; SystemParametersInfoW(0x1042, 0, &on, 0); return on != 0;
    }
    public override void Effect(string name, bool on)
    {
        bool good; if (name == "MinimizeAnimation") { var a = stackalloc int[2] { 8, on ? 1 : 0 }; good = SystemParametersInfoW(0x49, 8, a, 3); } else good = SystemParametersInfoW(0x1043, 0, (void*)(nint)(on ? 1 : 0), 3);
        if (!good) throw new IOException("Windows did not change " + name + ", error " + Marshal.GetLastWin32Error());
    }

    const string Metrics = @"Control Panel\Desktop\WindowMetrics";
    public override string? Noted(string effect) { if (effect != "MinimizeAnimation") return null; using var k = Reg.User.OpenSubKey(Metrics); return k?.GetValue("MinAnimate") is { } v ? "=" + v : "-"; }
    public override void Note(string effect, string noted) { if (effect != "MinimizeAnimation") return; using var k = Reg.User.OpenSubKey(Metrics, true); if (noted == "-") k?.DeleteValue("MinAnimate", false); else k?.SetValue("MinAnimate", noted[1..], RegistryValueKind.String); }

    // ---- the taskbar
    /// <summary>Explorer writes down a little later whether the taskbar hides itself. If the PC stops before that, the taskbar would hide again after the next start. So "always there" is written at once.</summary>
    static void NoteAlwaysThere()
    {
        foreach (string name in new[] { "StuckRects3", "MMStuckRects3" }) { using var k = Reg.User.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\" + name, true); foreach (string v in k?.GetValueNames() ?? []) if (k!.GetValue(v) is byte[] { Length: > 8 } b && (b[8] & 1) != 0) { b[8] &= 0xFE; k.SetValue(v, b, RegistryValueKind.Binary); } }
    }
    static AppBar Bar() => new() { Size = sizeof(AppBar), Hwnd = FindWindowW("Shell_TrayWnd", null) };
    public override bool TaskbarHides { get { var d = Bar(); return ((int)SHAppBarMessage(4, ref d) & 1) != 0; } set { var d = Bar(); if (d.Hwnd == 0) throw new IOException("The taskbar is not there"); d.Value = value ? 1 : 2; SHAppBarMessage(10, ref d); if (!value) NoteAlwaysThere(); ShowTaskbars(); } }
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint FindWindowExW(nint parent, nint after, string cls, string? title); [DllImport("user32.dll")] static extern bool ShowWindowAsync(nint h, int how);
    /// <summary>While our own bar or dock is there, the app hides the taskbars completely. Here they come back, also when the app was killed.</summary>
    public static void ShowTaskbars() { foreach (string c in new[] { "Shell_TrayWnd", "Shell_SecondaryTrayWnd" }) for (nint h = 0; (h = FindWindowExW(0, h, c, null)) != 0;) ShowWindowAsync(h, 8); }

    // ---- the accent color. Windows has no official function for it. These two are what its own Settings use.
    const string Shades = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
    public override (uint Start, uint Accent) Accent
    {
        get { try { if (GetUserColorPreference(out var p, true) >= 0) return (p.Start, p.Accent); } catch (EntryPointNotFoundException oops) { Log.Quiet(oops); } return Written(); }
        set { try { var p = new Pref { Start = value.Start, Accent = value.Accent }; if (GetUserColorPreference(out _, false) >= 0) _ = SetUserColorPreference(p, true); } catch (EntryPointNotFoundException oops) { Log.Quiet(oops); } }   // without it the registry values alone still work, after the next sign-in at the latest
    }
    static (uint, uint) Written() { using var k = Reg.User.OpenSubKey(Shades); return (unchecked((uint)(k?.GetValue("StartColorMenu") as int? ?? 0)), unchecked((uint)(k?.GetValue("AccentColorMenu") as int? ?? 0))); }

    // ---- the desktop picture
    static void* Wallpaper() { _ = CoInitializeEx(null, 2); Ok(CoCreateInstance(new Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD"), null, 23, new Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), out var w)); return w; }
    static string Take(char* s) { if (s == null) return ""; var t = new string(s); Marshal.FreeCoTaskMem((nint)s); return t; }
    public override string[] Picture
    {
        get
        {
            void* w = Wallpaper();
            try
            {
                int position, state = 0; uint color, n; Ok(((delegate* unmanaged<void*, int*, int>)T(w)[11])(w, &position)); _ = ((delegate* unmanaged<void*, uint*, int>)T(w)[9])(w, &color); _ = ((delegate* unmanaged<void*, int*, int>)T(w)[17])(w, &state); Ok(((delegate* unmanaged<void*, uint*, int>)T(w)[6])(w, &n));
                var list = new List<string> { "position=" + position, "color=" + color.ToString("X6", CultureInfo.InvariantCulture) }; bool any = false; var at = stackalloc int[4];
                for (uint i = 0; i < n; i++) { char* id, f; if (((delegate* unmanaged<void*, uint, char**, int>)T(w)[5])(w, i, &id) < 0) continue; if (((delegate* unmanaged<void*, char*, int*, int>)T(w)[7])(w, id, at) != 0) { Take(id); continue; }   // Windows also remembers screens that are switched off
                    string file = ((delegate* unmanaged<void*, char*, char**, int>)T(w)[4])(w, id, &f) >= 0 ? Take(f) : ""; any |= file.Length > 0; list.Add(Take(id) + "|" + file); }
                string kind = "picture"; if ((state & 2) != 0) { kind = "slideshow"; if (Folder(w) is { } folder) list.Insert(2, "folder=" + folder); else kind = "picture"; } else if (!any) kind = "color"; list.Insert(2, "kind=" + kind); return [.. list];
            }
            finally { Drop(w); }
        }
        set
        {
            string Head(string name) => value.FirstOrDefault(x => x.StartsWith(name + "=", StringComparison.Ordinal))?[(name.Length + 1)..] ?? ""; var screens = value.Where(x => x.Contains('|')).Select(x => x.Split('|')).ToList(); void* w = Wallpaper();
            try
            {
                if (Head("kind") == "color") { uint c = uint.Parse(Head("color"), NumberStyles.HexNumber, CultureInfo.InvariantCulture); _ = ((delegate* unmanaged<void*, uint, int>)T(w)[8])(w, c); fixed (char* none = "") if (!SystemParametersInfoW(0x14, 0, none, 3)) throw new IOException("Windows did not remove the picture"); return; }
                Ok(((delegate* unmanaged<void*, int, int>)T(w)[10])(w, int.Parse(Head("position"), CultureInfo.InvariantCulture)));
                if (Head("kind") == "slideshow") { Ok(SHCreateItemFromParsingName(Head("folder"), null, new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"), out void* item)); int hr = SHCreateShellItemArrayFromShellItem(item, new Guid("b63ea76d-1f85-456f-a19c-48159efa858b"), out void* array); Drop(item); Ok(hr); hr = ((delegate* unmanaged<void*, void*, int>)T(w)[12])(w, array); Drop(array); Ok(hr); return; }
                if (screens.Count == 0) return; if (screens.All(s => s[1] == screens[0][1])) { fixed (char* file = screens[0][1]) Ok(((delegate* unmanaged<void*, char*, char*, int>)T(w)[3])(w, null, file)); return; }
                foreach (var s in screens) fixed (char* id = s[0], file = s[1]) _ = ((delegate* unmanaged<void*, char*, char*, int>)T(w)[3])(w, id, file);
            }
            finally { Drop(w); }
        }
    }
    static string? Folder(void* w)
    {
        void* items, first; if (((delegate* unmanaged<void*, void**, int>)T(w)[13])(w, &items) < 0 || items == null) return null;
        try { if (((delegate* unmanaged<void*, uint, void**, int>)T(items)[8])(items, 0, &first) < 0) return null; char* name; int hr = ((delegate* unmanaged<void*, int, char**, int>)T(first)[5])(first, unchecked((int)0x80058000), &name); Drop(first); string path = hr < 0 ? "" : Take(name); return Directory.Exists(path) ? path : File.Exists(path) ? Path.GetDirectoryName(path) : null; }
        finally { Drop(items); }
    }

    // ---- strips of programs that were killed. Explorer forgets them the next time any bar comes or goes, so one comes and goes
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint CreateWindowExW(uint ex, string cls, string? title, uint style, int x, int y, int w, int h, nint parent, nint menu, nint inst, nint p); [DllImport("user32.dll")] static extern bool DestroyWindow(nint h);
    public static void ForgetDeadStrips() { nint h = CreateWindowExW(0x80, "Static", null, 0x80000000, 0, 0, 0, 0, 0, 0, 0, 0); if (h == 0) return; var d = new AppBar { Size = sizeof(AppBar), Hwnd = h, Message = 0x8011, Edge = 1 }; if (SHAppBarMessage(0, ref d) != 0) { SHAppBarMessage(3, ref d); SHAppBarMessage(1, ref d); } DestroyWindow(h); }

    // ---- telling everybody
    static void Tell(string what) { if (SendMessageTimeoutW(0xFFFF, 0x1A, 0, what, 2, 400, out _) == 0) Log.Warn($"Not every program has answered to {what} within 0.4 s"); }
    public override void Announce(bool colors, bool taskbar) { if (colors) Tell("ImmersiveColorSet"); if (taskbar) Tell("TraySettings"); }
    public override void Settle() => Thread.Sleep(350);
}
