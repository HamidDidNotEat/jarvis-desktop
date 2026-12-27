#if DEBUG
using System.Runtime.InteropServices;
using System.Text.Json;
using JarvisDesktop.Settings;
using Microsoft.Win32;

namespace JarvisDesktop.App;

/// <summary>
/// For tests: a Windows that only exists in a folder. The registry is a private file with a copy of the real values, and pictures, taskbar,
/// animations are only remembered. So the whole app can be tried with "real" changes, and this PC stays as it is. Not in the release version.
/// Switched on with the environment variable JARVIS_PRETEND = folder, for the app and all its short runs.
/// </summary>
sealed class Pretend(string folder) : Os
{
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegLoadAppKeyW(string file, out nint key, int access, int options, int reserved);
    sealed record State(Dictionary<string, bool> Effects, bool Hides, string[] Picture, List<string> Told);
    static readonly State Start = new(new() { ["ClientAnimation"] = true, ["MinimizeAnimation"] = true }, false, ["position=4", "color=000000", "kind=picture", @"\\?\one|C:\Windows\Web\Wallpaper\Windows\img0.jpg", @"\\?\two|C:\Windows\Web\Wallpaper\Windows\img0.jpg"], []);
    string FileName => Path.Combine(folder, "pretend.json"); const string A = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
    State Now { get => File.Exists(FileName) ? JsonSerializer.Deserialize<State>(File.ReadAllBytes(FileName))! : Start; set => File.WriteAllBytes(FileName, JsonSerializer.SerializeToUtf8Bytes(value)); }

    public static bool Enter()
    {
        if (Environment.GetEnvironmentVariable("JARVIS_PRETEND") is not { Length: > 3 } folder) return false; Directory.CreateDirectory(folder); string hive = Path.Combine(folder, "private.hive"); bool fresh = !File.Exists(hive);
        var real = fresh ? Catalogue.All.Where(e => e.Path.StartsWith("HK", StringComparison.Ordinal)).Select(e => Reg.Read(new(e.Id, e.Path, e.Name))).ToList() : []; int error = RegLoadAppKeyW(hive, out nint handle, 0xF003F, 0, 0); if (error != 0) throw new IOException("private registry file: " + error);
        var root = RegistryKey.FromHandle(new Microsoft.Win32.SafeHandles.SafeRegistryHandle(handle, true)); Reg.User = root.CreateSubKey("user", true); Reg.Machine = root.CreateSubKey("machine", true); foreach (var v in real) if (v.Exists) Reg.Write(v);
        Live.Os = new Pretend(folder); Terminal.File = Path.Combine(folder, "terminal.json"); if (fresh) File.WriteAllText(Terminal.File, "{ \"profiles\": { \"defaults\": {}, \"list\": [] } }"); return true;
    }
    public override bool Effect(string name) => Now.Effects[name]; public override void Effect(string name, bool on) { var s = Now; s.Effects[name] = on; Now = s; }
    public override bool TaskbarHides { get => Now.Hides; set => Now = Now with { Hides = value }; }
    public override (uint Start, uint Accent) Accent { get { using var k = Reg.User.OpenSubKey(A); return (unchecked((uint)(k?.GetValue("StartColorMenu") as int? ?? 0)), unchecked((uint)(k?.GetValue("AccentColorMenu") as int? ?? 0))); } set { using var k = Reg.User.CreateSubKey(A); k.SetValue("StartColorMenu", unchecked((int)value.Start), RegistryValueKind.DWord); k.SetValue("AccentColorMenu", unchecked((int)value.Accent), RegistryValueKind.DWord); } }
    public override string[] Picture { get => Now.Picture; set => Now = Now with { Picture = [.. value.Select(x => string.Join('|', x.Split('|').Take(2)))] }; }
    public override void Announce(bool colors, bool taskbar) { var s = Now; s.Told.Add($"colors {colors}, taskbar {taskbar}"); Now = s; }
    public override void Settle() { }
}
#endif
