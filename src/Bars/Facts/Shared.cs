using System.Runtime.InteropServices;

namespace JarvisDesktop.Bars;

/// <summary>What the bars of all screens show together: sound, network, music, desktops, processor. Asked only once, however many screens there are.</summary>
sealed class Shared : IDisposable
{
    [DllImport("bthprops.cpl")] static extern nint BluetoothFindFirstRadio(ref int size, out nint radio); [DllImport("bthprops.cpl")] static extern bool BluetoothFindRadioClose(nint search); [DllImport("kernel32.dll")] static extern bool CloseHandle(nint h);
    public readonly Sound Sound; public readonly Net Net; public readonly Desktops? Desks; public readonly Media? Media; public readonly Load? Load; public bool Bluetooth { get; private set; } DateTime _played; int _minute = -1; bool _gone;

    /// <param name="news">Called on the main thread when something has changed.</param>
    public Shared(string kind, Action news)
    {
        void News() => Bars.OnMain(() => { if (_gone) return; if (Media?.Playing == true) _played = DateTime.UtcNow; news(); }); Sound = new(News); Net = new(News); if (kind != "corners") { Desks = new(News); Load = new(); } if (kind == "island") Media = new(News);
    }
    /// <summary>The song stays for a minute after the music has stopped.</summary>
    public bool Song => Media!.Title.Length > 0 && (Media.Playing || DateTime.UtcNow - _played < TimeSpan.FromMinutes(1));
    /// <summary>Every 2 seconds, or once per minute when there is no processor number. True: draw again.</summary>
    public bool Tick()
    {
        bool draw = Load?.Read() == true; if (DateTime.Now.Minute is var m && m == _minute) return draw; _minute = m;
        int size = 4; nint search = BluetoothFindFirstRadio(ref size, out nint radio); Bluetooth = search != 0; if (search != 0) { CloseHandle(radio); BluetoothFindRadioClose(search); } Media?.Retry(); return true;
    }
    /// <summary>Milliseconds until the next time.</summary>
    public uint Next { get { var now = DateTime.Now; double minute = (60 - now.Second) * 1000 - now.Millisecond + 15; return (uint)Math.Max(20, Load != null ? Math.Min(2000, minute) : minute); } }
    public void Dispose() { _gone = true; Sound.Dispose(); Net.Dispose(); Desks?.Dispose(); Media?.Dispose(); }
}
