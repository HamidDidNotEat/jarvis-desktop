using static JarvisDesktop.Bars.Com;

namespace JarvisDesktop.Bars;

/// <summary>The volume of the output in use. Windows calls us when it changes, nothing is asked again and again.</summary>
public sealed unsafe class Sound : IDisposable
{
    readonly Action _changed; readonly Once _work; readonly Listener _devices, _level; void* _all, _volume; bool _gone; volatile bool _renew = true; int _steps, _switch;

    public bool Available { get; private set; }
    /// <summary>0 to 100, as Windows shows it.</summary>
    public int Volume { get; private set; }
    public bool Muted { get; private set; }

    /// <param name="changed">May come on any thread, when the values are new.</param>
    public Sound(Action changed)
    {
        _changed = changed; _work = new(Read);
        _devices = new("7991EEC9-7E89-4D85-8390-6C703CEC60C0", what => { if (what == 4) return; _renew = true; _work.Ask(); });   // 4 = some property of a device: does not matter here
        _level = new("657804FA-D6AD-4496-8A60-352752AF4F89", _ => _work.Ask()); _work.Ask();
    }

    /// <summary>One step is 2 percent.</summary>
    public void Change(int steps) { Interlocked.Add(ref _steps, steps); _work.Ask(); }
    public void ToggleMute() { Interlocked.Exchange(ref _switch, 1); _work.Ask(); }

    void Read()
    {
        if (_gone) return; var before = (Available, Volume, Muted);
        try
        {
            if (_all == null) { _all = Create("BCDE0395-E52F-467C-8E3D-C4579291692E", "A95664D2-9614-4F35-A746-DE8DB63617E6"); Ok(((delegate* unmanaged<void*, void*, int>)Table(_all)[6])(_all, _devices.Pointer)); }
            if (_renew)
            {
                _renew = false; Leave(); void* device, volume; var iid = new Guid("5CDF2C82-841E-4546-9722-0CF74078229A");
                Ok(((delegate* unmanaged<void*, int, int, void**, int>)Table(_all)[4])(_all, 0, 1, &device));
                int hr = ((delegate* unmanaged<void*, Guid*, uint, void*, void**, int>)Table(device)[3])(device, &iid, 23, null, &volume); Release(ref device); Ok(hr); _volume = volume;
                Ok(((delegate* unmanaged<void*, void*, int>)Table(volume)[3])(volume, _level.Pointer));
            }
            if (_volume == null) throw new InvalidOperationException(); var t = Table(_volume); float v; int m;
            Ok(((delegate* unmanaged<void*, float*, int>)t[9])(_volume, &v)); Ok(((delegate* unmanaged<void*, int*, int>)t[15])(_volume, &m));
            int steps = Interlocked.Exchange(ref _steps, 0); bool turn = Interlocked.Exchange(ref _switch, 0) != 0;
            if (steps != 0) { v = Math.Clamp((MathF.Round(v * 50) + steps) / 50, 0, 1); Ok(((delegate* unmanaged<void*, float, Guid*, int>)t[7])(_volume, v, null)); if (steps > 0 && m != 0) turn = true; }
            if (turn) { m = m == 0 ? 1 : 0; Ok(((delegate* unmanaged<void*, int, Guid*, int>)t[14])(_volume, m, null)); }
            (Available, Volume, Muted) = (true, (int)MathF.Round(v * 100), m != 0);
        }
        catch (Exception oops) { Log.Quiet(oops); Leave(); (Available, Volume, Muted) = (false, 0, false); }   // no output device, or the sound service has stopped. The next change of a device tries again
        if (before != (Available, Volume, Muted)) _changed();
    }

    void Leave() { if (_volume != null) ((delegate* unmanaged<void*, void*, int>)Table(_volume)[4])(_volume, _level.Pointer); Release(ref _volume); }
    public void Dispose()
    {
        lock (_work.Gate) { if (_gone) return; _gone = true; Leave(); if (_all != null) ((delegate* unmanaged<void*, void*, int>)Table(_all)[7])(_all, _devices.Pointer); Release(ref _all); }
        _devices.Dispose(); _level.Dispose();
    }
}
