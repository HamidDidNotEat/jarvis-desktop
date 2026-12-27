using System.Runtime.InteropServices;

namespace JarvisDesktop.Bars;

/// <summary>
/// The smallest way to use Windows objects from C#: a function is called by its place in the function table of the object.
/// The places come from the headers of the Windows SDK, read with experiments\facts\vt.py. Never write one from memory.
/// </summary>
static unsafe class Com
{
    [DllImport("ole32.dll")] static extern int CoCreateInstance(in Guid cls, void* outer, uint where, in Guid iid, out void* result);
    static readonly Guid Unknown = new("00000000-0000-0000-C000-000000000046"), Agile = new("94ea2b94-e9cc-49e0-c0ff-ee64ca8f5b90");

    public static void** Table(void* o) => *(void***)o;
    public static void Ok(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
    public static void Release(ref void* o) { if (o != null) ((delegate* unmanaged<void*, uint>)Table(o)[2])(o); o = null; }
    public static void* Create(string cls, string iid) { Ok(CoCreateInstance(new Guid(cls), null, 23, new Guid(iid), out var o)); return o; }
    /// <summary>The same object seen as something else. Null when it is not that.</summary>
    public static void* As(void* o, string iid) { void* r; var g = new Guid(iid); return ((delegate* unmanaged<void*, Guid*, void**, int>)Table(o)[0])(o, &g, &r) < 0 ? null : r; }

    /// <summary>
    /// An object that Windows calls when something happens. It has one interface, and every function of it (up to 5) ends in the same action,
    /// which gets the number of the function. The action may come on any thread and must be quick.
    /// </summary>
    public sealed class Listener : IDisposable
    {
        static readonly nint* Functions = Build();
        nint* _me; readonly Guid _iid; readonly Action<int> _action;      // _me: function table, number of references, handle of this object
        public Listener(string iid, Action<int> action) { _iid = new(iid); _action = action; _me = (nint*)NativeMemory.Alloc(3, 8); _me[0] = (nint)Functions; _me[1] = 1; _me[2] = GCHandle.ToIntPtr(GCHandle.Alloc(this)); }
        public void* Pointer => _me;
        public void Dispose() { var m = _me; _me = null; if (m != null) ((delegate* unmanaged<nint*, uint>)&Drop)(m); }

        static nint* Build()
        {
            var t = (nint*)NativeMemory.Alloc(8, 8); t[0] = (nint)(delegate* unmanaged<nint*, Guid*, void**, int>)&Query; t[1] = (nint)(delegate* unmanaged<nint*, uint>)&Keep; t[2] = (nint)(delegate* unmanaged<nint*, uint>)&Drop;
            t[3] = (nint)(delegate* unmanaged<nint*, int>)&Call0; t[4] = (nint)(delegate* unmanaged<nint*, int>)&Call1; t[5] = (nint)(delegate* unmanaged<nint*, int>)&Call2; t[6] = (nint)(delegate* unmanaged<nint*, int>)&Call3; t[7] = (nint)(delegate* unmanaged<nint*, int>)&Call4; return t;
        }
        static Listener Of(nint* me) => (Listener)GCHandle.FromIntPtr(me[2]).Target!;
        [UnmanagedCallersOnly] static int Query(nint* me, Guid* iid, void** result) { if (*iid != Unknown && *iid != Agile && *iid != Of(me)._iid) { *result = null; return unchecked((int)0x80004002); } Interlocked.Increment(ref ((long*)me)[1]); *result = me; return 0; }
        [UnmanagedCallersOnly] static uint Keep(nint* me) => (uint)Interlocked.Increment(ref ((long*)me)[1]);
        [UnmanagedCallersOnly] static uint Drop(nint* me) { long left = Interlocked.Decrement(ref ((long*)me)[1]); if (left == 0) { GCHandle.FromIntPtr(me[2]).Free(); NativeMemory.Free(me); } return (uint)left; }
        // On x64 the caller cleans up, so a function may ignore the values it gets
        [UnmanagedCallersOnly] static int Call0(nint* me) => Run(me, 0); [UnmanagedCallersOnly] static int Call1(nint* me) => Run(me, 1); [UnmanagedCallersOnly] static int Call2(nint* me) => Run(me, 2); [UnmanagedCallersOnly] static int Call3(nint* me) => Run(me, 3); [UnmanagedCallersOnly] static int Call4(nint* me) => Run(me, 4);
        static int Run(nint* me, int which) { try { Of(me)._action(which); } catch (Exception oops) { Log.Quiet(oops); } return 0; }
    }
}

/// <summary>One job on the side, never two at the same time. Asked again while it runs, it runs once more afterwards: many changes at once become one.</summary>
sealed class Once(Action job)
{
    int _state;   // 0 rests, 1 runs, 2 has to run (again)
    public readonly object Gate = new();
    public void Ask() { if (Interlocked.Exchange(ref _state, 2) == 0) ThreadPool.UnsafeQueueUserWorkItem(_ => Run(), null); }
    void Run() { do { Interlocked.Exchange(ref _state, 1); lock (Gate) job(); } while (Interlocked.CompareExchange(ref _state, 0, 1) != 1); }
}
