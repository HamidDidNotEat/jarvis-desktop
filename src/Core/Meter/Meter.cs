using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace JarvisDesktop.Metering;

/// <summary>What one part costs. Memory in MB (private), CPU in % of the whole processor, Card in % of the graphics card's time.</summary>
public sealed record PartCost(int Programs, double Memory, double Cpu, double? Card);

/// <summary>The graphics card as a whole. A card at rest runs slowly, so only the share of its full speed is honest.</summary>
public sealed record CardCost(double Shown, double Clock, double MaxClock, double OfFullSpeed, double Watts);

public sealed record MeterResult(double Seconds, Dictionary<string, PartCost> Parts, CardCost? Card, double MemoryInUseGB);

/// <summary>
/// Measures the customization: Begin, wait, Finish. In between only one short reading of the graphics card per second.
/// Same method and numbers as app-data\measure-impact.ps1, but it takes milliseconds instead of seconds of work.
/// It runs in the window process, so that its memory is gone when the window is closed.
/// </summary>
public sealed class Meter(int backgroundPid) : IDisposable
{
    static readonly (string Part, Regex Name)[] Groups =
    [
        ("seelen", new("^(seelen-ui|slu|slu-service)$", RegexOptions.IgnoreCase)),
        ("wallpaper", new("^(wallpaper32|wallpaper64|webwallpaper.*|wallpaperservice.*)$", RegexOptions.IgnoreCase)),
        ("windows", new("^dwm$", RegexOptions.IgnoreCase))
    ];
    sealed record Program(int Pid, int Parent, long Born, long Time, long Memory, string Name);
    sealed record Moment(long Ticks, List<Program> Programs, Dictionary<int, double> Card);

    readonly GpuCounters _gpu = new();
    readonly NvidiaCard? _card = NvidiaCard.TryOpen();
    readonly List<(double Shown, double Clock, double Max, double Watts)> _samples = [];
    Moment? _begin;

    public void Begin() { _samples.Clear(); _begin = Now(); SampleCard(); }
    public void SampleCard() { if (_card != null) _samples.Add(_card.Read()); }

    public MeterResult Finish()
    {
        var a = _begin ?? throw new InvalidOperationException("Begin was not called"); var b = Now(); SampleCard(); _begin = null;
        double seconds = (double)(b.Ticks - a.Ticks) / Stopwatch.Frequency, busy = seconds * 1e7 * Environment.ProcessorCount;
        var before = a.Programs.ToDictionary(p => p.Pid); var now = b.Programs.ToDictionary(p => p.Pid);
        var parts = new Dictionary<string, PartCost>();
        foreach (var group in b.Programs.GroupBy(p => PartOf(p, now)))
        {
            if (group.Key == null) continue;
            var list = group.ToList();
            double cpu = list.Sum(p => before.TryGetValue(p.Pid, out var old) && old.Born == p.Born ? Math.Max(0, p.Time - old.Time) : 0) * 100 / busy;
            bool any = list.Any(p => b.Card.ContainsKey(p.Pid));
            parts[group.Key] = new(list.Count, Math.Round(list.Sum(p => p.Memory) / 1048576d, 1), Math.Round(cpu, 2), any ? Math.Round(list.Sum(p => b.Card.GetValueOrDefault(p.Pid)), 2) : null);
        }
        CardCost? card = _samples.Count == 0 ? null : new(Math.Round(_samples.Average(s => s.Shown), 1), Math.Round(_samples.Average(s => s.Clock)), _samples[^1].Max,
            Math.Round(_samples.Average(s => s.Max > 0 ? s.Shown * s.Clock / s.Max : 0), 1), Math.Round(_samples.Average(s => s.Watts), 1));
        var m = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() }; GlobalMemoryStatusEx(ref m);
        return new(Math.Round(seconds, 1), parts, card, Math.Round((m.Total - m.Free) / 1073741824d, 2));
    }

    /// <summary>"app" = the background part, "window" = this process and its WebView2 helpers, otherwise one of the groups. Helpers belong to the program that started them.</summary>
    string? PartOf(Program p, Dictionary<int, Program> all)
    {
        if (p.Pid == backgroundPid) return "app";
        if (p.Pid == Environment.ProcessId) return "window";
        for (int i = 0; i < 6; i++)
        {
            foreach (var (part, name) in Groups) if (name.IsMatch(p.Name)) return part;
            if (!p.Name.Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase) || !all.TryGetValue(p.Parent, out var parent) || parent.Born > p.Born) return null;
            if (parent.Pid == Environment.ProcessId) return "window";
            p = parent;
        }
        return null;
    }

    Moment Now() => new(Stopwatch.GetTimestamp(), Programs(), _gpu.Read());

    /// <summary>All programs in one call. The numbers are byte positions inside Windows' SYSTEM_PROCESS_INFORMATION (64-bit).</summary>
    static List<Program> Programs()
    {
        for (int size = 1 << 20; ; size *= 2)
        {
            var buffer = Marshal.AllocHGlobal(size);
            try
            {
                int status = NtQuerySystemInformation(5, buffer, size, out _);
                if (status == unchecked((int)0xC0000004)) continue;
                if (status < 0) throw new InvalidOperationException($"Windows did not give the list of programs ({status:X8})");
                var list = new List<Program>();
                for (var at = buffer; ; )
                {
                    int next = Marshal.ReadInt32(at), pid = (int)Marshal.ReadInt64(at, 80), length = Marshal.ReadInt16(at, 56); var name = Marshal.ReadIntPtr(at, 64);
                    if (pid != 0) list.Add(new(pid, (int)Marshal.ReadInt64(at, 88), Marshal.ReadInt64(at, 32), Marshal.ReadInt64(at, 40) + Marshal.ReadInt64(at, 48), Marshal.ReadInt64(at, 8),
                        length > 0 && name != 0 ? Path.GetFileNameWithoutExtension(Marshal.PtrToStringUni(name, length / 2)) : ""));
                    if (next == 0) return list; at += next;
                }
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
    }

    public void Dispose() { _gpu.Dispose(); _card?.Dispose(); }

    [StructLayout(LayoutKind.Sequential)] struct MemoryStatus { public uint Length, Load; public ulong Total, Free, TotalPage, FreePage, TotalVirtual, FreeVirtual, Extended; }
    [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int what, nint buffer, int length, out int needed);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus m);
}

/// <summary>Graphics card time per program, from Windows' own counters. The English name works on a French Windows too.</summary>
sealed class GpuCounters : IDisposable
{
    static readonly Regex Pid = new("pid_(\\d+)_");
    readonly nint _query, _counter; readonly bool _works;
    public GpuCounters() { _works = PdhOpenQueryW(0, 0, out _query) == 0 && PdhAddEnglishCounterW(_query, "\\GPU Engine(*)\\Utilization Percentage", 0, out _counter) == 0; if (_works) PdhCollectQueryData(_query); }

    /// <summary>The average since the last call, per program.</summary>
    public Dictionary<int, double> Read()
    {
        var result = new Dictionary<int, double>(); uint bytes = 0, count = 0;
        if (!_works || PdhCollectQueryData(_query) != 0 || PdhGetFormattedCounterArrayW(_counter, 0x8200, ref bytes, ref count, 0) != 0x800007D2) return result;
        var buffer = Marshal.AllocHGlobal((int)bytes);
        try
        {
            if (PdhGetFormattedCounterArrayW(_counter, 0x8200, ref bytes, ref count, buffer) != 0) return result;
            for (int i = 0; i < count; i++)
            {
                var item = buffer + i * 24;   // name pointer @0, status @8, value @16
                if (Marshal.ReadInt32(item, 8) is not (0 or 1)) continue;
                var m = Pid.Match(Marshal.PtrToStringUni(Marshal.ReadIntPtr(item)) ?? ""); if (!m.Success) continue;
                int pid = int.Parse(m.Groups[1].ValueSpan, CultureInfo.InvariantCulture); result[pid] = result.GetValueOrDefault(pid) + BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, 16));
            }
            return result;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }
    public void Dispose() { if (_query != 0) PdhCloseQuery(_query); }

    [DllImport("pdh.dll")] static extern uint PdhOpenQueryW(nint source, nint user, out nint query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(nint query, string path, nint user, out nint counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(nint query);
    [DllImport("pdh.dll")] static extern uint PdhGetFormattedCounterArrayW(nint counter, uint format, ref uint bytes, ref uint count, nint items);
    [DllImport("pdh.dll")] static extern uint PdhCloseQuery(nint query);
}

/// <summary>The whole NVIDIA card, from the library that comes with its driver. Without an NVIDIA card there is none.</summary>
sealed unsafe class NvidiaCard : IDisposable
{
    readonly nint _lib, _device;
    readonly delegate* unmanaged[Cdecl]<nint, uint*, int> _use, _power; readonly delegate* unmanaged[Cdecl]<nint, uint, uint*, int> _clock, _max; readonly delegate* unmanaged[Cdecl]<int> _end;
    NvidiaCard(nint lib)
    {
        _lib = lib; nint F(string n) => NativeLibrary.GetExport(lib, n);
        _use = (delegate* unmanaged[Cdecl]<nint, uint*, int>)F("nvmlDeviceGetUtilizationRates"); _power = (delegate* unmanaged[Cdecl]<nint, uint*, int>)F("nvmlDeviceGetPowerUsage");
        _clock = (delegate* unmanaged[Cdecl]<nint, uint, uint*, int>)F("nvmlDeviceGetClockInfo"); _max = (delegate* unmanaged[Cdecl]<nint, uint, uint*, int>)F("nvmlDeviceGetMaxClockInfo"); _end = (delegate* unmanaged[Cdecl]<int>)F("nvmlShutdown");
        nint device; if (((delegate* unmanaged[Cdecl]<int>)F("nvmlInit_v2"))() != 0 || ((delegate* unmanaged[Cdecl]<uint, nint*, int>)F("nvmlDeviceGetHandleByIndex_v2"))(0, &device) != 0) throw new InvalidOperationException("no card");
        _device = device;
    }
    public static NvidiaCard? TryOpen()
    {
        if (!NativeLibrary.TryLoad(Path.Combine(Environment.SystemDirectory, "nvml.dll"), out var lib)) return null;
        try { return new(lib); } catch (Exception e) when (e is InvalidOperationException or EntryPointNotFoundException) { NativeLibrary.Free(lib); return null; }
    }
    public (double, double, double, double) Read()
    {
        uint* use = stackalloc uint[2]; uint clock = 0, max = 0, milliwatts = 0;
        _use(_device, use); _clock(_device, 0, &clock); _max(_device, 0, &max); _power(_device, &milliwatts);
        return (use[0], clock, max, milliwatts / 1000d);
    }
    public void Dispose() { _end(); NativeLibrary.Free(_lib); }
}
