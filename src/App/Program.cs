using System.Runtime.InteropServices;
using JarvisDesktop;
using JarvisDesktop.App;
using JarvisDesktop.Settings;

// JarvisDesktop.exe                 opens the window (and starts the background part if it does not run yet)
//   --page <name>                   ... on this page, for example apps
//   --background                    only the background part: this is how it starts with Windows
//   --canvas  --launcher  --quit    tells the background part to show all windows, to open the launcher, or to end
//   --restore                       puts your own Windows back, also when the app itself does not run
//   --report                        copies a report about what went wrong, also when the app itself does not run
//   --check                         tests everything for real, only in a virtual machine
//   --data <folder>  --ui <folder>  other folders, for tests
// Short runs that do one thing and end, started by the app itself:
//   --change <folder>               changes Windows as order.json says
//   --own <folder>                  a small picture of your own desktop, and its colors
//   --engine <folder>               a small picture of what Wallpaper Engine shows, and its colors
//   --places <folder>               notes where the desktop icons lie, now that the bar has its strip
//   --picture <folder> <file>       adds a picture
//   --shortcut <folder> on|off      the icon of the app on the desktop and in the Start menu
//   --icons, --apps <folder> <size> icons and the list of programs
static class Program
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int RegisterApplicationRestart(string? arguments, int not); [DllImport("kernel32.dll")] static extern bool SetProcessShutdownParameters(uint level, uint flags);

    [STAThread]
    static int Main(string[] args)
    {
        string? Folder(string name) { int i = Array.IndexOf(args, "--" + name); return i >= 0 && i + 1 < args.Length ? Path.GetFullPath(args[i + 1]) : null; }
#if DEBUG
        _ = Pretend.Enter();
#endif
        string data = Folder("data") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Jarvis Desktop");
        switch (args.FirstOrDefault())
        {
            case "--icons" when args.Length == 3: return Short(Path.GetDirectoryName(args[1])!, () => JarvisDesktop.Bars.Bars.Helper(args[1], int.Parse(args[2])));
            case "--apps" when args.Length == 3: return Short(Path.GetDirectoryName(args[1])!, () => JarvisDesktop.Bars.Bars.ListPrograms(args[1], int.Parse(args[2])));
            case "--change" when args.Length == 2: return Short(args[1], () => ChangeRun.Run(args[1]));
            case "--own" when args.Length == 2: return Short(args[1], () => ChangeRun.Snapshot(new Store(args[1]), new SettingsEngine(args[1])));
            case "--engine" when args.Length == 2: return Short(args[1], () => ChangeRun.EngineShot(new Store(args[1])));
            case "--places" when args.Length == 2: return Short(args[1], () => ChangeRun.Places(new Store(args[1])));
            case "--picture" when args.Length == 3: return Short(args[1], () => ChangeRun.Add(new Store(args[1]), args[2]));
            case "--report": string where = args.Length > 1 && !args[1].StartsWith('-') ? args[1] : data; return Short(where, () => Report.Run(where, args.Length > 2 ? args[2] : "Copy report.cmd"));
            case "--shortcut" when args.Length == 3: return Short(args[1], () => Shortcut.Set(args[2] == "on"));
            case "--check": return VmCheck.Run(); case "--check-window" when args.Length == 7: return CheckWindow.Run([.. args.Skip(1).Take(5).Select(int.Parse)], args[6]);
#if DEBUG
            case "--clipboard-test": return Report.TryClipboard();
            case "--paint-test" when args.Length == 3: Log.Start(args[1], "paint-test"); return PaintTest.Run(args[2]);
#endif
            case "--restore": return Short(data, () => Restore(data));
        }
        string role = new[] { "background", "canvas", "launcher", "quit" }.FirstOrDefault(c => args.Contains("--" + c)) ?? "window"; if (role is "canvas" or "launcher" or "quit") return Hub.Tell(Hub.Background, role) || role == "quit" ? 0 : 1;

        string ui = Folder("ui") ?? Path.Combine(AppContext.BaseDirectory, "ui"); int t = Array.IndexOf(args, "--test-port"), port = t >= 0 && t + 1 < args.Length ? int.Parse(args[t + 1]) : 0;                // tests: nothing is seen on the screen. In the debug build the test can also look into the page
        string same = $"--data \"{data}\" --ui \"{ui}\"" + (port > 0 ? " --test-port " + port : "");
        if (args.Contains("--again")) for (int i = 0; i < 80 && Hub.IsThere(Hub.Background); i++) Thread.Sleep(100);                                                                  // the one that has just crashed is still going
        using var only = new Mutex(true, @"Local\JarvisDesktop." + role, out bool first);
        int at = Array.IndexOf(args, "--page"); string page = at >= 0 && at + 1 < args.Length && args[at + 1].All(char.IsAsciiLetterLower) ? args[at + 1] : "";
        if (!first) { if (role == "window") Hub.Tell(Hub.Window, ("show " + page).Trim()); return 0; }
        Log.Start(data, role); AppDomain.CurrentDomain.UnhandledException += (_, e) => { Log.Error("Stopped by an error", e.ExceptionObject as Exception); if (role == "background") Again(same); };

        using var hub = new Hub(role == "window" ? Hub.Window : Hub.Background); SynchronizationContext.SetSynchronizationContext(hub);
        if (role == "background") { if (port == 0) _ = RegisterApplicationRestart("--background", 4 | 8); SetProcessShutdownParameters(0x3FF, 0); using var app = new JarvisApp(hub, data, same, port > 0); Hub.Loop(); return 0; }   // after a crash Windows starts it again, so bar, dock and taskbar are never left half done. 0x3FF: when Windows ends we are asked first, so every window is back on the screen before its program notes where it was
        new WindowPart(hub, ui, data, port, same, page).Run(); return 0;
    }

    static readonly long Began = Environment.TickCount64;
    /// <summary>After an error the background part starts itself again, so that bar, dock and taskbar are never left half done. Not when it has only just started: then the same error would come again and again.</summary>
    static void Again(string same)
    {
        long least = 60000;
#if DEBUG
        if (Environment.GetEnvironmentVariable("JARVIS_PRETEND") != null) least = 0;
#endif
        if (Environment.TickCount64 - Began >= least) try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!, "--background --again " + same))?.Dispose(); } catch (Exception e) { Log.Error("It could not start again", e); }
    }
    static int Short(string folder, Func<int> job)
    {
        string name = Environment.GetCommandLineArgs().ElementAtOrDefault(1)?.TrimStart('-') ?? "short"; Log.Start(folder, name); long start = System.Diagnostics.Stopwatch.GetTimestamp(); int code;
        try { code = job(); } catch (Exception e) { Log.Error("Stopped by an error", e); code = 9; } Log.Write($"{name} ended with {code} after {System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds:0} ms"); return code;
    }

    /// <summary>Everything back. A running app does it itself. Otherwise it is done here, and the look is taken off, so that it does not come back at the next start.</summary>
    static int Restore(string data)
    {
        if (Hub.Tell(Hub.Background, "restore")) return 0; Autostart.On = false; foreach (string f in new[] { "desk.json" }) if (File.Exists(Path.Combine(data, f))) File.Move(Path.Combine(data, f), Path.Combine(data, f + ".old"), true); if (!Directory.Exists(data)) return 0;
        var store = new Store(data); var moving = new MovingWallpaper(store); if (moving.Own && moving.Touched) moving.Tell("play"); store.Write("order.json", new Order(Chosen.MyWindows, false, false, false, "")); int code = ChangeRun.Run(data); Log.Write("Everything put back, " + (code == 0 ? "all of it" : "not accepted: " + string.Join(", ", store.Read<Answer>("answer.json")?.Refused ?? []))); return code;
    }
}
