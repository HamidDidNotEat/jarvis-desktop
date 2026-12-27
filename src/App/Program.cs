using JarvisDesktop.App;

// JarvisDesktop.exe                 opens the window (and starts the background part if it does not run yet)
//   --background                    only the background part: this is how it will start with Windows
//   --canvas  --quit                tells the background part to show the canvas, or to end
//   --icons <folder> <size>         reads the icons for the dock into small files and ends
//   --data <folder>  --ui <folder>  other folders, for tests
static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 3 && args[0] == "--icons") return JarvisDesktop.Bars.Bars.Helper(args[1], int.Parse(args[2]));               // a very short run, only for the pictures of the dock
        string? Folder(string name) { int i = Array.IndexOf(args, "--" + name); return i >= 0 && i + 1 < args.Length ? Path.GetFullPath(args[i + 1]) : null; }
        string role = new[] { "background", "canvas", "quit" }.FirstOrDefault(c => args.Contains("--" + c)) ?? "window";
        if (role is "canvas" or "quit") return Hub.Tell(Hub.Background, role) || role == "quit" ? 0 : 1;

        string data = Folder("data") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Jarvis Desktop"), ui = Folder("ui") ?? Path.Combine(AppContext.BaseDirectory, "ui");
        int t = Array.IndexOf(args, "--test-port"), port = t >= 0 && t + 1 < args.Length ? int.Parse(args[t + 1]) : 0;                // tests: nothing is seen on the screen. In the debug build the test can also look into the page
        string same = $"--data \"{data}\" --ui \"{ui}\"" + (port > 0 ? " --test-port " + port : "");
        using var only = new Mutex(true, @"Local\JarvisDesktop." + role, out bool first);
        if (!first) { if (role == "window") Hub.Tell(Hub.Window, "show"); return 0; }
        Log.Start(data); AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write($"The {role} part was stopped by an error: {e.ExceptionObject}");

        using var hub = new Hub(role == "window" ? Hub.Window : Hub.Background); SynchronizationContext.SetSynchronizationContext(hub);
        if (role == "background") { using var app = new JarvisApp(hub, data, same, port > 0); Hub.Loop(); return 0; }
        new WindowPart(hub, ui, data, port, same).Run(); return 0;
    }
}
