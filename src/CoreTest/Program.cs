using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using JarvisDesktop;
using JarvisDesktop.Settings;
using Microsoft.Win32;

// core-test --work <empty folder> [--restore <restore.ps1>]     save, change and put back, without touching this PC:
//   the registry is a private file with a copy of the real values, and Windows' own functions are played by FakeWindows
// core-test --colors <picture ...>                              the colors the app would take from these pictures
static class Program
{
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegLoadAppKeyW(string file, out nint key, int access, int options, int reserved);
    static int _good, _bad; static void Expect(bool ok, string what) { if (ok) _good++; else { _bad++; Console.WriteLine("  WRONG: " + what); } }
    static readonly FakeWindows Fake = new(); static JsonElement J(object v) => JsonSerializer.SerializeToElement(v); static Chosen C(string id, string? variant = null, params (string, object)[] tunes) => new(id, variant, tunes.ToDictionary(t => t.Item1, t => J(t.Item2)));

    static int Main(string[] a)
    {
        Console.OutputEncoding = Encoding.UTF8; string? Opt(string n) { int i = Array.IndexOf(a, "--" + n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        if (a.Length > 1 && a[0] == "--colors") { foreach (string f in a[1..]) { using var p = Photo.Load(f); var c = Palette.Of(p); Console.WriteLine($"{Path.GetFileName(f),-24} {p.Width}x{p.Height}  accent #{c.Accent:x6}  on #{c.On:x6}  tint #{c.Tint:x6}  ground #{c.Ground:x6}  veil {c.Veil}"); } return 0; }
        string work = Path.GetFullPath(Opt("work") ?? throw new ArgumentException("--work is missing")); if (Directory.Exists(work) && Directory.EnumerateFileSystemEntries(work).Any()) throw new IOException("the work folder must be empty"); Directory.CreateDirectory(work);

        // Copy the real values, then never look at the real registry again
        var real = Catalogue.All.Where(e => e.Path.StartsWith("HK", StringComparison.Ordinal)).Select(e => Reg.Read(new(e.Id, e.Path, e.Name))).ToList();
        string hive = Path.Combine(work, "private.hive"); int error = RegLoadAppKeyW(hive, out nint handle, 0xF003F, 0, 0); if (error != 0) throw new IOException("private registry file: " + error);
        var root = RegistryKey.FromHandle(new Microsoft.Win32.SafeHandles.SafeRegistryHandle(handle, true)); Reg.User = root.CreateSubKey("user", true); Reg.Machine = root.CreateSubKey("machine", true); Live.Os = Fake;
        string mark = "jdt-" + Guid.NewGuid(); Reg.User.CreateSubKey(mark).Dispose(); if (Registry.CurrentUser.OpenSubKey(mark) != null) throw new InvalidOperationException("Not in the private file. Stopped."); Reg.User.DeleteSubKey(mark);
        if (a.Contains("--bare")) real = [.. real.Select(v => v.Id is "taskbarBlinks" or "colorHistory5" or "colorHistory4" or "transparency" or "darkSystem" or "blurBalance" ? v with { Exists = false, Kind = null, Data = null } : v.Id is "spotlight" ? v with { Exists = false, Kind = null, Data = null, KeyBase = @"HKCU\Software\Microsoft\Windows\CurrentVersion" } : v)];   // a Windows on which some things were never set
        foreach (var v in real) { if (v.KeyBase.Length > 5) Reg.User.CreateSubKey(v.KeyBase[5..]).Dispose(); if (v.Exists) Reg.Write(v); }
        Terminal.File = Path.Combine(work, "terminal.json"); File.WriteAllText(Terminal.File, "// my own comment\n{\n  \"profiles\": { \"defaults\": { \"opacity\": 100 }, \"list\": [] }, // end\n  \"theme\": \"dark\",\n}\n");
        Console.WriteLine($"{real.Count(v => v.Exists)} real values copied, {real.Count(v => !v.Exists)} are not set on this PC.");

        string start = Dump(), data = Path.Combine(work, "data"), walls = Path.Combine(work, "walls"); Directory.CreateDirectory(walls); foreach (var w in Looks.Walls) File.WriteAllText(Path.Combine(walls, w.Id + ".jpg"), w.Id); string Wall(string id) => Path.Combine(walls, id + ".jpg");
        var engine = new SettingsEngine(data); Looks.Own = Store.OwnNow(engine); Console.WriteLine($"Own Windows: accent #{Looks.Own.Accent:x6}, dark {Looks.Own.Dark}, glass {Looks.Own.Glass}, motion {Looks.Own.Motion}");
        List<Saved> Want(Chosen c, bool alive = true) => Catalogue.Wanted(Looks.Of(c), alive, id => id == "own" ? null : Wall(id));

        // 1. every look on its own, there and back
        var looks = Looks.All.Select(l => C(l.Id, l.Variant)).Append(C("mywindows", null, ("dock", "float"))).Append(C("mywindows", null, ("motion", "off"), ("glass", false))).Append(C("monolith", "city", ("dark", false), ("wall", "grey"), ("accent", "#f08fa8"))).ToList();
        foreach (var c in looks)
        {
            var o = engine.Reach(Want(c)); string name = c.Id + " " + c.Variant + " " + string.Join(' ', c.Tunes.Keys); Expect(o.Refused.Count == 0, name + ": refused " + string.Join(", ", o.Refused)); Expect(engine.Plan(Want(c)).Count == 0, name + ": not reached"); Expect(engine.Reach(Want(c)).Done.Count == 0, name + ": the same look again changes something");
            int shown = ChangeRun.Changed(engine).Count; var back = engine.PutEverythingBack(); Expect(Dump() == start, name + ": put back is not identical"); Expect(!File.Exists(engine.OriginalsFile) && engine.Originals.Count == 0, name + ": the original values were not closed"); Console.WriteLine($"  {name,-34} {o.Done.Count,3} changes ({shown} lines for the user), {back.Done.Count,3} put back");
        }
        // 2. one after the other, single parts put back, the taskbar when the app ends
        foreach (var c in looks) engine.Reach(Want(c)); engine.Reach(Want(C("monolith", "forest"))); Expect(Fake.TaskbarHides, "the taskbar should hide itself"); engine.Reach(Want(C("monolith", "forest"), alive: false)); Expect(Fake.TaskbarHides == FakeWindows.HidesAtStart, "the taskbar has to be back when the app ends");
        engine.Reach(Want(C("monolith", "forest", ("wall", "own"), ("accent", "own")))); Expect(engine.Plan([]).All(p => Catalogue.Of(p.Wanted.Id)!.Id is not ("wallpaper" or "accent" or "accentMenu")), "picture and accent color should be back"); Expect(Fake.Picture.Any(x => x.Contains(@"C:\mine\")), "the own picture should be back");
        engine.PutEverythingBack(); Expect(Dump() == start, "after many looks: not identical");
        // 3. the program dies just before write number n
        int crashes = 0; foreach (var c in new[] { looks[0], looks[4], looks[^1] }) for (int n = 0; n < 40; n++)
            {
                var dying = new SettingsEngine(data) { BeforeWrite = i => { if (i == n) throw new OperationCanceledException(); } }; bool died = false; try { dying.Reach(Want(c)); } catch (OperationCanceledException) { died = true; }
                new SettingsEngine(data).PutEverythingBack(); Expect(Dump() == start, $"{c.Id}: stopped before write {n}, not identical after the repair"); if (!died) break; crashes++;
                engine.Reach(Want(c)); var dyingBack = new SettingsEngine(data) { BeforeWrite = i => { if (i == n) throw new OperationCanceledException(); } }; try { dyingBack.PutEverythingBack(); } catch (OperationCanceledException) { } new SettingsEngine(data).PutEverythingBack(); Expect(Dump() == start, $"{c.Id}: stopped while putting back, step {n}");
            }
        Console.WriteLine($"Stopped at {crashes} moments, there and on the way back: always repaired.");
        // 4. the picture file of the user is gone (Wallpaper Engine throws its files away)
        string gone = Path.Combine(work, "gone.jpg"); File.WriteAllText(gone, "x"); Fake.Picture = ["position=5", "color=000000", "kind=picture", @"\\?\left|" + gone, @"\\?\right|" + gone]; engine.Reach(Want(looks[0])); File.Delete(gone); var r = engine.PutEverythingBack(); Expect(r.Refused.Count == 0 && Fake.Picture[3].Contains("wallpaper-"), "the spare copy of the picture should be used: " + Fake.Picture[3]); Fake.Reset(); foreach (var v in real) Reg.Write(v); Expect(Dump() == start, "start state");
        // 5. the terminal: only our lines go back when the user has changed something else in between
        engine.Reach(Want(looks[0])); Expect(File.ReadAllText(Terminal.File).Contains("\"focus\""), "terminal without title bar"); File.WriteAllText(Terminal.File, File.ReadAllText(Terminal.File).Replace("\"dark\"", "\"light\"")); engine.PutEverythingBack(); string t = File.ReadAllText(Terminal.File); Expect(t.Contains("\"light\"") && !t.Contains("focus") && t.Contains("\"opacity\": 100"), "terminal: the user's own change must stay: " + t); File.WriteAllText(Terminal.File, "// my own comment\n{\n  \"profiles\": { \"defaults\": { \"opacity\": 100 }, \"list\": [] }, // end\n  \"theme\": \"dark\",\n}\n");
        // Windows does not tell one value: only this one is left alone and named
        Fake.Silent = true; var some = engine.Reach(Want(looks[0])); Expect(some.Refused.SequenceEqual(["wallpaper"]) && some.Done.Count > 5 && engine.Originals.All(v => v.Id != "wallpaper"), "one unreadable value: " + string.Join(", ", some.Refused)); engine.PutEverythingBack(); Fake.Silent = false; Expect(Dump() == start, "after an unreadable value: not identical");
        engine.Reach(Want(looks[0])); Fake.Silent = true; var half = engine.PutEverythingBack(); Expect(half.Refused.Contains("wallpaper") && engine.Originals.Any(v => v.Id == "wallpaper"), "a value that cannot be read must not count as put back"); Fake.Silent = false; Expect(engine.PutEverythingBack().Refused.Count == 0 && Dump() == start && engine.Originals.Count == 0, "the second try brings it back");
        var desk = new DeskState(Path.Combine(work, "desk"), (_, _) => { }); desk.Apply(looks[0]); desk.Keep("a"); desk.Apply(looks[4]); desk.PutAllBack(); Expect(desk.Active.IsMyWindows && desk.KeepLeft == 0, "put everything back while a look is being tried"); desk.Apply(looks[0]); desk.Keep("practice"); desk.StartReal(); desk.Apply(looks[3]); desk.Revert(); Expect(desk.Active.IsMyWindows, "a look that was only practiced must not come back for real");
        // 6. put everything back without the app
        if (Opt("restore") is { } script)
        {
            engine.Reach(Want(looks[0])); File.WriteAllText(Path.Combine(work, "fake.json"), JsonSerializer.Serialize(new { Fake.TaskbarHides })); root.Flush(); string changed = Dump(); Expect(changed != start, "nothing to restore");
            string load = $"$env:JARVIS_TEST='1'; & '{script}' -Folder '{data}' -Hive '{hive}'"; var i = new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -Command \"{load}\"") { RedirectStandardOutput = true, RedirectStandardError = true }; using var p = Process.Start(i)!; string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd(); p.WaitForExit(); Console.WriteLine("  script: " + o.Trim().Replace("\n", "\n  script: "));
            Expect(DumpRegistry() == start[..start.IndexOf("WINDOWS", StringComparison.Ordinal)], "the script did not put the registry back"); foreach (string must in new[] { "taskbar", "picture", "animation" }) Expect(o.Contains(must, StringComparison.OrdinalIgnoreCase), "the script says nothing about: " + must); Expect(File.ReadAllText(Terminal.File).StartsWith("// my own comment", StringComparison.Ordinal), "the script did not put the terminal back");
        }
        Console.WriteLine($"\n{_good} checks fine, {_bad} wrong."); return _bad == 0 ? 0 : 1;
    }

    static string Dump() => DumpRegistry() + "WINDOWS\n" + string.Join('\n', Fake.Picture) + "\n" + Fake.TaskbarHides + Fake.Effect("ClientAnimation") + Fake.Effect("MinimizeAnimation") + Fake.Accent + "\n" + (File.Exists(Terminal.File) ? File.ReadAllText(Terminal.File) : "");
    static string DumpRegistry()
    {
        var sb = new StringBuilder();
        void Walk(RegistryKey k, string at)
        {
            foreach (var n in k.GetValueNames().Order(StringComparer.Ordinal)) { object v = k.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames)!; sb.Append(at).Append(" | ").Append(n).Append(" | ").Append(k.GetValueKind(n)).Append(" | ").Append(v switch { byte[] b => Convert.ToHexString(b), string[] s => string.Join('\0', s), _ => v.ToString() }).Append('\n'); }
            foreach (var s in k.GetSubKeyNames().Order(StringComparer.Ordinal)) { sb.Append(at).Append('\\').Append(s).Append('\n'); using var c = k.OpenSubKey(s)!; Walk(c, at + '\\' + s); }
        }
        Walk(Reg.User, "HKCU"); return sb.ToString();
    }
}

/// <summary>Plays Windows: remembers what it is told, and changes the same registry values by itself as the real one does.</summary>
sealed class FakeWindows : Os
{
    public const bool HidesAtStart = false; const string A = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent", D = @"Software\Microsoft\Windows\DWM", H = @"Software\Microsoft\Windows\CurrentVersion\Themes\History\Colors", W = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers";
    readonly Dictionary<string, bool> _effects = new() { ["ClientAnimation"] = true, ["MinimizeAnimation"] = true }; string[] _picture = []; public FakeWindows() => Reset();
    public bool Silent; public void Reset() => _picture = ["position=5", "color=000000", "kind=picture", @"\\?\left|C:\mine\sea.jpg", @"\\?\right|C:\mine\hills.jpg"];
    public override bool Effect(string name) => _effects[name]; public override void Effect(string name, bool on) => _effects[name] = on;
    public override bool TaskbarHides { get; set; } = HidesAtStart;
    public override (uint Start, uint Accent) Accent
    {
        get { using var k = Reg.User.OpenSubKey(A)!; return (unchecked((uint)(int)k.GetValue("StartColorMenu")!), unchecked((uint)(int)k.GetValue("AccentColorMenu")!)); }
        set
        {
            using var k = Reg.User.CreateSubKey(A); using var d = Reg.User.CreateSubKey(D); using var h = Reg.User.CreateSubKey(H); int a = unchecked((int)value.Accent); k.SetValue("StartColorMenu", unchecked((int)value.Start), RegistryValueKind.DWord); k.SetValue("AccentColorMenu", a, RegistryValueKind.DWord); k.SetValue("AccentPalette", new byte[32], RegistryValueKind.Binary);
            d.SetValue("AccentColor", a, RegistryValueKind.DWord); d.SetValue("ColorizationColor", 1, RegistryValueKind.DWord); d.SetValue("ColorizationColorBalance", 50, RegistryValueKind.DWord); for (int i = 5; i > 0; i--) if (h.GetValue("ColorHistory" + (i - 1)) is int c) h.SetValue("ColorHistory" + i, c, RegistryValueKind.DWord); h.SetValue("ColorHistory0", a, RegistryValueKind.DWord);
        }
    }
    public override string[] Picture
    {
        get => Silent ? throw new COMException("no answer") : _picture;
        set { _picture = [.. value.Where(x => !x.StartsWith("folder=", StringComparison.Ordinal)).Select(x => { var s = x.Split('|'); return s.Length > 2 ? s[0] + "|" + s[1] : x; })]; using var k = Reg.User.CreateSubKey(W); k.SetValue("BackgroundType", 0, RegistryValueKind.DWord); k.SetValue("BackgroundHistoryPath0", value[^1].Split('|')[1].ToLower(CultureInfo.InvariantCulture)); }
    }
    public override void Announce(bool colors, bool taskbar) { } public override void Settle() { }
}
