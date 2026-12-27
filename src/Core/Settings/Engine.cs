using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace JarvisDesktop.Settings;

/// <summary>Where a setting lives: a registry value (HKCU\Control Panel\Desktop + MenuShowDelay), or WINDOWS\... for what Windows has its own function for.</summary>
public sealed record Place(string Id, string Path, string Name);

/// <summary>
/// One value exactly as it was found: whether it existed, its type and its data.
/// KeyBase is the deepest registry key that already existed, so that undo can also remove the keys we had to create.
/// </summary>
public sealed record Saved(string Id, string Path, string Name, bool Exists, string? Kind, string[]? Data, string KeyBase)
{
    public bool SameAs(Saved other) => Exists == other.Exists && Kind == other.Kind && (Data ?? []).SequenceEqual(other.Data ?? []);
    [JsonIgnore] public Place Place => new(Id, Path, Name);
    [JsonIgnore] public string Text => !Exists ? "not set" : Data is { Length: 1 } ? Data[0] : string.Join(", ", Data ?? []);
}

/// <summary>Reads and writes single registry values without losing their type.</summary>
public static class Reg
{
    /// <summary>The two places the app may touch. Tests replace both with a private file, so they can never reach the real settings.</summary>
    public static RegistryKey User = Registry.CurrentUser, Machine = Registry.LocalMachine;

    static (RegistryKey Hive, string Sub) Split(string path)
    {
        int cut = path.IndexOf('\\');
        return (path[..cut] switch { "HKCU" => User, "HKLM" => Machine, var other => throw new NotSupportedException($"The app never touches {other}") }, path[(cut + 1)..]);
    }

    public static Saved Read(Place p)
    {
        var (hive, sub) = Split(p.Path); using var key = hive.OpenSubKey(sub); string hiveName = p.Path[..4];
        if (key == null)
        {
            string up = sub;
            while (up.Contains('\\')) { up = up[..up.LastIndexOf('\\')]; using var parent = hive.OpenSubKey(up); if (parent != null) return new(p.Id, p.Path, p.Name, false, null, null, hiveName + '\\' + up); }
            return new(p.Id, p.Path, p.Name, false, null, null, hiveName);
        }
        if (!key.GetValueNames().Contains(p.Name, StringComparer.OrdinalIgnoreCase)) return new(p.Id, p.Path, p.Name, false, null, null, p.Path);

        var kind = key.GetValueKind(p.Name); object raw = key.GetValue(p.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)!;
        string[] data = kind switch
        {
            RegistryValueKind.DWord => [((uint)(int)raw).ToString(CultureInfo.InvariantCulture)],
            RegistryValueKind.QWord => [((ulong)(long)raw).ToString(CultureInfo.InvariantCulture)],
            RegistryValueKind.String or RegistryValueKind.ExpandString => [(string)raw],
            RegistryValueKind.MultiString => (string[])raw,
            RegistryValueKind.Binary => [Convert.ToHexString((byte[])raw)],
            _ => throw new NotSupportedException($"{p.Id} has a value type the app cannot save safely ({kind}), so it must not change it")
        };
        return new(p.Id, p.Path, p.Name, true, kind.ToString(), data, p.Path);
    }

    /// <summary>Makes the registry look like <paramref name="v"/>: sets the value, or deletes it again.</summary>
    public static void Write(Saved v)
    {
        var (hive, sub) = Split(v.Path);
        if (v.Exists)
        {
            using var key = hive.CreateSubKey(sub, writable: true); var kind = Enum.Parse<RegistryValueKind>(v.Kind!);
            object raw = kind switch
            {
                RegistryValueKind.DWord => unchecked((int)uint.Parse(v.Data![0], CultureInfo.InvariantCulture)),
                RegistryValueKind.QWord => unchecked((long)ulong.Parse(v.Data![0], CultureInfo.InvariantCulture)),
                RegistryValueKind.MultiString => v.Data!,
                RegistryValueKind.Binary => Convert.FromHexString(v.Data![0]),
                _ => v.Data![0]
            };
            key.SetValue(v.Name, raw, kind); return;
        }
        using (var key = hive.OpenSubKey(sub, writable: true)) key?.DeleteValue(v.Name, throwOnMissingValue: false);

        // Remove the keys we created for it, from the inside out, but only while they are completely empty.
        string at = v.Path;
        while (at.Length > v.KeyBase.Length && at != v.KeyBase)
        {
            var (_, part) = Split(at);
            using (var key = hive.OpenSubKey(part)) if (key != null && (key.ValueCount > 0 || key.SubKeyCount > 0)) break;
            hive.DeleteSubKey(part, throwOnMissingSubKey: false); at = at[..at.LastIndexOf('\\')];
        }
    }
}

/// <summary>One step of the plan: what is there now and what it would become.</summary>
public sealed record Change(Saved Now, Saved Wanted);

/// <summary>What happened: the changes that were made, and the settings Windows did not let us change.</summary>
public sealed record Outcome(List<Change> Done, List<string> Refused);

/// <summary>
/// Brings Windows to the state a look wants, and back. A look says everything it wants; whatever the app has touched before and the
/// look does not mention goes back to its original value. "My Windows" wants nothing, so everything goes back.
/// The order is always the same: 1. the original values go to disk, 2. only then the first value is changed. Whatever happens
/// after that (crash, power cut), the file on disk is enough to put everything back, also without this app (restore.ps1).
/// </summary>
public sealed class SettingsEngine(string folder)
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public string OriginalsFile => Path.Combine(folder, "my-windows.json");
    /// <summary>For tests only: called just before every single write.</summary>
    public Action<int>? BeforeWrite;

    static Saved Read(Place p) => p.Path.StartsWith(Live.Root, StringComparison.Ordinal) ? Live.Read(p) : Reg.Read(p);
    /// <summary>Null when Windows does not tell the value. What cannot be read cannot be saved, so it is never changed either.</summary>
    static Saved? TryRead(Place p) { try { return Read(p); } catch (Exception e) when (Refusal(e)) { if (Unread.Add(p.Id)) Log.Error($"Setting {p.Id} cannot be read ({p.Path}, {p.Name})", e); return null; } }
    static readonly HashSet<string> Unread = [];
    static string Cut(string text) => text.Length > 160 ? text[..150] + $"... ({text.Length} characters)" : text;
    static bool Refusal(Exception e) => e is UnauthorizedAccessException or System.Security.SecurityException or IOException or System.Runtime.InteropServices.COMException or NotSupportedException or FormatException;
    static void Write(Saved v) { if (v.Path.StartsWith(Live.Root, StringComparison.Ordinal)) Live.Write(v); else Reg.Write(v); }

    public List<Saved> Originals => File.Exists(OriginalsFile) ? JsonSerializer.Deserialize<List<Saved>>(File.ReadAllBytes(OriginalsFile), Json) ?? [] : [];

    /// <summary>The dry run: what would change. Reads only.</summary>
    public List<Change> Plan(IReadOnlyList<Saved> wanted)
    {
        var by = wanted.ToDictionary(w => w.Id); var targets = new List<Saved>(wanted);
        foreach (var o in Originals) if (!by.ContainsKey(o.Id) && !(Catalogue.Of(o.Id)?.Follows is { } leader && by.ContainsKey(leader))) targets.Add(o);
        return targets.OrderBy(t => Catalogue.Order(t.Id)).Select(t => (Now: TryRead(t.Place), Target: t)).Where(x => x.Now != null && !Live.Same(x.Now, x.Target)).Select(x => new Change(x.Now!, x.Target)).ToList();
    }

    public Outcome Reach(IReadOnlyList<Saved> wanted)
    {
        var done = new List<Change>(); var refused = wanted.Where(w => TryRead(w.Place) == null).Select(w => w.Id).ToList(); if (refused.Count > 0) wanted = [.. wanted.Where(w => !refused.Contains(w.Id))]; KeepOriginals(wanted); int n = 0; Log.Write($"Settings: {wanted.Count} wanted, {Originals.Count} originals known{(refused.Count > 0 ? ", cannot be read: " + string.Join(", ", refused) : "")}");
        // Windows changes some values itself when another one changes (one accent color, twelve values). So look again until nothing is left to do.
        for (int round = 0; round < 3; round++)
        {
            var plan = Plan(wanted).Where(c => !refused.Contains(c.Wanted.Id)).ToList(); if (plan.Count == 0) break;
            foreach (var c in plan)
            {
                BeforeWrite?.Invoke(n++);
                long start = System.Diagnostics.Stopwatch.GetTimestamp();
                try { Write(c.Wanted); if (!done.Any(d => d.Wanted.Id == c.Wanted.Id)) done.Add(c); Log.Write($"Setting {c.Wanted.Id}: {Cut(c.Now.Text)} -> {Cut(c.Wanted.Text)}, round {round + 1}, {System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds:0.0} ms ({c.Wanted.Path}, {c.Wanted.Name})"); }
                catch (Exception e) when (Refusal(e)) { refused.Add(c.Wanted.Id); Log.Error($"Setting {c.Wanted.Id}: Windows refused {Cut(c.Now.Text)} -> {Cut(c.Wanted.Text)} ({c.Wanted.Path}, {c.Wanted.Name})", e); }   // one refused value must not stop the others, but the app has to say it
            }
            if (plan.Any(c => c.Wanted.Path.StartsWith(Live.Root, StringComparison.Ordinal))) Live.Os.Settle();
        }
        foreach (var o in Originals) if (!refused.Contains(o.Id) && TryRead(o.Place) == null) refused.Add(o.Id);                    // nobody knows whether it is back: then it is not, and its original stays in the file
        foreach (var c in Plan(wanted)) if (!refused.Contains(c.Wanted.Id)) { refused.Add(c.Wanted.Id); Log.Warn($"Setting {c.Wanted.Id}: was written, but Windows still says {Cut(c.Now.Text)} instead of {Cut(c.Wanted.Text)}"); }
        Log.Write($"Settings: {done.Count} changed, {refused.Count} refused{(refused.Count > 0 ? ": " + string.Join(", ", refused) : "")}"); if (done.Count > 0) using (Log.Time("Windows was told about the changes")) Live.Os.Announce(done.Any(d => Catalogue.Of(d.Wanted.Id)?.Group == "Colors"), done.Any(d => d.Wanted.Path.EndsWith(@"Explorer\Advanced", StringComparison.Ordinal)));
        if (wanted.Count == 0 && refused.Count == 0) Forget();
        return new(done, refused);
    }

    /// <summary>"Put everything back": every setting the app ever touched returns to its very first value.</summary>
    public Outcome PutEverythingBack() => Reach([]);

    /// <summary>Adds originals we do not have yet. An original that is already saved is never replaced.</summary>
    void KeepOriginals(IReadOnlyList<Saved> wanted)
    {
        var have = Originals; var known = have.Select(v => v.Id).ToHashSet(); var ids = wanted.Select(w => w.Id).ToHashSet();
        var places = wanted.Select(w => w.Place).Concat(Catalogue.All.Where(e => e.Follows is { } f && ids.Contains(f)).Select(e => new Place(e.Id, e.Path, e.Name)));
        var fresh = places.Where(p => known.Add(p.Id)).Select(TryRead).OfType<Saved>().Select(v => Live.Keep(v, folder)).ToList();
        if (fresh.Count == 0) return; foreach (var v in fresh) Log.Write($"Original kept: {v.Id} = {Cut(v.Text)}"); have.AddRange(fresh); Files.Write(OriginalsFile, JsonSerializer.SerializeToUtf8Bytes(have, Json));
    }

    /// <summary>Everything is back and checked. The next look starts with the Windows of that day, not with the one from months ago. The old file is kept as a spare.</summary>
    void Forget() { Log.Write("Everything has its original value again"); if (File.Exists(OriginalsFile)) File.Move(OriginalsFile, Path.Combine(folder, "my-windows.last.json"), true); }
}

public static class Files
{
    /// <summary>Writes a new file completely, forces it to the disk, then swaps it in. A half-written file can never replace a good one.</summary>
    public static void Write(string file, byte[] content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!); string fresh = file + ".new";
        using (var f = new FileStream(fresh, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough)) { f.Write(content); f.Flush(flushToDisk: true); }
        File.Move(fresh, file, overwrite: true);
    }
}
