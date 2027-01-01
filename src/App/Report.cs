using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using JarvisDesktop.Reports;
using JarvisDesktop.Settings;

namespace JarvisDesktop.App;

/// <summary>
/// Everything that is needed to find out what went wrong and why, in one text: first the problems, then how things are now, then what happened.
/// It goes to the clipboard and into the folder "reports". Made by a short run, so it also works when the app itself is broken. Nothing is sent anywhere.
/// </summary>
static partial class Report
{
    const int Room = 60_000;   // characters: more is no help in a chat. The file has everything
    [GeneratedRegex(@"^(\d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d{3}) (\S+) +([ !X]) (.*)$", RegexOptions.Singleline)] private static partial Regex Form();
    [GeneratedRegex(@"\d+")] private static partial Regex Numbers();
    sealed record Entry(DateTime At, string Role, char Mark, string Text);

    /// <returns>0 = it is in the clipboard. 1 = only in the folder.</returns>
    public static int Run(string folder, string by)
    {
        string head = $"JARVIS DESKTOP REPORT, {DateTime.Now:yyyy-MM-dd HH:mm:ss}, version {JarvisApp.Version}, asked for by {by}", dir = Path.Combine(folder, "reports"), name = $"Report {DateTime.Now:yyyy-MM-dd HH.mm.ss}"; Directory.CreateDirectory(dir);
        string shot = Path.Combine(dir, name + ".jpg"); if (VmCheck.IsVm) VmCheck.Picture(shot);                                              // only in a virtual machine: a picture of a real desktop is nobody's business
        var parts = Parts(folder); string whole = Hide(string.Join("\r\n\r\n", parts.Prepend(head))); var log = Entries(folder); File.WriteAllText(Path.Combine(dir, name + ".txt"), whole + Hide(Timeline(log, int.MaxValue)));
        foreach (var old in new DirectoryInfo(dir).GetFiles("Report *").OrderByDescending(f => f.LastWriteTimeUtc).Skip(20)) old.Delete();
        string text = whole + Hide(Timeline(log, Math.Max(12_000, Room - whole.Length))) + "\r\n\r\nThe whole report" + (File.Exists(shot) ? " and a picture of the screens are" : " is") + " in " + Hide(dir) + "\r\n"; bool copied = Copy(text); Log.Write($"Report: {text.Length} characters, {(copied ? "copied" : "could not be copied")}, {name}"); return copied ? 0 : 1;
    }
    /// <summary>For the test in the virtual machine, which has a report of its own.</summary>
    public static string Text(string folder) { string whole = string.Join("\r\n\r\n", Parts(folder)); return Hide(whole + Timeline(Entries(folder), Math.Max(12_000, Room - whole.Length))); }
    static string Hide(string text) { string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); return text.Replace(home, "%USERPROFILE%", StringComparison.OrdinalIgnoreCase).Replace(home.Replace("\\", "\\\\"), "%USERPROFILE%", StringComparison.OrdinalIgnoreCase); }

    static List<string> Parts(string folder)
    {
        var since = DateTime.Now.AddHours(-24); var all = new List<string>();
        void Part(string title, Func<IEnumerable<string>> lines) { List<string> l; try { l = [.. lines()]; } catch (Exception e) { l = ["could not be found out: " + Log.Explain(e)]; } all.Add("== " + title + "\r\n" + (l.Count == 0 ? "nothing" : string.Join("\r\n", l))); }
        Part("1. WHAT WENT WRONG (last 24 hours, X = error, ! = not as it should be)", () => Problems(Entries(folder).Where(e => e.At >= since)));
        Part("2. WHAT WINDOWS NOTED ABOUT CRASHES", () => WindowsNotes.Lines(since)); Part("3. CRASH FILES OF THE WINDOW'S PAGE", () => CrashFile.Lines(folder, since));
        Part("4. THE LOOK, WANTED AND REAL", () => ChangeRun.Compare(folder, Path.Combine(AppContext.BaseDirectory, "walls"), Hub.IsThere(Hub.Background)));
        Part("5. ON THE SCREENS NOW, FROM THE FRONT TO THE BACK", ScreenNow.Lines); Part("6. THIS PC", PcFacts.Lines); Part("7. OUR FILES", () => Files(folder)); return all;
    }

    static List<Entry> Entries(string folder)
    {
        var all = new List<Entry>();
        foreach (string f in new[] { "log.old.txt", "log.txt" })
        {
            string at = Path.Combine(folder, f); if (!File.Exists(at)) continue; using var s = new StreamReader(new FileStream(at, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete), Encoding.UTF8);
            while (s.ReadLine() is { } line) if (Form().Match(line) is { Success: true } m) all.Add(new(DateTime.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), m.Groups[2].Value, m.Groups[3].Value[0], m.Groups[4].Value)); else if (all.Count > 0 && line.Length > 0) all[^1] = all[^1] with { Text = all[^1].Text + "\r\n" + line };
        }
        return all;
    }
    /// <summary>The same problem many times is one line. Errors first, the newest first.</summary>
    static IEnumerable<string> Problems(IEnumerable<Entry> entries) => entries.Where(e => e.Mark != ' ').GroupBy(e => (e.Role, e.Mark, Numbers().Replace(e.Text, "#"))).Select(g => (g.Last().Mark, Last: g.Last(), First: g.First().At, Count: g.Count())).OrderBy(g => g.Mark == 'X' ? 0 : 1).ThenByDescending(g => g.Last.At).Take(40)
        .Select(g => $"{g.Mark} {g.Last.At:HH:mm:ss.fff} {g.Last.Role}: {g.Last.Text}{(g.Count > 1 ? $"\r\n    {g.Count} times, the first at {g.First:HH:mm:ss}" : "")}");
    /// <summary>The newest lines that still have room, from the last starts of the app on.</summary>
    static string Timeline(List<Entry> all, int room)
    {
        var lines = new List<string>(); int used = 0, left = 0; string day = "";
        for (int i = all.Count - 1; i >= 0; i--) { var e = all[i]; string line = $"{e.At:HH:mm:ss.fff} {e.Role[..Math.Min(4, e.Role.Length)],-4} {e.Mark} {e.Text}"; if ((used += line.Length + 2) > room) { left = i + 1; break; } string d = e.At.ToString("yyyy-MM-dd"); if (day != "" && day != d) lines.Add("---- " + day); day = d; lines.Add(line); }
        lines.Add("---- " + day); if (left > 0) lines.Add($"({left} older lines are only in the file)"); lines.Reverse(); return "\r\n\r\n== 8. WHAT HAPPENED, THE NEWEST AT THE END\r\n" + string.Join("\r\n", lines);
    }
    static IEnumerable<string> Files(string folder)
    {
        foreach (string f in new[] { "app.json", "desk.json", "engine.json", "order.json", "pictures.json", "looks.json", "icons.json", "ground.json", "running.txt" })
        {
            string at = Path.Combine(folder, f); if (!File.Exists(at)) continue; string text; try { text = Regex.Replace(File.ReadAllText(at), @"\s+", " ").Trim(); } catch (IOException e) { text = "cannot be read: " + e.Message; }
            yield return $"{f} ({File.GetLastWriteTime(at):yyyy-MM-dd HH:mm:ss}): {(text.Length > 900 ? text[..900] + $"... ({text.Length} characters)" : text)}";
        }
    }

    [DllImport("user32.dll", SetLastError = true)] static extern bool OpenClipboard(nint h); [DllImport("user32.dll")] static extern bool EmptyClipboard(); [DllImport("user32.dll", SetLastError = true)] static extern nint SetClipboardData(uint f, nint m); [DllImport("user32.dll")] static extern bool CloseClipboard(); [DllImport("user32.dll")] static extern bool DestroyWindow(nint h);
    [DllImport("kernel32.dll")] static extern nint GlobalAlloc(uint how, nuint bytes); [DllImport("kernel32.dll")] static extern nint GlobalLock(nint m); [DllImport("kernel32.dll")] static extern bool GlobalUnlock(nint m); [DllImport("kernel32.dll")] static extern nint GlobalFree(nint m);
    public static bool Copy(string text)
    {
#if DEBUG
        if (Environment.GetEnvironmentVariable("JARVIS_PRETEND") != null) return true;                                                      // a test must not touch the clipboard of the user
#endif
        return Put(text);
    }
    /// <summary>Another program may hold the clipboard for a moment, above all in a remote session. So it is tried for two seconds.</summary>
    static unsafe bool Put(string text)
    {
        nint owner = Win32.CreateWindowEx(0, "Static", "", 0, 0, 0, 0, 0, 0, 0, 0, 0);                                                      // the clipboard wants an owner
        try
        {
            for (int i = 0; i < 20; i++)
            {
                if (!OpenClipboard(owner)) { Thread.Sleep(100); continue; }
                try { EmptyClipboard(); nint m = GlobalAlloc(2, (nuint)(text.Length + 1) * 2); char* at = (char*)GlobalLock(m); text.CopyTo(new Span<char>(at, text.Length)); at[text.Length] = '\0'; GlobalUnlock(m); bool good = Log.Ok(SetClipboardData(13, m) != 0, "SetClipboardData"); if (!good) GlobalFree(m); return good; } finally { CloseClipboard(); }
            }
            return Log.Ok(OpenClipboard(owner), "OpenClipboard, tried for 2 seconds");
        }
        finally { DestroyWindow(owner); }
    }
#if DEBUG
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint CreateWindowStationW(string? name, uint flags, uint rights, nint security); [DllImport("user32.dll")] static extern bool SetProcessWindowStation(nint h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern nint CreateDesktopW(string name, nint device, nint mode, uint flags, uint rights, nint security); [DllImport("user32.dll")] static extern bool SetThreadDesktop(nint h); [DllImport("user32.dll")] static extern nint GetClipboardData(uint f);
    /// <summary>For a test: a window station of its own has a clipboard of its own. So the real function is tried, and the clipboard of the user stays as it is.</summary>
    public static int TryClipboard()
    {
        int result = 1; var t = new Thread(() =>
        {
            nint station = CreateWindowStationW(null, 0, 0x37F, 0); if (station == 0 || !SetProcessWindowStation(station)) { result = 3; return; } nint desk = CreateDesktopW("try", 0, 0, 0, 0x10000000, 0); if (desk == 0 || !SetThreadDesktop(desk)) { result = 4; return; }
            string text = "Grüße, 日本, ok " + new string('x', 70_000) + " end"; if (!Put(text)) { result = 5; return; } if (!OpenClipboard(0)) { result = 6; return; } nint m = GetClipboardData(13); string? back = m == 0 ? null : Marshal.PtrToStringUni(GlobalLock(m)); CloseClipboard(); result = back == text ? 0 : 7;
        }); t.Start(); t.Join(); return result;
    }
#endif
}
