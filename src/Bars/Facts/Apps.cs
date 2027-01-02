using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using static JarvisDesktop.Bars.Com;

namespace JarvisDesktop.Bars;

/// <summary>A program as the dock knows it. Target = what Windows can start and has an icon for: a shortcut, a program file or "shell:AppsFolder\id". Id = its AppUserModelId, the name Windows uses to keep windows together.</summary>
public sealed record AppEntry(string Name, string Target, string? Exe, string? Id);

public static unsafe partial class Apps
{
    [StructLayout(LayoutKind.Sequential)] struct Key(string set, uint id) { public Guid Set = new(set); public uint Id = id; }
    [StructLayout(LayoutKind.Sequential, Size = 24)] struct Variant { public ushort Type; ushort _a, _b, _c; public nint Value; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Execute { public int Size; public uint Mask; public nint Window; public string? Verb, File, Parameters, Folder; public int Show; public nint Instance, List, Class, ClassKey; public uint HotKey; public nint Icon, Process; }
    [StructLayout(LayoutKind.Sequential)] struct Bitmap { public int Type, W, H, Line; public ushort Planes, Bits; public nint Data; }
    [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string name, void* context, in Guid iid, out void* item);
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(nint h, in Guid iid, out void* store);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool ShellExecuteEx(ref Execute e);
    [DllImport("ole32.dll")] static extern int PropVariantClear(Variant* v);
    [DllImport("kernel32.dll")] static extern nint OpenProcess(uint rights, bool inherit, uint pid); [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(nint process, uint how, StringBuilder name, ref int length);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(nint process, ref int length, StringBuilder id);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint h, out uint pid); [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("gdi32.dll")] static extern int GetObject(nint o, int size, out Bitmap b); [DllImport("gdi32.dll")] static extern bool DeleteObject(nint o);
    const string Item = "7E9FB0D3-919F-4307-AB2E-9B1860310C93", ExplorerId = "Microsoft.Windows.Explorer";
    static readonly Key IdKey = new("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3", 5), TargetKey = new("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25", 2), ArgumentsKey = new("436F2667-14E2-4FEB-B30A-146C53B5B674", 100);
    static readonly string Explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

    /// <summary>What is pinned to the Windows taskbar, in the same order. Only read, never changed.</summary>
    public static List<AppEntry> Pinned()
    {
        var found = new List<(int Place, AppEntry App)>();
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband"); var bytes = key?.GetValue("Favorites") as byte[];
            string order = bytes == null ? "" : Encoding.Unicode.GetString(bytes) + "\n" + Encoding.Unicode.GetString(bytes, 1, bytes.Length - 1);      // the names stand at even or at odd places
            int At(string s) { int i = order.IndexOf(s, StringComparison.OrdinalIgnoreCase); return i < 0 ? i : i > bytes!.Length / 2 ? i - bytes.Length / 2 - 1 : i; }
            string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
            if (Directory.Exists(folder)) foreach (string file in Directory.GetFiles(folder, "*.lnk")) { int place = bytes == null ? found.Count : At(Path.GetFileName(file)); if (place >= 0 && Read(file) is { } app) found.Add((place, app)); }   // a file that is not in the order is a leftover
            foreach (Match m in StoreId().Matches(order)) if (!found.Any(f => Is(f.App.Id, m.Value)) && Read(@"shell:AppsFolder\" + m.Value) is { } app) found.Add((At(m.Value), app with { Id = m.Value }));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException) { Log.Quiet(e); }
        return found.OrderBy(f => f.Place).Select(f => f.App).ToList();
    }
    [GeneratedRegex(@"[A-Za-z0-9.\-]{3,60}_[a-z0-9]{13}![A-Za-z0-9.\-_]{1,60}")] private static partial Regex StoreId();
    [GeneratedRegex("--processStart[ =]+\"?([^\"]+?\\.exe)", RegexOptions.IgnoreCase)] private static partial Regex RealProgram();
    static bool Is(string? a, string? b) => a != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>Everything that can be started, as in the Start menu, and how often it was used. Exe = where the description can be read (that is slow, see AppList). Heavy: only for the short helper run.</summary>
    public static List<(string Name, string Target, string About, int Used, string? Exe)> All()
    {
        var list = new List<(string, string, string, int, string?)>(); if (SHCreateItemFromParsingName("shell:AppsFolder", null, new Guid(Item), out void* folder) < 0) return list; var used = Used(); var pins = Pinned(); void* all = null;
        try
        {
            var what = new Guid("94f60519-2850-4924-aa5a-d15e84868039"); var iid = new Guid("70629033-e363-4a28-a567-0db78006e6d7"); void* e; if (((delegate* unmanaged<void*, void*, Guid*, Guid*, void**, int>)Table(folder)[3])(folder, null, &what, &iid, &e) < 0) return list; all = e;
            while (true)
            {
                void* plain; uint got; if (((delegate* unmanaged<void*, uint, void**, uint*, int>)Table(all)[3])(all, 1, &plain, &got) != 0 || got == 0) break; void* item = As(plain, Item); Release(ref plain); if (item == null) continue;
                string? name = NameOf(item), id = Property(item, IdKey), target = Property(item, TargetKey); Release(ref item); if (name == null || id == null) continue; string kind = target == null ? "" : Path.GetExtension(target).ToLowerInvariant();
                if (kind is ".url" or ".html" or ".htm" or ".chm" or ".txt" or ".pdf" or ".rtf" or ".ini" or ".hlp" || Leftover().IsMatch(name) || target != null && Leftover().IsMatch(Path.GetFileName(target)) || id.StartsWith("http", StringComparison.OrdinalIgnoreCase)) continue;      // web pages, manuals and uninstallers are no programs
                string about = kind == ".exe" ? "Program" : kind is ".msc" or ".cpl" ? "Windows tool" : target != null && Directory.Exists(target) ? "Folder" : "App"; int pin = pins.FindIndex(p => Is(p.Id, id) || target != null && Is(p.Exe, target) && !Is(p.Id, ExplorerId));
                list.Add((name, @"shell:AppsFolder\" + id, about, Math.Min(500, used.GetValueOrDefault(id)) + (pin < 0 ? 0 : 1000 - pin), kind == ".exe" ? target : null));   // what is pinned to the taskbar comes first
            }
        }
        finally { Release(ref all); Release(ref folder); }
        return list;
    }
    [GeneratedRegex("uninstall|désinstall|deinstall|^unins", RegexOptions.IgnoreCase)] private static partial Regex Leftover();
    /// <summary>One line that says what a program is, from the program file itself.</summary>
    public static string About(string exe, string name)
    {
        try { var v = System.Diagnostics.FileVersionInfo.GetVersionInfo(exe); foreach (string? s in new[] { v.FileDescription, v.CompanyName }) if (s?.Trim() is { Length: > 1 and < 60 } t && !t.Equals(name, StringComparison.OrdinalIgnoreCase) && !t.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return t; } catch (IOException oops) { Log.Quiet(oops); }
        return "Program";
    }
    /// <summary>How often Windows has seen each program being started. It keeps this list itself, for its own Start menu. We only read it.</summary>
    static Dictionary<string, int> Used()
    {
        var used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase); using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist\{CEBFF5CD-ACE2-4F4F-9178-9926F41749EA}\Count"); if (key == null) return used;
        foreach (string n in key.GetValueNames()) if (key.GetValue(n) is byte[] { Length: >= 72 } b) used[string.Concat(n.Select(c => char.IsAsciiLetter(c) ? (char)((c | 32) - 97 + 13 < 26 ? c + 13 : c - 13) : c))] = BitConverter.ToInt32(b, 4); return used;      // Windows writes the names with every letter moved by 13 places
    }

    /// <summary>What Windows knows about something that can be started. Null: it is not there any more.</summary>
    public static AppEntry? Entry(string target) => target.Length == 0 ? null : Read(target);
    static AppEntry? Read(string target)
    {
        if (SHCreateItemFromParsingName(target, null, new Guid(Item), out void* item) < 0) return null;
        try
        {
            string? id = Property(item, IdKey), exe = Property(item, TargetKey); if (exe != null && !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe = null;
            if (exe != null && RealProgram().Match(Property(item, ArgumentsKey) ?? "") is { Success: true } m) exe = Path.Combine(Path.GetDirectoryName(exe)!, m.Groups[1].Value);    // Discord and others: a small starter that keeps the real program in a folder per version
            if (Is(id, ExplorerId)) exe = Explorer; return new(NameOf(item) ?? Path.GetFileNameWithoutExtension(target), target, exe, id);
        }
        finally { Release(ref item); }
    }
    static string? Property(void* item, Key key) { char* s; if (((delegate* unmanaged<void*, Key*, char**, int>)Table(item)[17])(item, &key, &s) < 0 || s == null) return null; var text = new string(s); Marshal.FreeCoTaskMem((nint)s); return text.Length == 0 ? null : text; }
    static string? NameOf(void* item) { char* s; if (((delegate* unmanaged<void*, int, char**, int>)Table(item)[5])(item, 0, &s) < 0 || s == null) return null; var text = new string(s); Marshal.FreeCoTaskMem((nint)s); return text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? text[..^4] : text; }

    /// <summary>Which program a window belongs to.</summary>
    public static AppEntry? Of(nint hwnd, string title)
    {
        string? id = WindowId(hwnd), exe = null; GetWindowThreadProcessId(hwnd, out uint pid); nint p = OpenProcess(0x1000, false, pid);
        if (p != 0) { var s = new StringBuilder(1024); int n = 1024; if (QueryFullProcessImageName(p, 0, s, ref n)) exe = s.ToString(); n = 512; if (id == null && GetApplicationUserModelId(p, ref n, s) == 0) id = s.ToString(); CloseHandle(p); }
        if (exe == null && id == null) return title.Length > 0 ? new(title, "", null, null) : null;
        if (exe != null && Path.GetFileName(exe).Equals("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)) exe = null;                                     // only the frame around a Store app
        if (id != null && Read(@"shell:AppsFolder\" + id) is { } known) return known with { Exe = exe ?? known.Exe, Id = id };
        return exe == null ? new(title, "", null, id) : new(Read(exe)?.Name is { } name ? Description(exe) ?? name : Path.GetFileNameWithoutExtension(exe), exe, exe, id);
    }
    static string? Description(string exe) { try { var d = System.Diagnostics.FileVersionInfo.GetVersionInfo(exe).FileDescription?.Trim(); return d is { Length: > 1 and < 40 } ? d : null; } catch (IOException oops) { Log.Quiet(oops); return null; } }
    static string? WindowId(nint h)
    {
        if (SHGetPropertyStoreForWindow(h, new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), out void* store) < 0) return null;
        var key = IdKey; Variant v = default; string? id = null; if (((delegate* unmanaged<void*, Key*, Variant*, int>)Table(store)[5])(store, &key, &v) >= 0) { if (v.Type == 31) id = Marshal.PtrToStringUni(v.Value); PropVariantClear(&v); }
        Release(ref store); return string.IsNullOrEmpty(id) ? null : id;
    }

    /// <summary>Do both mean the same program? A private window or another profile of a browser counts as the same, a web app that has its own icon does not.</summary>
    public static bool Same(AppEntry a, AppEntry b)
    {
        if (Is(a.Id, b.Id)) return true; if (a.Exe == null || b.Exe == null || !SameFile(a.Exe, b.Exe) && !SameFile(b.Exe, a.Exe)) return false;
        return a.Id == null || b.Id == null || !a.Id.Contains("crx", StringComparison.OrdinalIgnoreCase) && !b.Id.Contains("crx", StringComparison.OrdinalIgnoreCase) && !a.Id.Contains('!') && !b.Id.Contains('!');
    }
    /// <summary>The same file, or the same name in a folder per version directly below.</summary>
    static bool SameFile(string a, string b) => Is(a, b) || Is(Path.GetFileName(a), Path.GetFileName(b)) && Is(Path.GetDirectoryName(a), Path.GetDirectoryName(Path.GetDirectoryName(b)));

    /// <summary>The icon in the size it has on the screen, as BGRA with the transparency multiplied in. Null when Windows has none. Heavy: see IconStore.</summary>
    public static byte[]? IconPixels(string target, int size, out int width, out int height)
    {
        width = height = 0; if (target.Length == 0 || SHCreateItemFromParsingName(target, null, new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), out void* item) < 0) return null;
        nint map; int hr = ((delegate* unmanaged<void*, SIZE, uint, nint*, int>)Table(item)[3])(item, new() { W = size, H = size }, 4, &map); Release(ref item); if (hr < 0 || map == 0) return null;   // 4 = the icon, not a preview of the content
        try
        {
            if (GetObject(map, sizeof(Bitmap), out var b) == 0 || b.Data == 0 || b.Bits != 32 || b.W is < 1 or > 1000 || b.H is < 1 or > 1000) return null;
            var pixels = new byte[b.W * b.H * 4]; for (int y = 0; y < b.H; y++) Marshal.Copy(b.Data + (b.H - 1 - y) * b.Line, pixels, y * b.W * 4, b.W * 4);      // Windows gives the lowest line first
            bool raw = false; for (int i = 0; i < pixels.Length && !raw; i += 4) raw = Math.Max(pixels[i], Math.Max(pixels[i + 1], pixels[i + 2])) > pixels[i + 3];               // most icons come with full colors under the transparency: multiply it in, or the edges shine
            if (raw) for (int i = 0; i < pixels.Length; i += 4) { int a = pixels[i + 3]; pixels[i] = (byte)(pixels[i] * a / 255); pixels[i + 1] = (byte)(pixels[i + 1] * a / 255); pixels[i + 2] = (byte)(pixels[i + 2] * a / 255); }
            (width, height) = (b.W, b.H); return pixels;
        }
        finally { DeleteObject(map); }
    }

    /// <summary>Like a click in the taskbar. On its own short thread, because Windows can take seconds until it answers (virus protection, a sleeping disk).</summary>
    /// <param name="administrator">Windows asks for permission first.</param>
    public static void Start(string target, string? parameters = null, bool administrator = false)
    {
        if (target.Length == 0) return; AllowSetForegroundWindow(-1);
        var t = new Thread(() => { var e = new Execute { Size = Marshal.SizeOf<Execute>(), Mask = 0x400 | 0x100, Verb = administrator ? "runas" : null, File = target, Parameters = parameters, Show = 1 }; if (!ShellExecuteEx(ref e)) Bars.Report("Windows did not start it, error " + Marshal.GetLastWin32Error()); }) { IsBackground = true };
        t.SetApartmentState(ApartmentState.STA); t.Start();
    }
}
