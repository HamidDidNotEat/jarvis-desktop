using System.Runtime.InteropServices;
using JarvisDesktop.App;
using JarvisDesktop.Settings;

// JarvisDesktop.exe                 opens the window (and starts the background part if it does not run yet)
//   --background                    only the background part: this is how it starts with Windows
//   --canvas  --launcher  --quit    tells the background part to show all windows, to open the launcher, or to end
//   --restore                       puts your own Windows back, also when the app itself does not run
//   --check                         tests everything for real, only in a virtual machine
//   --data <folder>  --ui <folder>  other folders, for tests
// Short runs that do one thing and end, started by the app itself:
//   --change <folder>               changes Windows as order.json says
//   --own <folder>                  a small picture of your own desktop, and its colors
//   --picture <folder> <file>       adds a picture
//   --icons, --apps <folder> <size> icons and the list of programs
static class Program
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int RegisterApplicationRestart(string? arguments, int not);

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
            case "--icons" when args.Length == 3: return JarvisDesktop.Bars.Bars.Helper(args[1], int.Parse(args[2]));
            case "--apps" when args.Length == 3: return JarvisDesktop.Bars.Bars.ListPrograms(args[1], int.Parse(args[2]));
            case "--change" when args.Length == 2: return Short(args[1], () => ChangeRun.Run(args[1]));
            case "--own" when args.Length == 2: return Short(args[1], () => ChangeRun.Snapshot(new Store(args[1]), new SettingsEngine(args[1])));
            case "--picture" when args.Length == 3: return Short(args[1], () => ChangeRun.Add(new Store(args[1]), args[2]));
            case "--check": return VmCheck.Run();
#if DEBUG
            case "--paint-test" when args.Length == 3: Log.Start(args[1]); return PaintTest.Run(args[2]);
#endif
            case "--restore": return Short(data, () => Restore(data));
        }
        string role = new[] { "background", "canvas", "launcher", "quit" }.FirstOrDefault(c => args.Contains("--" + c)) ?? "window"; if (role is "canvas" or "launcher" or "quit") return Hub.Tell(Hub.Background, role) || role == "quit" ? 0 : 1;

        string ui = Folder("ui") ?? Path.Combine(AppContext.BaseDirectory, "ui"); int t = Array.IndexOf(args, "--test-port"), port = t >= 0 && t + 1 < args.Length ? int.Parse(args[t + 1]) : 0;                // tests: nothing is seen on the screen. In the debug build the test can also look into the page
        string same = $"--data \"{data}\" --ui \"{ui}\"" + (port > 0 ? " --test-port " + port : "");
        using var only = new Mutex(true, @"Local\JarvisDesktop." + role, out bool first);
        if (!first) { if (role == "window") Hub.Tell(Hub.Window, "show"); return 0; }
        Log.Start(data); AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write($"The {role} part was stopped by an error: {e.ExceptionObject}");

        using var hub = new Hub(role == "window" ? Hub.Window : Hub.Background); SynchronizationContext.SetSynchronizationContext(hub);
        if (role == "background") { if (port == 0) _ = RegisterApplicationRestart("--background", 4 | 8); using var app = new JarvisApp(hub, data, same, port > 0); Hub.Loop(); return 0; }   // after a crash Windows starts it again, so bar, dock and taskbar are never left half done
        new WindowPart(hub, ui, data, port, same).Run(); return 0;
    }

    static int Short(string folder, Func<int> job) { Log.Start(folder); try { return job(); } catch (Exception e) { Log.Write("The short run was stopped by an error: " + e); return 9; } }

    /// <summary>Everything back. A running app does it itself. Otherwise it is done here, and the look is taken off, so that it does not come back at the next start.</summary>
    static int Restore(string data)
    {
        if (Hub.Tell(Hub.Background, "restore")) return 0; Autostart.On = false; var engine = new SettingsEngine(data); var o = engine.PutEverythingBack(); string desk = Path.Combine(data, "desk.json"); if (File.Exists(desk)) File.Move(desk, desk + ".old", true);
        Log.Write($"Everything put back: {o.Done.Count} changes" + (o.Refused.Count > 0 ? ", refused: " + string.Join(", ", o.Refused) : "")); return o.Refused.Count == 0 ? 0 : 1;
    }
}
