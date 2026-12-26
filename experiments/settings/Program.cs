using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using JarvisDesktop.Settings;
using Microsoft.Win32;

// Save and restore of Windows settings, as a dry run.
//   settings check   --catalogue <windows-settings.json>                   reads the real values, compares them with the list
//   settings dry-run --catalogue <...> --presets <presets.json> --preset x shows what a preset would change on this PC
//   settings selftest --catalogue <...> --presets <...> --work <folder>    tries everything in a private registry file
// The real registry is only ever READ here. All writing goes to a private file (a "hive") that no other program sees.
static class Program
{
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegLoadAppKeyW(string file, out nint key, int access, int options, int reserved);

    static int Main(string[] a)
    {
        Console.OutputEncoding = Encoding.UTF8;
        string Opt(string n) { int i = Array.IndexOf(a, "--" + n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : throw new ArgumentException($"--{n} is missing"); }
        try
        {
            switch (a.FirstOrDefault())
            {
                case "check": return Check(Opt("catalogue"));
                case "dry-run": return DryRun(Opt("catalogue"), Opt("presets"), Opt("preset"));
                case "selftest": return new SelfTest(Opt("catalogue"), Opt("presets"), Path.GetFullPath(Opt("work"))).Run();
                case "die-after": return SelfTest.DieAfter(Opt("work"), Opt("wanted"), int.Parse(Opt("n")), Opt("mode"));
                default: Console.Error.WriteLine("say: check, dry-run or selftest"); return 1;
            }
        }
        catch (Exception e) { Console.Error.WriteLine("Failed: " + e.Message); return 1; }
    }

    public static List<(Place Place, JsonNode Row)> Catalogue(string file) =>
        JsonNode.Parse(File.ReadAllText(file))!["settings"]!.AsArray()
            .Select(s => (new Place((string)s!["id"]!, (string)s["path"]!, (string)s["name"]! is "(Default)" ? "" : (string)s["name"]!), s)).ToList();

    /// <summary>Is the list in the project still right for this PC? Also proves that every value can be read and saved.</summary>
    static int Check(string catalogue)
    {
        int same = 0, different = 0;
        foreach (var (place, row) in Catalogue(catalogue))
        {
            var now = Reg.Read(place);
            var listed = FromCatalogue(place, row, now.KeyBase);
            if (now.SameAs(listed)) same++;
            else { different++; Console.WriteLine($"  changed since the list was made: {place.Id}: {listed.Text} -> {now.Text}"); }
        }
        Console.WriteLine($"{same} settings are exactly as in the list, {different} are different.");
        return 0;
    }

    static Saved FromCatalogue(Place p, JsonNode row, string keyBase)
    {
        if (!(bool)row["existsOnRealPc"]!) return new(p.Id, p.Path, p.Name, false, null, null, keyBase);
        string kind = (string)row["type"]!; var v = row["onRealPc"];
        string data = kind switch
        {
            "DWord" => unchecked((uint)(long)v!).ToString(CultureInfo.InvariantCulture),
            "Binary" => Convert.ToHexString(v!.AsArray().Select(b => (byte)(int)b!).ToArray()),
            _ => (string)v!
        };
        return new(p.Id, p.Path, p.Name, true, kind, [data], keyBase);
    }

    /// <summary>Turns a preset ("darkApps": 0, "accent": "#9dbd94") into exact registry values.</summary>
    public static List<Saved> Wanted(List<(Place Place, JsonNode Row)> catalogue, string presets, string name)
    {
        var preset = JsonNode.Parse(File.ReadAllText(presets))![name]?.AsObject() ?? throw new ArgumentException($"no preset named {name}");
        var by = catalogue.ToDictionary(c => c.Place.Id);
        var result = new List<Saved>();
        void Add(string id, string data)
        {
            var (place, row) = by[id];
            result.Add(new(id, place.Path, place.Name, true, (string)row["type"]!, [data], Reg.Read(place).KeyBase));
        }
        foreach (var (key, value) in preset)
        {
            if (key == "about") continue;
            if (key == "accent")
            {
                // One color, seven places. Windows stores some as AABBGGRR and some as AARRGGBB.
                uint rgb = uint.Parse(((string)value!).TrimStart('#'), NumberStyles.HexNumber), r = rgb >> 16 & 255, g = rgb >> 8 & 255, b = rgb & 255;
                string abgr = (0xFF000000 | b << 16 | g << 8 | r).ToString(), argb = (0xC4000000 | rgb).ToString();
                Add("accentColor", abgr); Add("accentMenu", abgr); Add("colorizationColor", argb); Add("colorizationAfterglow", argb);
                byte Mix(uint c, double k) => (byte)Math.Clamp(k >= 0 ? c + (255 - c) * k : c * (1 + k), 0, 255);
                var shades = new[] { .7, .45, .2, 0, -.2, -.45, -.65 };
                Add("accentPalette", Convert.ToHexString(shades.SelectMany(k => new byte[] { Mix(r, k), Mix(g, k), Mix(b, k), 0 }).Concat(new byte[] { 0xF7, 0x63, 0x0C, 0 }).ToArray()));
                Add("startMenuColor", (0xFF000000u | (uint)Mix(b, -.2) << 16 | (uint)Mix(g, -.2) << 8 | Mix(r, -.2)).ToString());
            }
            else Add(key, value!.GetValueKind() == JsonValueKind.String ? (string)value! : ((long)value!).ToString(CultureInfo.InvariantCulture));
        }
        return result;
    }

    static int DryRun(string catalogue, string presets, string preset)
    {
        var list = Catalogue(catalogue); var by = list.ToDictionary(c => c.Place.Id);
        var wanted = Wanted(list, presets, preset); var plan = SettingsEngine.Plan(wanted);
        Console.WriteLine($"Preset \"{preset}\": {plan.Count} of {wanted.Count} settings would change. Nothing was changed.\n");
        foreach (var c in plan)
            Console.WriteLine($"  {(string)by[c.Wanted.Id].Row["label"]!,-46} {Short(c.Now, by),-22} -> {Short(c.Wanted, by),-22} {(string)by[c.Wanted.Id].Row["takesEffect"]!}");
        return 0;
    }

    static string Short(Saved v, Dictionary<string, (Place Place, JsonNode Row)> by) =>
        !v.Exists ? "not set" : v.Kind == "Binary" ? v.Data![0][..Math.Min(12, v.Data[0].Length)] + "..." :
        ((string)by[v.Id].Row["values"]!).StartsWith("0xAA") ? "#" + uint.Parse(v.Data![0]).ToString("X8") : v.Text;

    /// <summary>From here on, the engine reads and writes a private registry file instead of the real registry.</summary>
    public static void EnterSandbox(string file)
    {
        int e = RegLoadAppKeyW(file, out var handle, 0xF003F, 0, 0);
        if (e != 0) throw new IOException($"The private registry file could not be opened ({e})");
        var root = RegistryKey.FromHandle(new Microsoft.Win32.SafeHandles.SafeRegistryHandle(handle, true));
        Reg.User = root.CreateSubKey("user", true);
        Reg.Machine = root.CreateSubKey("machine", true);
        AssertSandbox();
    }

    /// <summary>Stops the program if a write could still reach the real registry.</summary>
    static void AssertSandbox()
    {
        string mark = "jdt-" + Guid.NewGuid();
        Reg.User.CreateSubKey(mark).Dispose(); Reg.Machine.CreateSubKey(mark).Dispose();
        using var a = Registry.CurrentUser.OpenSubKey(mark); using var b = Registry.LocalMachine.OpenSubKey(mark);
        bool leaked = a != null || b != null || ReferenceEquals(Reg.User, Registry.CurrentUser) || ReferenceEquals(Reg.Machine, Registry.LocalMachine);
        Reg.User.DeleteSubKey(mark); Reg.Machine.DeleteSubKey(mark);
        if (leaked) throw new InvalidOperationException("Not in the sandbox. Nothing was tested.");
    }

    /// <summary>Everything in the private file as text, keys included, so that two moments can be compared letter by letter.</summary>
    public static string Dump()
    {
        var sb = new StringBuilder();
        void Walk(RegistryKey k, string at)
        {
            foreach (var n in k.GetValueNames().Order(StringComparer.Ordinal))
            {
                object v = k.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames)!;
                sb.Append(at).Append(" | ").Append(n).Append(" | ").Append(k.GetValueKind(n)).Append(" | ").AppendLine(v switch { byte[] b => Convert.ToHexString(b), string[] s => string.Join('\0', s), _ => v.ToString() });
            }
            foreach (var s in k.GetSubKeyNames().Order(StringComparer.Ordinal)) { sb.Append(at).Append('\\').AppendLine(s); using var c = k.OpenSubKey(s)!; Walk(c, at + '\\' + s); }
        }
        Walk(Reg.User, "HKCU"); Walk(Reg.Machine, "HKLM");
        return sb.ToString();
    }
}

/// <summary>Tries save, apply, undo, crash and restore in a private copy of the 42 real values.</summary>
sealed class SelfTest(string catalogue, string presets, string work)
{
    int _ok, _bad;
    void Expect(bool good, string what) { if (good) _ok++; else { _bad++; Console.WriteLine("  WRONG: " + what); } }

    public int Run()
    {
        if (Directory.Exists(work) && Directory.EnumerateFileSystemEntries(work).Any()) throw new IOException("the work folder must be empty");
        Directory.CreateDirectory(work);
        var list = Program.Catalogue(catalogue);
        var real = list.Select(c => Reg.Read(c.Place)).ToList();          // read the real PC, before entering the sandbox

        string pristine = Path.Combine(work, "pristine.hive");
        RunInSandbox(pristine, "fill", real, null);
        string start = File.ReadAllText(Path.Combine(work, "dump.txt"));
        Console.WriteLine($"Copied {real.Count(v => v.Exists)} real values into a private registry file ({real.Count(v => !v.Exists)} settings are not set on this PC).");

        foreach (var name in new[] { "monolith-forest", "light", "everything" })
        {
            string file = Fresh(pristine, name), data = Path.Combine(work, name);
            var wanted = WantedFile(list, name, file);
            int total = RunInSandbox(file, "apply", wanted, data);
            string changed = File.ReadAllText(Path.Combine(work, "dump.txt"));
            Expect(changed != start, name + ": nothing changed");
            RunInSandbox(file, "putback", null, data);
            Expect(File.ReadAllText(Path.Combine(work, "dump.txt")) == start, name + ": put everything back is not identical");
            Console.WriteLine($"{name}: {total} changes applied and checked, then everything put back: identical.");

            // The hard part: the program dies just before write number n. Then a new start must be able to repair it.
            int crashes = 0;
            for (int n = 0; n <= total; n++)
            {
                file = Fresh(pristine, $"{name}-crash{n}"); data = Path.Combine(work, $"{name}-crash{n}");
                Child(file, data, wanted, n, "apply");
                RunInSandbox(file, "putback", null, data);
                bool same = File.ReadAllText(Path.Combine(work, "dump.txt")) == start;
                Expect(same, $"{name}: crash before write {n}, not identical after the repair");
                if (same) crashes++;
            }
            Console.WriteLine($"{name}: killed at {total + 1} different moments while applying, repaired {crashes} times.");

            // Dying while putting things back must not lose anything either.
            crashes = 0;
            for (int n = 0; n <= total; n += Math.Max(1, total / 8))
            {
                file = Fresh(pristine, $"{name}-back{n}"); data = Path.Combine(work, $"{name}-back{n}");
                RunInSandbox(file, "apply", wanted, data);
                Child(file, data, wanted, n, "putback");
                RunInSandbox(file, "putback", null, data);
                bool same = File.ReadAllText(Path.Combine(work, "dump.txt")) == start;
                Expect(same, $"{name}: crash while putting back, step {n}");
                if (same) crashes++;
            }
            Console.WriteLine($"{name}: killed {crashes} times while putting things back, always repaired.");
        }

        // Preset after preset, then "undo the last change", then "put everything back".
        {
            string file = Fresh(pristine, "chain"), data = Path.Combine(work, "chain");
            RunInSandbox(file, "apply", WantedFile(list, "monolith-forest", file), data); string first = File.ReadAllText(Path.Combine(work, "dump.txt"));
            RunInSandbox(file, "apply", WantedFile(list, "everything", file), data);
            RunInSandbox(file, "undolast", null, data); Expect(File.ReadAllText(Path.Combine(work, "dump.txt")) == first, "undo the last change");
            RunInSandbox(file, "apply", WantedFile(list, "light", file), data);
            // Someone changes a setting by hand after us: the app must notice it.
            int seen = RunInSandbox(file, "someone", null, data); Expect(seen == 1, $"a change by someone else must be noticed (noticed {seen})");
            RunInSandbox(file, "putback", null, data); Expect(File.ReadAllText(Path.Combine(work, "dump.txt")) == start, "three presets in a row, then put everything back");
            Console.WriteLine("Three presets in a row, undo of the last one, a change by someone else, put everything back: checked.");
        }
        // Files for the restore script that works without the app.
        {
            string file = Fresh(pristine, "script"), data = Path.Combine(work, "script");
            RunInSandbox(file, "apply", WantedFile(list, "everything", file), data);
            File.WriteAllText(Path.Combine(work, "start-dump.txt"), start);
        }
        string refused = Path.Combine(work, "refused.txt");
        if (File.Exists(refused)) Console.WriteLine("Guarded by Windows, no program may change it: " + string.Join(", ", File.ReadAllLines(refused)));
        Console.WriteLine($"\n{_ok} checks fine, {_bad} wrong.");
        return _bad == 0 ? 0 : 1;
    }

    string Fresh(string pristine, string name) { string f = Path.Combine(work, name + ".hive"); File.Copy(pristine, f); return f; }

    // Each step runs in its own process, because a process cannot leave the sandbox again, and because this is how the app would restart.
    int RunInSandbox(string hive, string step, object? values, string? data)
    {
        string? file = null;
        if (values is string s) file = s;
        else if (values is List<Saved> v) File.WriteAllText(file = Path.Combine(work, "values.json"), JsonSerializer.Serialize(v));
        return Start(hive, step, file, data ?? work, -1);
    }
    void Child(string hive, string data, string wanted, int n, string mode) => Start(hive, mode, wanted, data, n);

    int Start(string hive, string step, string? wanted, string data, int dieAfter)
    {
        var info = new ProcessStartInfo(Environment.ProcessPath!) { RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var x in new[] { "die-after", "--work", hive + "|" + data + "|" + work, "--wanted", wanted ?? "-", "--n", dieAfter.ToString(), "--mode", step }) info.ArgumentList.Add(x);
        using var p = Process.Start(info)!;
        string o = p.StandardOutput.ReadToEnd(), e = p.StandardError.ReadToEnd();
        p.WaitForExit();
        if (dieAfter < 0 && p.ExitCode != 0) throw new Exception($"{step}: {e}{o}");
        return int.TryParse(o.Trim(), out int n) ? n : 0;
    }

    string WantedFile(List<(Place, JsonNode)> list, string preset, string hive)
    {
        // The deepest existing key is the same in the copy as on the real PC, because all keys were copied.
        string f = Path.Combine(work, "wanted-" + preset + ".json");
        File.WriteAllText(f, JsonSerializer.Serialize(Program.Wanted(list, presets, preset)));
        return f;
    }

    /// <summary>The child process: enters the sandbox, does one step, and may be killed in the middle.</summary>
    public static int DieAfter(string where, string wantedFile, int n, string mode)
    {
        var parts = where.Split('|'); string hive = parts[0], data = parts[1], work = parts[2];
        var values = wantedFile == "-" ? [] : JsonSerializer.Deserialize<List<Saved>>(File.ReadAllText(wantedFile))!;
        Program.EnterSandbox(hive);
        var engine = new SettingsEngine(data);
        if (n >= 0) engine.BeforeWrite = i => { if (i == n) Process.GetCurrentProcess().Kill(); };
        int result = 0;
        switch (mode)
        {
            case "fill":
                foreach (var v in values)
                {
                    // Also create the keys that exist without the value, so the copy has the same shape as the real registry.
                    var hiveKey = v.KeyBase.StartsWith("HKLM") ? Reg.Machine : Reg.User;
                    if (v.KeyBase.Length > 5) hiveKey.CreateSubKey(v.KeyBase[5..]).Dispose();
                    try { if (v.Exists) Reg.Write(v); }
                    catch (UnauthorizedAccessException) { }   // guarded by Windows, even in a private file: stays out of the copy
                }
                break;
            case "apply": result = engine.Apply("test", values).Count; if (engine.Refused.Count > 0) File.WriteAllLines(Path.Combine(work, "refused.txt"), engine.Refused); break;
            case "putback": result = engine.PutEverythingBack(); break;
            case "undolast": result = engine.UndoLast(); break;
            case "someone":
                using (var k = Reg.User.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize")) k.SetValue("EnableTransparency", 1, RegistryValueKind.DWord);
                result = engine.ChangedByOthers().Count; break;
        }
        File.WriteAllText(Path.Combine(work, "dump.txt"), Program.Dump());
        Console.WriteLine(result);
        return 0;
    }
}
