using System.Runtime.InteropServices;

namespace JarvisDesktop.App;

/// <summary>The icon of the app on the desktop and in the Start menu. With it the app can always be opened, also when nothing of it runs any more.</summary>
static unsafe class Shortcut
{
    [DllImport("ole32.dll")] static extern int CoInitializeEx(void* no, uint how); [DllImport("ole32.dll")] static extern int CoCreateInstance(in Guid cls, void* outer, uint where, in Guid iid, out void* o);
    static void** T(void* o) => *(void***)o; static void Drop(void* o) { if (o != null) ((delegate* unmanaged<void*, uint>)T(o)[2])(o); }
    static string[] Places => [.. new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.Programs }.Select(Environment.GetFolderPath).Where(f => f.Length > 0).Select(f => Path.Combine(f, "Jarvis Desktop.lnk"))];
    public static bool On => Places.Any(File.Exists);

    /// <summary>Runs in a short second run of the program, because Windows loads a lot for it.</summary>
    public static int Set(bool on)
    {
        if (!on) { foreach (string f in Places) File.Delete(f); return 0; } _ = CoInitializeEx(null, 2); int hr = CoCreateInstance(new Guid("00021401-0000-0000-C000-000000000046"), null, 1, new Guid("000214F9-0000-0000-C000-000000000046"), out void* link); if (Log.Hr(hr, "Icon of the app: Windows gave no shortcut") < 0) return 1; void* file = null;
        try
        {
            void Text(int what, string text) { fixed (char* t = text) Log.Hr(((delegate* unmanaged<void*, char*, int>)T(link)[what])(link, t), "Icon of the app: part " + what); } string exe = Environment.ProcessPath!; Text(20, exe); Text(9, AppContext.BaseDirectory); Text(7, "Looks, bar, dock and the endless desktop. Here you can also go back to your own Windows."); fixed (char* t = exe) _ = ((delegate* unmanaged<void*, char*, int, int>)T(link)[17])(link, t, 0);
            var iid = new Guid("0000010b-0000-0000-C000-000000000046"); if (((delegate* unmanaged<void*, Guid*, void**, int>)T(link)[0])(link, &iid, &file) < 0) return 1; int wrong = 0;
            foreach (string to in Places) fixed (char* t = to) if (Log.Hr(((delegate* unmanaged<void*, char*, int, int>)T(file)[6])(file, t, 1), "Icon of the app: " + to) < 0) wrong++; return wrong;
        }
        finally { Drop(file); Drop(link); }
    }
}
