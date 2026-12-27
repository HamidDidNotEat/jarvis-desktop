using System.Runtime.InteropServices;
using static JarvisDesktop.Bars.Com;

namespace JarvisDesktop.Bars;

/// <summary>What is playing now, from every player that tells Windows about it (Spotify, browsers...). Windows calls us when it changes.</summary>
public sealed unsafe class Media : IDisposable
{
    [DllImport("combase.dll")] static extern int RoGetActivationFactory(nint name, in Guid iid, out void* factory);
    [DllImport("combase.dll", CharSet = CharSet.Unicode)] static extern int WindowsCreateString(string s, int length, out nint text);
    [DllImport("combase.dll")] static extern int WindowsDeleteString(nint text);
    [DllImport("combase.dll")] static extern char* WindowsGetStringRawBuffer(nint text, out uint length);
    [DllImport("shcore.dll")] static extern int CreateStreamOverRandomAccessStream(void* from, in Guid iid, out void* stream);
    const int MaxCover = 4 << 20;

    readonly Action _changed; readonly Once _work; readonly Listener _other, _song, _state; void* _manager, _session; long _tokenOther, _tokenSong, _tokenState; bool _gone; volatile bool _newSession = true, _newSong; int _command;

    public bool Playing { get; private set; }
    public string Title { get; private set; } = "";
    public string Artist { get; private set; } = "";
    /// <summary>The picture as the player gave it (JPEG or PNG).</summary>
    public byte[]? Cover { get; private set; }

    /// <param name="changed">May come on any thread, when the values are new.</param>
    public Media(Action changed)
    {
        _changed = changed; _work = new(Read);
        _other = new("228bd0ed-1fa2-5e9b-a6ec-42566173103b", _ => { _newSession = true; _work.Ask(); });      // another player
        _song = new("0f2ce2b7-afa7-5ed0-8cb6-8c40cf9b3a5f", _ => { _newSong = true; _work.Ask(); });          // another song
        _state = new("2bdf1426-d41f-5896-897f-efc0b0fa7392", _ => _work.Ask()); _work.Ask();                   // playing or paused
    }
    public void PlayPause() => Do(20); public void Next() => Do(16); public void Previous() => Do(17);
    /// <summary>Tries again when Windows had no answer before (right after sign-in, for example).</summary>
    public void Retry() { if (_manager == null) _work.Ask(); }
    void Do(int command) { Interlocked.Exchange(ref _command, command); _work.Ask(); }

    void Read()
    {
        if (_gone) return; var before = (Playing, Title, Artist, Cover);
        try
        {
            if (_manager == null) Connect();
            if (_newSession)
            {
                _newSession = false; Leave(); void* s; Ok(((delegate* unmanaged<void*, void**, int>)Table(_manager)[6])(_manager, &s)); _session = s; _newSong = true; if (s == null) (Playing, Title, Artist, Cover) = (false, "", "", null);
                long a, b; if (s != null) { Ok(((delegate* unmanaged<void*, void*, long*, int>)Table(s)[27])(s, _state.Pointer, &a)); _tokenState = a; Ok(((delegate* unmanaged<void*, void*, long*, int>)Table(s)[29])(s, _song.Pointer, &b)); _tokenSong = b; }
            }
            if (_session != null)
            {
                int command = Interlocked.Exchange(ref _command, 0); if (command != 0) { void* o; if (((delegate* unmanaged<void*, void**, int>)Table(_session)[command])(_session, &o) >= 0) Release(ref o); }
                void* info; int status = 0; Ok(((delegate* unmanaged<void*, void**, int>)Table(_session)[9])(_session, &info)); int hr = ((delegate* unmanaged<void*, int*, int>)Table(info)[7])(info, &status); Release(ref info); Ok(hr); Playing = status == 4;
                if (_newSong) { _newSong = false; Song(); }
            }
        }
        catch (Exception oops) { Log.Quiet(oops); Leave(); (Playing, Title, Artist, Cover) = (false, "", "", null); }      // the player has ended, or Windows has no answer: nothing is playing
        if (before != (Playing, Title, Artist, Cover)) _changed();
    }

    void Connect()
    {
        const string name = "Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager";
        Ok(WindowsCreateString(name, name.Length, out nint text)); int hr = RoGetActivationFactory(text, new Guid("2050c4ee-11a0-57de-aed7-c97c70338245"), out void* start); WindowsDeleteString(text); Ok(hr);
        void* o; hr = ((delegate* unmanaged<void*, void**, int>)Table(start)[6])(start, &o); Release(ref start); Ok(hr); _manager = Wait(o); if (_manager == null) throw new InvalidOperationException();
        long t; Ok(((delegate* unmanaged<void*, void*, long*, int>)Table(_manager)[8])(_manager, _other.Pointer, &t)); _tokenOther = t;
    }

    void Song()
    {
        void* o; Ok(((delegate* unmanaged<void*, void**, int>)Table(_session)[7])(_session, &o)); var song = Wait(o); if (song == null) { (Title, Artist, Cover) = ("", "", null); return; }
        void* picture = null; try { Title = Text(song, 6); Artist = Text(song, 9); ((delegate* unmanaged<void*, void**, int>)Table(song)[15])(song, &picture); var cover = picture == null ? null : Bytes(picture); if (cover == null || Cover == null || !cover.AsSpan().SequenceEqual(Cover)) Cover = cover; } finally { Release(ref picture); Release(ref song); }
    }
    static string Text(void* o, int place) { nint s; if (((delegate* unmanaged<void*, nint*, int>)Table(o)[place])(o, &s) < 0 || s == 0) return ""; var c = WindowsGetStringRawBuffer(s, out uint n); var text = new string(c, 0, (int)n); WindowsDeleteString(s); return text; }

    static byte[]? Bytes(void* reference)
    {
        void* o; if (((delegate* unmanaged<void*, void**, int>)Table(reference)[6])(reference, &o) < 0) return null;
        var open = Wait(o); if (open == null) return null; int hr = CreateStreamOverRandomAccessStream(open, new Guid("0000000c-0000-0000-C000-000000000046"), out void* stream); Release(ref open); if (hr < 0) return null;
        try { var all = new MemoryStream(); var part = new byte[32768]; while (all.Length < MaxCover) { uint n; fixed (byte* p = part) if (((delegate* unmanaged<void*, byte*, uint, uint*, int>)Table(stream)[3])(stream, p, (uint)part.Length, &n) < 0 || n == 0) break; all.Write(part, 0, (int)n); } return all.Length is > 0 and < MaxCover ? all.ToArray() : null; }
        finally { Release(ref stream); }
    }

    /// <summary>Waits for an answer of Windows, at most 3 seconds, and returns it. Gives the question back. Only on a side thread.</summary>
    static void* Wait(void* question)
    {
        void* info = As(question, "00000036-0000-0000-C000-000000000046"), answer = null; int status = 0;
        for (int i = 0; i < 300 && info != null; i++) { if (((delegate* unmanaged<void*, int*, int>)Table(info)[7])(info, &status) < 0 || status != 0) break; Thread.Sleep(i < 20 ? 1 : 10); }
        if (status == 1 && ((delegate* unmanaged<void*, void**, int>)Table(question)[8])(question, &answer) < 0) answer = null;
        Release(ref info); Release(ref question); return answer;
    }

    void Leave() { if (_session != null) { ((delegate* unmanaged<void*, long, int>)Table(_session)[28])(_session, _tokenState); ((delegate* unmanaged<void*, long, int>)Table(_session)[30])(_session, _tokenSong); } Release(ref _session); }
    public void Dispose()
    {
        lock (_work.Gate) { if (_gone) return; _gone = true; Leave(); if (_manager != null) ((delegate* unmanaged<void*, long, int>)Table(_manager)[9])(_manager, _tokenOther); Release(ref _manager); }
        _other.Dispose(); _song.Dispose(); _state.Dispose();
    }
}
