using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

internal static class Program
{
    private const int ProcessInfo = 5;
    private static readonly (string Name, Regex Pattern)[] Groups =
    [
        ("Seelen UI", new("^(seelen-ui|slu|slu-service)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        ("Our app", new("^(jarvis.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        ("Wallpaper Engine", new("^(wallpaper32|wallpaper64|webwallpaper.*|wallpaperservice.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        ("Windows drawing (dwm)", new("^dwm$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)),
        ("Explorer", new("^explorer$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
    ];

    private sealed record Proc(int Pid, int Parent, long Create, long User, long Kernel, long PrivateBytes, string Name);
    private sealed record PartRow(string Part, int Programs, double MemoryMB, double CpuPercent, double? GpuPercent);
    private sealed record CardNow(double percentShown, double clockMHz, double watts);
    private sealed record Card(double percentShown, double clockMHz, double maxClockMHz, double watts, double percentOfFullSpeed, CardNow last);
    private sealed record Self(double memoryMB, double cpuMilliseconds, double snapshotMs);
    private sealed record Result(string label, string when, int seconds, double memoryInUseGB, int programs, List<PartRow> parts,
        double totalCpuPercent, Self self, Card? card);
    private sealed record Snapshot(List<Proc> Processes, Dictionary<int, double> Gpu, long Tick, long TotalCpu, long IdleCpu, double Ms);

    public static int Main(string[] args)
    {
        try
        {
            var opt = Parse(args);
            using var pdh = new PdhQuery();
            var nv = Nvml.TryCreate();
            var selfStart = Process.GetCurrentProcess();
            var selfCpuStart = selfStart.TotalProcessorTime.TotalMilliseconds;
            var s1 = Take(pdh);
            var cardSamples = new List<(double p, double c, double m, double w)>();
            var watch = Stopwatch.StartNew();
            var next = Stopwatch.GetTimestamp();
            while (watch.Elapsed < TimeSpan.FromSeconds(opt.Seconds))
            {
                if (nv is not null && Stopwatch.GetTimestamp() >= next)
                {
                    cardSamples.Add(nv.Read());
                    next += Stopwatch.Frequency;
                }
                double left = opt.Seconds * 1000 - watch.Elapsed.TotalMilliseconds, untilSample = (next - Stopwatch.GetTimestamp()) * 1000d / Stopwatch.Frequency;
                Thread.Sleep((int)Math.Clamp(nv is null ? left : Math.Min(left, untilSample), 1, 1000));
            }
            var s2 = Take(pdh);
            if (nv is not null) cardSamples.Add(nv.Read());
            nv?.Dispose();

            var elapsed100 = Math.Max(1, (s2.Tick - s1.Tick) * 10_000_000L / Stopwatch.Frequency);
            var before = s1.Processes.ToDictionary(p => p.Pid);
            var cpuCount = Environment.ProcessorCount;
            var rows = new List<(string group, double mb, double cpu, double? gpu)>();
            var current = s2.Processes.ToDictionary(p => p.Pid);
            foreach (var p in s2.Processes)
            {
                var group = FindGroup(p, current);
                if (group is null) continue;
                double cpu = 0;
                if (before.TryGetValue(p.Pid, out var old) && old.Create == p.Create)
                {
                    var delta = (p.User + p.Kernel) - (old.User + old.Kernel);
                    if (delta > 0) cpu = 100d * delta / elapsed100 / cpuCount;
                }
                rows.Add((group, p.PrivateBytes / 1048576d, cpu, s2.Gpu.TryGetValue(p.Pid, out var gpu) ? gpu : null));
            }
            var parts = Groups.Select(g =>
            {
                var selected = rows.Where(r => r.group == g.Name).ToArray();
                return selected.Length == 0 ? null : new PartRow(g.Name, selected.Length,
                    Math.Round(selected.Sum(x => x.mb), 1), Math.Round(selected.Sum(x => x.cpu), 2),
                    selected.Any(x => x.gpu.HasValue) ? Math.Round(selected.Sum(x => x.gpu ?? 0), 2) : null);
            }).Where(p => p is not null).Cast<PartRow>().ToList();
            var mem = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
            if (!GlobalMemoryStatusEx(ref mem)) throw new InvalidOperationException("Could not read memory status.");
            GetSystemTimes(out var idle2, out var kernel2, out var user2);
            var pcpu = 100d * ((kernel2 - idle2 + user2) - (s1.TotalCpu - s1.IdleCpu)) /
                Math.Max(1, ((s2.Tick - s1.Tick) * 10_000_000L / Stopwatch.Frequency)) / cpuCount;
            Card? card = null;
            if (cardSamples.Count > 0)
            {
                var last = cardSamples[^1];
                card = new Card(Math.Round(cardSamples.Average(x => x.p), 1), Math.Round(cardSamples.Average(x => x.c)), last.m, Math.Round(cardSamples.Average(x => x.w), 1),
                    Math.Round(cardSamples.Average(x => x.m > 0 ? x.p * x.c / x.m : 0), 1), new CardNow(last.p, last.c, Math.Round(last.w, 1)));
            }
            var me = Process.GetCurrentProcess();
            var own = s2.Processes.FirstOrDefault(p => p.Pid == Environment.ProcessId);
            var self = new Self(Math.Round((own?.PrivateBytes ?? 0) / 1048576d, 1), Math.Round(me.TotalProcessorTime.TotalMilliseconds - selfCpuStart, 1), Math.Round((s1.Ms + s2.Ms) / 2, 1));
            var result = new Result(opt.Label, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture), opt.Seconds,
                Math.Round((mem.TotalPhysical - mem.AvailablePhysical) / 1073741824d, 2), s2.Processes.Count, parts,
                Math.Round(pcpu, 2), self, card);
            Console.WriteLine("Part                     Programs  Memory MB  CPU %  GPU %");
            foreach (var p in parts) Console.WriteLine($"{p.Part,-24} {p.Programs,8} {p.MemoryMB,10:F1} {p.CpuPercent,6:F2} {(p.GpuPercent?.ToString("F2", CultureInfo.InvariantCulture) ?? "not measurable"),12}");
            Console.WriteLine($"All of Windows: {result.memoryInUseGB:F2} GB memory in use, {result.programs} programs, CPU {result.totalCpuPercent:F2}%");
            if (card is null) Console.WriteLine("Graphics card: not measurable");
            else Console.WriteLine($"Graphics card: shows {card.percentShown:F1} %, but at {card.clockMHz:F0} of {card.maxClockMHz:F0} MHz: about {card.percentOfFullSpeed:F1} % of its full speed, {card.watts:F1} W (average)");
            Console.WriteLine($"This meter itself: {self.memoryMB:F1} MB, {self.cpuMilliseconds:F0} ms of processor time, {self.snapshotMs:F1} ms per reading");
            if (opt.Json is not null) File.WriteAllText(opt.Json, JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull }));
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex.Message); return 1; }
    }

    private static (int Seconds, string? Json, string Label) Parse(string[] a)
    {
        int seconds = 20; string? json = null; string label = "now";
        for (int i = 0; i < a.Length; i++)
        {
            string Value() => ++i < a.Length ? a[i] : throw new ArgumentException("Missing option value.");
            switch (a[i])
            {
                case "--seconds": if (!int.TryParse(Value(), out seconds) || seconds < 1) throw new ArgumentException("Seconds must be positive."); break;
                case "--json": json = Value(); break;
                case "--label": label = Value(); break;
                default: throw new ArgumentException("Usage: meter --seconds 30 [--json out.json] [--label text]");
            }
        }
        return (seconds, json, label);
    }

    private static Snapshot Take(PdhQuery pdh)
    {
        var sw = Stopwatch.StartNew(); var tick = Stopwatch.GetTimestamp();
        GetSystemTimes(out var idle, out var kernel, out var user);
        var ps = ReadProcesses(); var gpu = pdh.Collect();
        sw.Stop(); return new Snapshot(ps, gpu, tick, kernel + user, idle, sw.Elapsed.TotalMilliseconds);
    }

    private static string? FindGroup(Proc p, Dictionary<int, Proc> all)
    {
        var node = p;
        for (int depth = 0; depth < 6; depth++)
        {
            var clean = Regex.Replace(node.Name, "#\\d+$", "");
            foreach (var g in Groups) if (g.Pattern.IsMatch(clean)) return g.Name;
            if (!clean.Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase) || !all.TryGetValue(node.Parent, out var parent) || parent.Create >= node.Create) return null;
            node = parent;
        }
        return null;
    }

    private static List<Proc> ReadProcesses()
    {
        int size = 1 << 20; IntPtr buffer = IntPtr.Zero;
        try
        {
            while (true)
            {
                buffer = Marshal.AllocHGlobal(size);
                int status = NtQuerySystemInformation(ProcessInfo, buffer, size, out int needed);
                if (status == unchecked((int)0xC0000004)) { Marshal.FreeHGlobal(buffer); buffer = IntPtr.Zero; size = Math.Max(size * 2, needed + 65536); continue; }
                if (status < 0) throw new InvalidOperationException($"Process query failed (0x{status:X8}).");
                var output = new List<Proc>(); int offset = 0;
                while (true)
                {
                    var cur = IntPtr.Add(buffer, offset); uint next = (uint)Marshal.ReadInt32(cur);
                    int pid = unchecked((int)Marshal.ReadIntPtr(cur, 80).ToInt64());
                    if (pid != 0)
                    {
                        ushort len = (ushort)Marshal.ReadInt16(cur, 56); IntPtr namePtr = Marshal.ReadIntPtr(cur, 64);
                        string name = len > 0 && namePtr != IntPtr.Zero ? Marshal.PtrToStringUni(namePtr, len / 2) ?? "" : "";
                        output.Add(new Proc(pid, unchecked((int)Marshal.ReadIntPtr(cur, 88).ToInt64()), Marshal.ReadInt64(cur, 32), Marshal.ReadInt64(cur, 40), Marshal.ReadInt64(cur, 48), Marshal.ReadInt64(cur, 8), Path.GetFileNameWithoutExtension(name)));
                    }
                    if (next == 0) break; offset += checked((int)next);
                }
                return output;
            }
        }
        finally { if (buffer != IntPtr.Zero) Marshal.FreeHGlobal(buffer); }
    }

    [StructLayout(LayoutKind.Sequential)] private struct MemoryStatus { public uint Length; public uint Load; public ulong TotalPhysical, AvailablePhysical, TotalPageFile, AvailablePageFile, TotalVirtual, AvailableVirtual, AvailableExtended; }
    [DllImport("ntdll.dll")] private static extern int NtQuerySystemInformation(int cls, IntPtr buffer, int length, out int returned);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus buffer);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    private sealed class PdhQuery : IDisposable
    {
        private IntPtr query, counter;
        private bool active;
        public PdhQuery()
        {
            if (PdhOpenQueryW(IntPtr.Zero, UIntPtr.Zero, out query) != 0) return;
            active = PdhAddEnglishCounterW(query, "\\GPU Engine(*)\\Utilization Percentage", UIntPtr.Zero, out counter) == 0;
            if (active) PdhCollectQueryData(query);
        }
        public Dictionary<int, double> Collect()
        {
            var values = new Dictionary<int, double>(); if (!active || PdhCollectQueryData(query) != 0) return values;
            uint count = 0, bytes = 0; uint s = PdhGetFormattedCounterArrayW(counter, 0x200 | 0x8000, ref bytes, ref count, IntPtr.Zero);
            if (s != 0x800007D2 || bytes == 0) return values;
            IntPtr b = Marshal.AllocHGlobal((int)bytes);
            try
            {
                s = PdhGetFormattedCounterArrayW(counter, 0x200 | 0x8000, ref bytes, ref count, b);
                if (s != 0) return values;
                // PDH_FMT_COUNTERVALUE_ITEM on 64-bit Windows: name pointer @0, status @8, value (double) @16
                const int itemSize = 24;
                for (int i = 0; i < count; i++)
                {
                    IntPtr item = IntPtr.Add(b, i * itemSize);
                    if (Marshal.ReadInt32(item, 8) is not (0 or 1)) continue;
                    string name = Marshal.PtrToStringUni(Marshal.ReadIntPtr(item, 0)) ?? "";
                    var match = PidInName.Match(name);
                    if (!match.Success) continue;
                    int pid = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);
                    values[pid] = values.GetValueOrDefault(pid) + BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, 16));
                }
                return values;
            }
            finally { Marshal.FreeHGlobal(b); }
        }
        public void Dispose() { if (query != IntPtr.Zero) PdhCloseQuery(query); }
        private static readonly Regex PidInName = new("pid_(\\d+)_", RegexOptions.CultureInvariant);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhOpenQueryW(IntPtr source, UIntPtr user, out IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhAddEnglishCounterW(IntPtr query, string path, UIntPtr user, out IntPtr counter);
        [DllImport("pdh.dll")] private static extern uint PdhCollectQueryData(IntPtr query);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] private static extern uint PdhGetFormattedCounterArrayW(IntPtr counter, uint format, ref uint bytes, ref uint count, IntPtr items);
        [DllImport("pdh.dll")] private static extern uint PdhCloseQuery(IntPtr query);
    }

    private sealed class Nvml : IDisposable
    {
        private readonly IntPtr lib; private readonly Init init; private readonly Handle getHandle; private readonly Util util; private readonly Clock clock, max; private readonly Power power; private readonly Shutdown shutdown; private readonly IntPtr device;
        [StructLayout(LayoutKind.Sequential)] private struct Utilization { public uint gpu, memory; }
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Init();
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Handle(uint index, out IntPtr device);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Util(IntPtr device, out Utilization usage);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Clock(IntPtr device, uint type, out uint mhz);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Power(IntPtr device, out uint mw);
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)] private delegate int Shutdown();
        private Nvml(IntPtr l) { lib=l; init=Get<Init>("nvmlInit_v2"); getHandle=Get<Handle>("nvmlDeviceGetHandleByIndex_v2"); util=Get<Util>("nvmlDeviceGetUtilizationRates"); clock=Get<Clock>("nvmlDeviceGetClockInfo"); max=Get<Clock>("nvmlDeviceGetMaxClockInfo"); power=Get<Power>("nvmlDeviceGetPowerUsage"); shutdown=Get<Shutdown>("nvmlShutdown"); if(init()!=0 || getHandle(0,out device)!=0) throw new InvalidOperationException("NVIDIA card query failed."); }
        private T Get<T>(string n) where T:Delegate => Marshal.GetDelegateForFunctionPointer<T>(NativeLibrary.GetExport(lib,n));
        public static Nvml? TryCreate() { if (!NativeLibrary.TryLoad("nvml.dll", typeof(Program).Assembly, DllImportSearchPath.System32, out var l)) return null; try { return new Nvml(l); } catch { NativeLibrary.Free(l); return null; } }
        public (double p,double c,double m,double w) Read() { util(device,out var u); clock(device,0,out var c); max(device,0,out var m); power(device,out var w); return (u.gpu,c,m,w/1000d); }
        public void Dispose() { try { shutdown(); } finally { NativeLibrary.Free(lib); } }
    }
}
