using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NSkia.Runtime;

/// <summary>
/// Deferred release of objects that may hold GPU resources (spec section 7.4). Finalizers push
/// (handle, release function) pairs; the GPU thread drains them in GrDirectContext.Flush/Submit,
/// graphite Context.InsertRecording/Submit, or by calling <see cref="Drain"/>.
/// <para>
/// While no GPU context exists in the process the queue is in pass-through mode and finalizers release at once.
/// The queue is a preallocated ring (Vyukov's bounded MPSC queue). When it is full, producers fall back to a
/// growable overflow list, so a finalizer never blocks and does not allocate on each release.
/// </para>
/// </summary>
public static unsafe class ReleaseQueue
{
    [StructLayout(LayoutKind.Sequential)]
    struct Cell
    {
        public long Sequence;
        public nint Handle;
        public delegate*<nint, void> Release;
    }

    const int Capacity = 4096;
    static readonly Cell[] s_cells = CreateCells();
    static long s_enqueuePos;
    static long s_dequeuePos;
    static readonly object s_overflowLock = new();
    static readonly List<(nint Handle, nint Release)> s_overflow = new(64);
    static volatile bool s_queuing;
    static int s_pending;

    static Cell[] CreateCells()
    {
        var cells = new Cell[Capacity];
        for (var i = 0; i < cells.Length; i++) cells[i].Sequence = i;
        return cells;
    }

    /// <summary>True until the first GPU context is created; finalizers then release at once.</summary>
    public static bool IsPassThrough => !s_queuing;

    /// <summary>Number of releases waiting for <see cref="Drain"/>.</summary>
    public static int PendingCount => Volatile.Read(ref s_pending);

    /// <summary>Raised (on the finalizer thread) when <see cref="PendingCount"/> crosses a multiple of 1024. Debug aid for queue growth.</summary>
    public static event Action<int>? PendingGrew;

    /// <summary>Switches finalizers of GPU-capable types to the queue. Called when a GPU context is created.</summary>
    public static void EnableQueuing() => s_queuing = true;

    /// <summary>Returns to pass-through mode. A testing hook; a process that has a GPU context must not call it.</summary>
    [System.ComponentModel.EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]
    public static void DisableQueuing() => s_queuing = false;

    internal static void Enqueue(nint handle, delegate*<nint, void> release)
    {
        var cells = s_cells;
        var pos = Volatile.Read(ref s_enqueuePos);
        while (true)
        {
            ref var cell = ref cells[pos & (Capacity - 1)];
            var seq = Volatile.Read(ref cell.Sequence);
            var diff = seq - pos;
            if (diff == 0)
            {
                if (Interlocked.CompareExchange(ref s_enqueuePos, pos + 1, pos) == pos)
                {
                    cell.Handle = handle;
                    cell.Release = release;
                    Volatile.Write(ref cell.Sequence, pos + 1);
                    break;
                }
                pos = Volatile.Read(ref s_enqueuePos);
            }
            else if (diff < 0)
            {
                lock (s_overflowLock) s_overflow.Add((handle, (nint)release));
                break;
            }
            else pos = Volatile.Read(ref s_enqueuePos);
        }
        var pending = Interlocked.Increment(ref s_pending);
        if ((pending & 1023) == 0) PendingGrew?.Invoke(pending);
    }

    /// <summary>Releases every queued object. Call it on the thread that owns the GPU context.</summary>
    public static int Drain()
    {
        var count = 0;
        var cells = s_cells;
        while (true)
        {
            var pos = s_dequeuePos;
            ref var cell = ref cells[pos & (Capacity - 1)];
            var seq = Volatile.Read(ref cell.Sequence);
            if (seq - (pos + 1) != 0) break;
            var handle = cell.Handle;
            var release = cell.Release;
            s_dequeuePos = pos + 1;
            Volatile.Write(ref cell.Sequence, pos + Capacity);
            release(handle);
            count++;
        }
        if (s_overflow.Count > 0)
        {
            (nint, nint)[]? items = null;
            lock (s_overflowLock)
            {
                if (s_overflow.Count > 0)
                {
                    items = s_overflow.ToArray();
                    s_overflow.Clear();
                }
            }
            if (items != null)
                foreach (var (h, r) in items)
                {
                    ((delegate*<nint, void>)r)(h);
                    count++;
                }
        }
        if (count > 0) Interlocked.Add(ref s_pending, -count);
        return count;
    }

    static int s_contextThread;

    /// <summary>Records the thread that created a GPU context, for the debug-only thread check.</summary>
    public static void RecordContextThread() => s_contextThread = Environment.CurrentManagedThreadId;

    [Conditional("DEBUG")]
    internal static void CheckThread(SkObject o)
    {
        _ = o;
    }

    /// <summary>Debug-only: warns when a queued type is disposed on a thread other than the GPU context's.</summary>
    [Conditional("DEBUG")]
    public static void CheckDisposeThread(string typeName)
    {
        var t = s_contextThread;
        if (s_queuing && t != 0 && t != Environment.CurrentManagedThreadId)
            Debug.WriteLine($"NSkia: {typeName} disposed on thread {Environment.CurrentManagedThreadId}, but the GPU context lives on thread {t}.");
    }
}
