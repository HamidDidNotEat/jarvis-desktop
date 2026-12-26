using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace JarvisDesktop.Settings;

/// <summary>Where a setting lives in the registry, for example HKCU\Control Panel\Desktop + MenuShowDelay.</summary>
public sealed record Place(string Id, string Path, string Name);

/// <summary>
/// One registry value exactly as it was found: whether it existed, its type and its data.
/// KeyBase is the deepest key that already existed, so that undo can also remove the keys we had to create.
/// </summary>
public sealed record Saved(string Id, string Path, string Name, bool Exists, string? Kind, string[]? Data, string KeyBase)
{
    public bool SameAs(Saved other) => Exists == other.Exists && Kind == other.Kind && (Data ?? []).SequenceEqual(other.Data ?? []);
    public string Text => !Exists ? "(not set)" : Data is { Length: 1 } ? $"{Data[0]}" : $"[{string.Join(", ", Data ?? [])}]";
}

/// <summary>Reads and writes single registry values without losing their type.</summary>
public static class Reg
{
    /// <summary>The two places the app may touch. Tests replace both with a private file, so they can never reach the real settings.</summary>
    public static RegistryKey User = Registry.CurrentUser, Machine = Registry.LocalMachine;

    static (RegistryKey Hive, string Sub) Split(string path)
    {
        int cut = path.IndexOf('\\');
        return (path[..cut] switch
        {
            "HKCU" => User,
            "HKLM" => Machine,
            var other => throw new NotSupportedException($"The app never touches {other}")
        }, path[(cut + 1)..]);
    }

    public static Saved Read(Place p)
    {
        var (hive, sub) = Split(p.Path);
        using var key = hive.OpenSubKey(sub);
        string hiveName = p.Path[..4];
        if (key == null)
        {
            string up = sub;
            while (up.Contains('\\'))
            {
                up = up[..up.LastIndexOf('\\')];
                using var parent = hive.OpenSubKey(up);
                if (parent != null) return new(p.Id, p.Path, p.Name, false, null, null, hiveName + '\\' + up);
            }
            return new(p.Id, p.Path, p.Name, false, null, null, hiveName);
        }
        if (!key.GetValueNames().Contains(p.Name, StringComparer.OrdinalIgnoreCase)) return new(p.Id, p.Path, p.Name, false, null, null, p.Path);

        var kind = key.GetValueKind(p.Name);
        object raw = key.GetValue(p.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)!;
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
            using var key = hive.CreateSubKey(sub, writable: true);
            var kind = Enum.Parse<RegistryValueKind>(v.Kind!);
            object raw = kind switch
            {
                RegistryValueKind.DWord => unchecked((int)uint.Parse(v.Data![0], CultureInfo.InvariantCulture)),
                RegistryValueKind.QWord => unchecked((long)ulong.Parse(v.Data![0], CultureInfo.InvariantCulture)),
                RegistryValueKind.MultiString => v.Data!,
                RegistryValueKind.Binary => Convert.FromHexString(v.Data![0]),
                _ => v.Data![0]
            };
            key.SetValue(v.Name, raw, kind);
            return;
        }
        using (var key = hive.OpenSubKey(sub, writable: true)) key?.DeleteValue(v.Name, throwOnMissingValue: false);

        // Remove the keys we created for it, from the inside out, but only while they are completely empty.
        string at = v.Path;
        while (at.Length > v.KeyBase.Length && at != v.KeyBase)
        {
            var (_, part) = Split(at);
            using (var key = hive.OpenSubKey(part))
                if (key != null && (key.ValueCount > 0 || key.SubKeyCount > 0)) break;
            hive.DeleteSubKey(part, throwOnMissingSubKey: false);
            at = at[..at.LastIndexOf('\\')];
        }
    }
}

/// <summary>One step of the plan: what is there now and what it would become.</summary>
public sealed record Change(Saved Now, Saved Wanted);

/// <summary>One applied preset, with the values from just before it. Used for "undo the last change".</summary>
public sealed record Batch(string Title, string When, List<Saved> Before, List<Saved> After);

/// <summary>
/// Saves, applies and puts back settings. The order is always the same:
/// 1. the original values go to disk, 2. the plan goes to disk, 3. only then the first value is changed.
/// Whatever happens after that (crash, power cut), the files on disk are enough to put everything back.
/// </summary>
public sealed class SettingsEngine(string folder)
{
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public string OriginalsFile => Path.Combine(folder, "my-windows.json");
    public string HistoryFile => Path.Combine(folder, "history.json");

    /// <summary>For tests only: called just before every single write.</summary>
    public Action<int>? BeforeWrite;

    /// <summary>
    /// Settings Windows refused in the last run. Windows guards a few values against all programs (driver UCPD, for example
    /// the Widgets policy). One guarded value must not stop the others, but the app has to say it.
    /// </summary>
    public readonly List<string> Refused = [];

    public List<Saved> Originals => Load<Saved>(OriginalsFile);
    public List<Batch> History => Load<Batch>(HistoryFile);

    /// <summary>The dry run: what would change. Reads only.</summary>
    public static List<Change> Plan(IEnumerable<Saved> wanted) =>
        wanted.Select(w => new Change(Reg.Read(new(w.Id, w.Path, w.Name)), w)).Where(c => !c.Now.SameAs(c.Wanted)).ToList();

    public List<Change> Apply(string title, IEnumerable<Saved> wanted)
    {
        var plan = Plan(wanted);
        if (plan.Count == 0) return plan;
        KeepOriginals(plan.Select(c => c.Now));
        var history = History;
        history.Add(new Batch(title, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), plan.Select(c => c.Now).ToList(), plan.Select(c => c.Wanted).ToList()));
        Store(HistoryFile, history);
        WriteAll(plan.Select(c => c.Wanted));
        return plan;
    }

    /// <summary>Goes back to the values from just before the last preset.</summary>
    public int UndoLast()
    {
        var history = History;
        if (history.Count == 0) return 0;
        var back = history[^1].Before.AsEnumerable().Reverse().Where(v => !Reg.Read(new(v.Id, v.Path, v.Name)).SameAs(v)).ToList();
        WriteAll(back);
        history.RemoveAt(history.Count - 1);
        Store(HistoryFile, history);
        return back.Count;
    }

    /// <summary>"Put everything back": every setting the app ever touched returns to its very first value.</summary>
    public int PutEverythingBack()
    {
        var back = Originals.AsEnumerable().Reverse().Where(v => !Reg.Read(new(v.Id, v.Path, v.Name)).SameAs(v)).ToList();
        WriteAll(back);
        if (File.Exists(HistoryFile)) Store(HistoryFile, new List<Batch>());
        return back.Count;
    }

    /// <summary>Settings that someone else changed after us (Windows Settings, another tool). The app must ask before replacing them.</summary>
    public List<Saved> ChangedByOthers()
    {
        var ours = new Dictionary<string, Saved>();
        foreach (var b in History) foreach (var v in b.After) ours[v.Id] = v;
        return ours.Values.Select(v => (Ours: v, Now: Reg.Read(new(v.Id, v.Path, v.Name)))).Where(x => !x.Now.SameAs(x.Ours)).Select(x => x.Now).ToList();
    }

    /// <summary>Adds originals we do not have yet. An original that is already saved is never replaced.</summary>
    void KeepOriginals(IEnumerable<Saved> now)
    {
        var have = Originals;
        var known = have.Select(v => v.Id).ToHashSet();
        var fresh = now.Where(v => !known.Contains(v.Id)).ToList();
        if (fresh.Count == 0) return;
        have.AddRange(fresh);
        Store(OriginalsFile, have);
    }

    void WriteAll(IEnumerable<Saved> values)
    {
        int n = 0;
        Refused.Clear();
        foreach (var v in values)
        {
            BeforeWrite?.Invoke(n++);
            try { Reg.Write(v); }
            catch (Exception e) when (e is UnauthorizedAccessException or System.Security.SecurityException) { Refused.Add(v.Id); continue; }
            if (!Reg.Read(new(v.Id, v.Path, v.Name)).SameAs(v)) throw new IOException($"{v.Id} did not keep the new value");
        }
    }

    static List<T> Load<T>(string file) => File.Exists(file) ? JsonSerializer.Deserialize<List<T>>(File.ReadAllBytes(file), Json) ?? [] : [];

    /// <summary>Writes a new file completely, forces it to the disk, then swaps it in. A half-written file can never replace a good one.</summary>
    void Store<T>(string file, List<T> content)
    {
        Directory.CreateDirectory(folder);
        string fresh = file + ".new";
        using (var f = new FileStream(fresh, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
        {
            f.Write(JsonSerializer.SerializeToUtf8Bytes(content, Json));
            f.Flush(flushToDisk: true);
        }
        File.Move(fresh, file, overwrite: true);
    }
}
