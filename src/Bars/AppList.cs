using System.Globalization;
using System.Text;
using System.Text.Json;

namespace JarvisDesktop.Bars;

public enum Kind { App, Command, Page, File, Emoji, Run, Search }

/// <summary>One line in the launcher. Icon = one of our own icons; without it the icon of the program is shown.</summary>
public sealed record Found(Kind Kind, string Name, string About, string Target, string? Icon = null, bool Danger = false, int Used = 0);

/// <summary>
/// What the launcher can find: programs, Windows' settings pages, a few commands, recent files, emoji.
/// The list of programs is made by a short second run of our program (like the icons), because asking Windows for it needs a lot of memory.
/// </summary>
sealed class AppList(string folder)
{
    static readonly CompareInfo Letters = CultureInfo.InvariantCulture.CompareInfo; const CompareOptions Loose = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
    string FileName => Path.Combine(folder, "apps.txt"); string UsedFile => Path.Combine(folder, "used.json"); List<Found> _apps = []; List<Found>? _files, _emoji; Dictionary<string, int> _used = [];
    public bool Old => !File.Exists(FileName) || DateTime.UtcNow - File.GetLastWriteTimeUtc(FileName) > TimeSpan.FromMinutes(20);

    /// <summary>
    /// The short second run itself. The names come first, so that the launcher can already be used. Then the icons and the descriptions:
    /// the first time that takes a while, because the virus protection looks into every program file.
    /// </summary>
    public static int Run(string folder, int size)
    {
        using var turn = new Mutex(false, @"Local\JarvisDesktop.apps"); try { if (!turn.WaitOne(90000)) return 2; } catch (AbandonedMutexException e) { Log.Quiet(e); }                       // after a restart of the app the run of the one before may still be going
        try { return Make(folder, size); } finally { turn.ReleaseMutex(); }
    }
    static int Make(string folder, int size)
    {
        Directory.CreateDirectory(folder); var all = Apps.All(); if (all.Count == 0) return 1; string file = Path.Combine(folder, "apps.txt"); var about = Known(file); all = [.. all.OrderByDescending(a => a.Used)];
        void Write() { File.WriteAllLines(file + ".new", all.Select(a => string.Join('\t', a.Name, a.Target, about.GetValueOrDefault(a.Target, a.About), a.Used.ToString(CultureInfo.InvariantCulture)))); for (int i = 0; ; i++) try { File.Move(file + ".new", file, true); return; } catch (Exception e) when (e is IOException or UnauthorizedAccessException && i < 20) { Log.Quiet(e); Thread.Sleep(100); } }          // the app reads it just now
        var missing = all.Select(a => a.Target).Where(t => !File.Exists(IconStore.FileOf(folder, t, size))).ToList(); Write(); IconStore.Write(folder, size, missing.Take(30)); bool more = false;
        foreach (var a in all) if (a.Exe != null && !about.ContainsKey(a.Target)) { about[a.Target] = Apps.About(a.Exe, a.Name); more = true; } if (more) Write(); IconStore.Write(folder, size, missing.Skip(30)); return 0;
    }
    /// <summary>The descriptions from the last time.</summary>
    static Dictionary<string, string> Known(string file) => !File.Exists(file) ? [] : File.ReadLines(file).Select(l => l.Split('\t')).Where(l => l.Length == 4 && l[2] is not ("Program" or "App")).DistinctBy(l => l[1]).ToDictionary(l => l[1], l => l[2]);
    /// <summary>When the list was written the last time.</summary>
    public DateTime Written => File.GetLastWriteTimeUtc(FileName);
    public void Load()
    {
        _files = _emoji = null; try { _used = File.Exists(UsedFile) ? JsonSerializer.Deserialize<Dictionary<string, int>>(File.ReadAllBytes(UsedFile)) ?? [] : []; } catch (Exception e) when (e is JsonException or IOException) { Log.Quiet(e); _used = []; }
        try { _apps = !File.Exists(FileName) ? [] : [.. File.ReadLines(FileName).Select(l => l.Split('\t')).Where(l => l.Length == 4).DistinctBy(l => l[1]).Select(l => new Found(Kind.App, l[0], l[2], l[1], Used: int.Parse(l[3], CultureInfo.InvariantCulture) + 4 * _used.GetValueOrDefault(l[1])))]; } catch (IOException oops) { Log.Quiet(oops); _apps = []; }
        Log.Write($"Launcher: loaded {_apps.Count} programs, file age {(DateTime.UtcNow - Written).TotalMinutes:0.0} minutes");
    }
    public void Forget() { _apps = []; _files = _emoji = null; }
    public void Count(Found f) { if (f.Kind != Kind.App) return; _used[f.Target] = _used.GetValueOrDefault(f.Target) + 1; try { Directory.CreateDirectory(folder); File.WriteAllBytes(UsedFile, JsonSerializer.SerializeToUtf8Bytes(_used)); } catch (IOException oops) { Log.Quiet(oops); } }

    public static readonly Found[] Commands =
    [
        new(Kind.Command, "Show all windows", "Every open window as a live picture", "canvas", "canvas"), new(Kind.Command, "Jarvis Desktop", "Looks, colors, bar and dock", "window", "sliders"), new(Kind.Command, "Lock", "Lock the PC", "lock", "lock"), new(Kind.Command, "Sleep", "The PC goes to sleep", "sleep", "moon"),
        new(Kind.Command, "Sign out", "Closes all programs", "signout", "leave", true), new(Kind.Command, "Restart", "Restart the PC", "restart", "refresh", true), new(Kind.Command, "Shut down", "Switch the PC off", "off", "power", true)
    ];
    static readonly Found[] Pages = [.. """
        Wi-Fi|network-wifi|wifi internet wlan;Bluetooth|bluetooth|devices headphones mouse;Display|display|screen resolution scale hdr monitor;Night light|nightlight|blue warm;Sound|sound|volume speaker microphone audio;Notifications|notifications|messages do not disturb focus;Power and battery|powersleep|sleep energy;Storage|storagesense|disk space clean;
        Installed apps|appsfeatures|uninstall remove programs;Default apps|defaultapps|browser open with;Startup apps|startupapps|autostart boot;Windows Update|windowsupdate|updates;Background|personalization-background|wallpaper picture desktop;Colors in Windows|personalization-colors|dark mode light accent;Taskbar|taskbar|hide search;Start menu|personalization-start|pins;Lock screen|lockscreen|picture;Fonts|fonts|letters;
        Mouse|mousetouchpad|pointer speed;Keyboard and language|regionlanguage|layout input typing;Date and time|dateandtime|clock time zone;Your account|yourinfo|user picture;Sign-in options|signinoptions|password pin hello;Privacy|privacy|camera microphone location;VPN|network-vpn|private network;Printers|printers|scanner;Multitasking|multitasking|snap desktops alt tab;Gaming|gaming-gamebar|game bar mode;Graphics|display-advancedgraphics|card gpu;About this PC|about|specs memory processor name version;Accessibility|easeofaccess|contrast text size
        """.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split('|')).Select(l => new Found(Kind.Page, l[0], "Windows settings", "ms-settings:" + l[1] + "|" + l[2], "gear"))];

    static bool Has(string text, string part) => Letters.IndexOf(text, part, Loose) >= 0;
    static bool WordStart(string text, string part) { int i = Letters.IndexOf(text, part, Loose); while (i > 0 && char.IsLetterOrDigit(text[i - 1])) { int n = Letters.IndexOf(text, part, i + 1, Loose); if (n < 0) return false; i = n; } return i >= 0; }
    static string Initials(string text) { var s = new StringBuilder(); for (int i = 0; i < text.Length; i++) if (char.IsLetterOrDigit(text[i]) && (i == 0 || !char.IsLetterOrDigit(text[i - 1]) || char.IsUpper(text[i]) && char.IsLower(text[i - 1]))) s.Append(text[i]); return s.ToString(); }
    /// <summary>How well a name fits what was typed. 0 = not at all.</summary>
    static int Fit(string name, string more, string[] words)
    {
        int sum = 0; string all = string.Join(' ', words); if (Letters.IsPrefix(name, all, Loose)) return 1000 - Math.Min(60, name.Length); if (words.Length == 1 && all.Length > 1 && Letters.IsPrefix(Initials(name), all, Loose)) return 640;
        foreach (string w in words) { int f = WordStart(name, w) ? 800 : Has(name, w) ? 520 : WordStart(more, w) ? 260 : Has(more, w) ? 140 : 0; if (f == 0) return 0; sum += f; } return sum / words.Length - Math.Min(60, name.Length);
    }

    /// <summary>The lines for what was typed. &gt; runs a command, / finds a file, : finds an emoji.</summary>
    public List<Found> Find(string text)
    {
        char how = text.Length > 0 ? text[0] : ' '; string rest = how is '>' or '/' or ':' ? text[1..].Trim() : text.Trim(); var words = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        IEnumerable<(Found F, int Score)> Some(IEnumerable<Found> list, int less, bool files = false) => list.Select(f => (F: f, Score: words.Length == 0 ? 1 : Fit(f.Name, f.Kind == Kind.Page ? f.Target[(f.Target.IndexOf('|') + 1)..] : files ? "" : f.About, words))).Where(x => x.Score > 0).Select(x => (x.F, x.Score - less));
        switch (how)
        {
            case '>': var run = Some(Commands.Concat(Pages), 0).OrderByDescending(x => x.Score).Select(x => x.F).ToList(); if (rest.Length > 0) run.Insert(0, new(Kind.Run, "Run  " + rest, "As in the Windows box \"Run\"", rest, "bolt")); return run;
            case '/': _files ??= Recent(); var files = Some(_files, 0, true).OrderByDescending(x => words.Length == 0 ? 0 : x.Score).Select(x => x.F).Take(60).ToList(); if (rest.Length > 0) files.Add(Search(rest)); return files;
            case ':': _emoji ??= Emoji(); return [.. Some(_emoji, 0).OrderByDescending(x => words.Length == 0 ? 0 : x.Score).Select(x => x.F).Take(120)];
        }
        if (words.Length == 0) return [.. _apps.OrderByDescending(a => a.Used).ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)];
        var found = Some(_apps, 0).Select(x => (x.F, Score: x.Score + Math.Min(150, x.F.Used))).Concat(rest.Length < 2 ? [] : Some(Commands, 60).Concat(Some(Pages, 90))).OrderByDescending(x => x.Score).ThenBy(x => x.F.Name.Length).Select(x => x.F).Take(60).ToList();
        if (rest.Contains(@":\") || rest.StartsWith(@"\\", StringComparison.Ordinal) || rest.StartsWith("http", StringComparison.OrdinalIgnoreCase) || rest.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) found.Insert(0, new(Kind.Run, "Open  " + rest, "Folder, file or web page", rest, "right")); found.Add(Search(rest)); return found;
    }
    static Found Search(string text) => new(Kind.Search, $"Search files for “{text}”", "In File Explorer", "search-ms:query=" + Uri.EscapeDataString(text), "search");

    static List<Found> Recent()
    {
        try { var d = new DirectoryInfo(Environment.GetFolderPath(Environment.SpecialFolder.Recent)); return [.. d.GetFiles("*.lnk").OrderByDescending(f => f.LastWriteTimeUtc).Take(300).Select(f => new Found(Kind.File, Path.GetFileNameWithoutExtension(f.Name), "Used " + Ago(f.LastWriteTime), f.FullName, Path.GetFileNameWithoutExtension(f.Name).Contains('.') ? "file" : "folder"))]; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Quiet(e); return []; }
    }
    static string Ago(DateTime t) { int d = (DateTime.Today - t.Date).Days; return d <= 0 ? "today at " + t.ToString("HH:mm", CultureInfo.InvariantCulture) : d == 1 ? "yesterday" : d < 30 ? d + " days ago" : "on " + t.ToString("d MMMM", CultureInfo.GetCultureInfo("en-GB")); }
    static List<Found> Emoji()
    {
        string file = Path.Combine(AppContext.BaseDirectory, "emoji.txt"); if (!File.Exists(file)) return [];
        return [.. File.ReadLines(file).Select(l => l.Split('|')).Where(l => l.Length == 3).Select(l => new Found(Kind.Emoji, char.ToUpperInvariant(l[1][0]) + l[1][1..], l[2], l[0]))];
    }
}
