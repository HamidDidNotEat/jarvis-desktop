using System.Net;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace JarvisDesktop.Bars;

/// <summary>How busy the processor was since the last question, 0 to 100.</summary>
sealed class Load
{
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    long _idle, _all; public int Percent { get; private set; }
    public Load() => Read();
    public bool Read()
    {
        if (!GetSystemTimes(out long idle, out long kernel, out long user)) return false; long all = kernel + user, d = all - _all;   // "kernel" includes the idle time
        int before = Percent; Percent = d <= 0 || _all == 0 ? 0 : (int)Math.Clamp(Math.Round(100.0 * (d - (idle - _idle)) / d), 0, 100); (_idle, _all) = (idle, all); return Percent != before;
    }
}

public enum Link { None, Cable, Wifi }

/// <summary>Is there a network, and which kind. Windows tells when something changes.</summary>
sealed class Net : IDisposable
{
    readonly Action _changed; readonly Once _work; public Link Link { get; private set; }
    public Net(Action changed) { _changed = changed; _work = new(Read); NetworkChange.NetworkAddressChanged += Moved; _work.Ask(); }
    void Moved(object? sender, EventArgs e) => _work.Ask();
    void Read()
    {
        var now = Link.None;
        try { foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) if (n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.GetIPProperties().GatewayAddresses.Any(g => !g.Address.Equals(IPAddress.Any))) { now = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? Link.Wifi : Link.Cable; if (now == Link.Cable) break; } }
        catch (NetworkInformationException oops) { Log.Quiet(oops); }
        if (now == Link) return; Link = now; _changed();
    }
    public void Dispose() => NetworkChange.NetworkAddressChanged -= Moved;
}

/// <summary>The virtual desktops of Windows: how many, and which one is in front. Read from the registry, where Explorer writes it down. Never written.</summary>
sealed class Desktops : IDisposable
{
    const string Place = @"Software\Microsoft\Windows\CurrentVersion\Explorer\VirtualDesktops";
    [DllImport("advapi32.dll")] static extern int RegNotifyChangeKeyValue(Microsoft.Win32.SafeHandles.SafeRegistryHandle key, bool below, uint what, Microsoft.Win32.SafeHandles.SafeWaitHandle signal, bool later);
    readonly Action _changed; readonly RegistryKey? _key; readonly AutoResetEvent _signal = new(false); readonly RegisteredWaitHandle? _wait;
    public int Count { get; private set; } = 1; public int Current { get; private set; }
    public Desktops(Action changed)
    {
        _changed = changed; try { _key = Registry.CurrentUser.OpenSubKey(Place); } catch (Exception e) when (e is System.Security.SecurityException or IOException) { Log.Quiet(e); }
        if (_key == null) return; Listen(); Read(); _wait = ThreadPool.RegisterWaitForSingleObject(_signal, (_, _) => { Listen(); if (Read()) _changed(); }, null, Timeout.Infinite, false);
    }
    void Listen() { try { RegNotifyChangeKeyValue(_key!.Handle, false, 0x4 | 0x10000000, _signal.SafeWaitHandle, true); } catch (ObjectDisposedException oops) { Log.Quiet(oops); } }
    bool Read()
    {
        try
        {
            if (_key!.GetValue("VirtualDesktopIDs") is not byte[] all || _key.GetValue("CurrentVirtualDesktop") is not byte[] one || one.Length != 16) return false;
            int count = Math.Max(1, all.Length / 16), current = 0; for (int i = 0; i < all.Length / 16; i++) if (all.AsSpan(i * 16, 16).SequenceEqual(one)) current = i;
            if (count == Count && current == Current) return false; (Count, Current) = (count, current); return true;
        }
        catch (Exception e) when (e is ObjectDisposedException or IOException or UnauthorizedAccessException) { Log.Quiet(e); return false; }
    }
    /// <summary>With the keys of Windows itself: Ctrl + Win + arrow, once per desktop on the way.</summary>
    public void Go(int to) { int way = Math.Clamp(to, 0, Count - 1) - Current; for (int i = 0; i < Math.Abs(way); i++) Keys.Press(0x11, 0x5B, way > 0 ? (ushort)0x27 : (ushort)0x25); }
    public void Dispose() { _wait?.Unregister(null); _key?.Dispose(); _signal.Dispose(); }
}

/// <summary>Presses keys like the user would, to open Windows' own panels.</summary>
static class Keys
{
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint Type; public ushort Key, Scan; public uint Flags, Time; public nint Extra; public long Rest; }
    [DllImport("user32.dll")] static extern uint SendInput(uint n, INPUT[] all, int size);
    public static void Press(params ushort[] keys)
    {
        INPUT One(ushort k, bool up) => new() { Type = 1, Key = k, Flags = (k is >= 0x21 and <= 0x2E or 0x5B or 0x5C ? 1u : 0u) | (up ? 2u : 0u) };
        var all = keys.Select(k => One(k, false)).Concat(keys.Reverse().Select(k => One(k, true))).ToArray(); SendInput((uint)all.Length, all, Marshal.SizeOf<INPUT>());
    }
}
