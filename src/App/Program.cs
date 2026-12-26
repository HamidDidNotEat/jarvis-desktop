using JarvisDesktop.App;

// JarvisDesktop.exe                 opens the window (starts the background part if needed)
//   --background                    only the background part: this is how it will start with Windows
//   --canvas  --quit                tells the running program to show the canvas or to end
//   --data <folder>  --ui <folder>  other folders, for tests
static class Program
{
    [STAThread]
    static int Main(string[] args)
    {
        string? Option(string name) { int i = Array.IndexOf(args, "--" + name); return i >= 0 && i + 1 < args.Length ? Path.GetFullPath(args[i + 1]) : null; }
        string command = new[] { "background", "canvas", "quit" }.FirstOrDefault(c => args.Contains("--" + c)) ?? "window";
        using var only = new Mutex(true, @"Local\JarvisDesktop", out bool first);
        if (!first) return Hub.SendToRunning(command) ? 0 : 1;
        if (command == "quit") return 0;
        string data = Option("data") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Jarvis Desktop");
        Log.Start(data);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Write("Stopped by an error: " + e.ExceptionObject);
        using var hub = new Hub(); SynchronizationContext.SetSynchronizationContext(hub);
        int i = Array.IndexOf(args, "--test-port"), port = i >= 0 ? int.Parse(args[i + 1]) : 0;   // only has an effect in the debug build
        using (var app = new JarvisApp(hub, Option("ui") ?? Path.Combine(AppContext.BaseDirectory, "ui"), data, port)) { app.Do(command); Hub.Loop(); }
        return 0;
    }
}
