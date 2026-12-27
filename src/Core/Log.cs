using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace JarvisDesktop;

/// <summary>
/// The diary of the app: one file for all its processes, one line for everything that happens, with the time in milliseconds. It is there to find out
/// afterwards what went wrong and why. "!" = not as it should be, "X" = an error. It never holds window titles or what the user types, and it stays on this PC.
/// </summary>
public static class Log
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string name, uint access, uint share, nint security, uint how, uint flags, nint template);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool WriteFile(SafeFileHandle file, byte[] data, int length, out int written, nint overlapped);
    const long Full = 4_000_000; const int PerSecond = 300; static SafeFileHandle? _file; static string _name = "", _role = ""; static int _lines, _left; static long _second; static readonly ConcurrentDictionary<string, int> Often = new(); static readonly Lock Gate = new();

    /// <summary>The file with the lines, and the one before it. Together they never need more than about 8 MB.</summary>
    public static string Name => _name; public static string OldName => _name.Replace(".txt", ".old.txt");
    /// <param name="role">Which of our processes this is: background, window, or the name of a short run.</param>
    public static void Start(string folder, string role)
    {
        try { Directory.CreateDirectory(folder); (_name, _role) = (Path.Combine(folder, "log.txt"), role); Open(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _file = null; }
    }
    /// <summary>Only the right to append: then Windows puts every line at the end, also when several processes write at the same moment.</summary>
    static void Open()
    {
        if (_role == "background" && System.IO.File.Exists(_name) && new FileInfo(_name).Length > Full) { _file?.Dispose(); System.IO.File.Move(_name, OldName, true); }
        var file = CreateFileW(_name, 4, 7, 0, 4, 0x80, 0); if (file.IsInvalid) { file.Dispose(); return; } _file?.Dispose(); _file = file;
    }

    /// <summary>Something happened.</summary>
    public static void Write(string text) => Line(' ', text);
    /// <summary>Not as it should be, but the app goes on.</summary>
    public static void Warn(string text) => Line('!', text);
    /// <summary>An error, with everything Windows and .NET say about it.</summary>
    public static void Error(string text, Exception? e = null) => Line('X', e == null ? text : text + ": " + Explain(e));
    /// <summary>Something failed that the app can do without. It is noted with its place in the code, but the same place only the first three times.</summary>
    public static void Quiet(Exception e, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0, [CallerMemberName] string member = "")
    {
        if (_file == null) return; string at = $"{Path.GetFileName(file)}:{line} {member}"; int n = Often.AddOrUpdate(at, 1, (_, was) => was + 1); if (n <= 3 || n % 100 == 0) Warn($"{at}: {e.GetType().Name} 0x{e.HResult:x8} {One(e.Message)}{(n >= 3 ? $" (time {n}, not every one is noted)" : "")}");
    }
    /// <summary>For a function of Windows that says yes or no: a no is noted with the reason Windows gives. The answer is handed on.</summary>
    public static bool Ok(bool yes, string what) { if (yes) return true; int code = Marshal.GetLastPInvokeError(); Warn($"{what}: Windows says no, error {code} {One(new Win32Exception(code).Message)}"); return false; }
    /// <summary>The same for a function that answers with an HRESULT.</summary>
    public static int Hr(int result, string what) { if (result < 0) Warn($"{what}: 0x{result:x8} {One(Marshal.GetExceptionForHR(result)?.Message ?? "")}"); return result; }
    /// <summary>How long something takes: using (Log.Time("...")) { }. Shorter than "least" milliseconds is not noted.</summary>
    public static Timing Time(string what, int least = 0) => new(what, least, Stopwatch.GetTimestamp());
    public readonly struct Timing(string what, int least, long start) : IDisposable { public void Dispose() { double ms = Stopwatch.GetElapsedTime(start).TotalMilliseconds; if (ms >= least) Write($"{what}, {ms:0.0} ms"); } }

    public static string One(string text) => text.ReplaceLineEndings(" ").Trim();
    /// <summary>The whole story of an error: kind, code, words, the places in the code, and what was behind it.</summary>
    public static string Explain(Exception e) { var s = new StringBuilder(); for (Exception? x = e; x != null; x = x.InnerException) { if (x != e) s.Append("\n    because of "); s.Append($"{x.GetType().Name} 0x{x.HResult:x8} {One(x.Message)}"); foreach (string l in (x.StackTrace ?? "").Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Take(14)) s.Append("\n    ").Append(l); } return s.ToString(); }

    static void Line(char mark, string text)
    {
        if (_file == null) return; var now = DateTime.Now;
        lock (Gate)
        {
            long second = now.Ticks / TimeSpan.TicksPerSecond; if (second != _second) { int left = _left; (_second, _lines, _left) = (second, 0, 0); if (left > 0) Put($"{now:yyyy-MM-dd HH:mm:ss.fff} {_role,-10} ! {left} lines were left out, too many in one second\r\n"); }
            if (++_lines > PerSecond && mark != 'X') { _left++; return; } if (text.Length > 6000) text = text[..6000] + " ..."; Put($"{now:yyyy-MM-dd HH:mm:ss.fff} {_role,-10} {mark} {text.ReplaceLineEndings("\r\n")}\r\n");
        }
    }
    static int _written;
    static void Put(string line)
    {
        var b = Encoding.UTF8.GetBytes(line); if (_file is not { } file) return; if (!WriteFile(file, b, b.Length, out _, 0) || _role == "background" && ++_written % 500 == 0) try { Open(); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }     // the file has become too long, or it is gone
    }
}
