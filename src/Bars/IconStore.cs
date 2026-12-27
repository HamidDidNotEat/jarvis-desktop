using System.Diagnostics;

namespace JarvisDesktop.Bars;

/// <summary>
/// The icons of the dock. Asking Windows for one loads about 60 MB of Windows' own parts into the program that asks, and they stay there.
/// So a second, very short run of our program asks, writes the pixels into small files and ends. We only read these files.
/// </summary>
sealed class IconStore(string folder, Func<string, Process?> startHelper, Action changed) : IDisposable
{
    readonly Dictionary<(string, int), Picture?> _icons = []; readonly HashSet<(string, int)> _asked = []; readonly Dictionary<int, HashSet<string>> _wanted = []; bool _busy, _gone;

    internal static string FileOf(string folder, string target, int size) { ulong h = 14695981039346656037; foreach (char c in target.ToLowerInvariant()) h = (h ^ c) * 1099511628211; return Path.Combine(folder, $"{h:x16}-{size}.icon"); }

    /// <summary>The icon, or null as long as it is not there yet. Then "changed" comes a moment later.</summary>
    public Picture? Get(string target, int size)
    {
        if (target.Length == 0) return null; if (_icons.TryGetValue((target, size), out var known)) return known;
        string file = FileOf(folder, target, size); bool old = false;
        try { if (File.Exists(file)) { var b = File.ReadAllBytes(file); old = File.GetLastWriteTimeUtc(file) < DateTime.UtcNow.AddDays(-14); int w = BitConverter.ToInt32(b, 0), h = BitConverter.ToInt32(b, 4); if (w is > 0 and < 1024 && h is > 0 and < 1024 && b.Length == 8 + w * h * 4) _icons[(target, size)] = new(b.AsSpan(8), w, h); } }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException) { Log.Quiet(e); }
        _icons.TryGetValue((target, size), out var icon); if ((icon == null || old) && _asked.Add((target, size))) { if (!_wanted.TryGetValue(size, out var set)) _wanted[size] = set = []; set.Add(target); }
        return icon;
    }

    /// <summary>Starts the helper when something is missing. Only one runs at a time, and nobody waits for it: the first start of a program can take seconds, because the virus protection looks at it.</summary>
    public void Fetch()
    {
        if (_busy || _gone || _wanted.Count == 0) return; var (size, targets) = _wanted.First(); _wanted.Remove(size); _busy = true;
        ThreadPool.UnsafeQueueUserWorkItem(_ =>
        {
            try
            {
                Directory.CreateDirectory(folder); File.WriteAllLines(Path.Combine(folder, "wanted.txt"), targets); using var h = startHelper($"--icons \"{folder}\" {size}");
                if (h != null && !h.WaitForExit(15000)) h.Kill();
            }
            catch (Exception e) { Log.Error("Icons", e); }
            Bars.OnMain(() => { _busy = false; if (_gone) return; foreach (string t in targets) if (_icons.Remove((t, size), out var old)) old?.Dispose(); changed(); Fetch(); });
        }, null);
    }

    /// <summary>The helper itself: reads the list, asks Windows, writes the files. Runs in its own process.</summary>
    public static int Run(string folder, int size)
    {
        return Write(folder, size, File.ReadLines(Path.Combine(folder, "wanted.txt"))) > 0 ? 0 : 1;
    }
    internal static int Write(string folder, int size, IEnumerable<string> targets)
    {
        int good = 0; Directory.CreateDirectory(folder); foreach (string target in targets) if (Apps.IconPixels(target, size, out int w, out int h) is { } pixels)
            {
                string file = FileOf(folder, target, size); using (var f = new BinaryWriter(File.Create(file + ".new"))) { f.Write(w); f.Write(h); f.Write(pixels); } File.Move(file + ".new", file, true); good++;
            }
        return good;
    }
    public void Clear() { foreach (var p in _icons.Values) p?.Dispose(); _icons.Clear(); _asked.Clear(); }
    public void Dispose() { _gone = true; Clear(); }
}
