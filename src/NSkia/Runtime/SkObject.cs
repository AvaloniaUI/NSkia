using System.Runtime.CompilerServices;

namespace Avalonia.NSkia.Runtime;

/// <summary>
/// Base of every wrapper around a native Skia object. A wrapper is empty (no handle), live, or disposed.
/// An owning wrapper releases its native object in <see cref="Dispose()"/> or, if it is never disposed, in its
/// finalizer. A borrowed wrapper keeps its <see cref="Parent"/> alive and never releases anything.
/// </summary>
public abstract unsafe class SkObject : IDisposable
{
    /// <summary>Selects the constructor that starts a native constructor call (see <see cref="InitOwned"/>).</summary>
    public readonly struct ConstructTag
    {
        /// <summary>The tag value.</summary>
        public static ConstructTag Value => default;
    }

    /// <summary>Selects the constructor that makes an empty wrapper.</summary>
    public readonly struct EmptyTag
    {
        /// <summary>The tag value.</summary>
        public static EmptyTag Value => default;
    }

    const byte StateEmpty = 0;
    const byte StateLive = 1;
    const byte StateDisposed = 2;

    nint _handle;
    byte _state;
    bool _owns;
    SkObject? _parent;

    /// <summary>Makes an empty wrapper. Use it as the destination of an <c>…Into</c> method.</summary>
    protected SkObject()
    {
        GC.SuppressFinalize(this);
    }

    /// <summary>Makes an empty wrapper.</summary>
    protected SkObject(EmptyTag tag) : this() { }

    /// <summary>Starts a constructor that calls a native constructor, then <see cref="InitOwned"/>.</summary>
    protected SkObject(ConstructTag tag) { }

    /// <summary>Wraps <paramref name="handle"/>. An owning wrapper releases it; a borrowed one keeps <paramref name="parent"/> alive.</summary>
    protected SkObject(nint handle, bool owns, SkObject? parent)
    {
        _parent = parent;
        if (handle == 0)
        {
            GC.SuppressFinalize(this);
            return;
        }
        _handle = handle;
        _owns = owns;
        _state = StateLive;
        if (!owns) GC.SuppressFinalize(this);
        ReleaseQueue.CheckThread(this);
    }

    /// <summary>The native pointer. Throws if the wrapper is empty or disposed.</summary>
    public nint Handle
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        get
        {
            if (_state == StateLive) return _handle;
            return ThrowNotLive();
        }
    }

    /// <summary>The native pointer, or zero. Never throws.</summary>
    public nint RawHandle => _handle;

    /// <summary>True for an empty wrapper (no native object).</summary>
    public bool IsEmpty => _state == StateEmpty;

    /// <summary>True after <see cref="Dispose()"/>, or after the wrapper was passed to a function that takes ownership.</summary>
    public bool IsDisposed => _state == StateDisposed;

    /// <summary>True when this wrapper releases the native object.</summary>
    public bool Owns => _owns && _state == StateLive;

    /// <summary>The object that owns the native object of a borrowed wrapper, or null.</summary>
    public SkObject? Parent => _parent;

    /// <summary>The function that releases the native object (unref or delete), or null if it cannot be released.</summary>
    protected abstract delegate*<nint, void> ReleaseFunction { get; }

    /// <summary>True for types that hold no GPU resources: their finalizer releases at once.</summary>
    protected virtual bool IsCpuOnly => false;

    /// <summary>True for interned types: <see cref="Dispose()"/> does nothing.</summary>
    protected virtual bool IsInterned => false;

    /// <summary>Called by the finalizer of an interned wrapper before it releases its reference.</summary>
    protected virtual void OnFinalizeInterned() { }

    /// <summary>Called before an owning wrapper releases its native object in <see cref="Dispose()"/>.</summary>
    protected virtual void OnDisposing() { }

    [MethodImpl(MethodImplOptions.NoInlining)]
    nint ThrowNotLive()
    {
        if (_state == StateDisposed) throw new ObjectDisposedException(GetType().Name);
        throw new InvalidOperationException($"The {GetType().Name} wrapper is empty.");
    }

    /// <summary>Handle of a nullable argument: zero for null or an empty wrapper. Throws for a disposed wrapper.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static nint HandleOrNull(SkObject? o)
    {
        if (o is null || o._state == StateEmpty) return 0;
        return o.Handle;
    }

    /// <summary>Adopts the result of a native constructor. Throws if the constructor returned null.</summary>
    protected void InitOwned(nint handle)
    {
        if (handle == 0)
        {
            GC.SuppressFinalize(this);
            throw new InvalidOperationException($"The native {GetType().Name} constructor failed.");
        }
        _handle = handle;
        _owns = true;
        _state = StateLive;
        ReleaseQueue.CheckThread(this);
    }

    /// <summary>
    /// Releases the current native object at once (as <see cref="Dispose()"/> does) and adopts <paramref name="handle"/>,
    /// which must carry ownership. Returns false and leaves the wrapper empty when <paramref name="handle"/> is zero.
    /// This is the zero-allocation path of the <c>…Into</c> methods.
    /// </summary>
    public bool Reset(nint handle)
    {
        if (IsInterned) throw new InvalidOperationException("An interned wrapper cannot be reused.");
        if (_state == StateDisposed) throw new ObjectDisposedException(GetType().Name);
        var wasFinalizable = _state == StateLive && _owns;
        if (wasFinalizable) ReleaseNow();
        _parent = null;
        if (handle == 0)
        {
            _handle = 0;
            _state = StateEmpty;
            _owns = false;
            if (wasFinalizable) GC.SuppressFinalize(this);
            return false;
        }
        _handle = handle;
        _owns = true;
        _state = StateLive;
        if (!wasFinalizable) GC.ReRegisterForFinalize(this);
        return true;
    }

    /// <summary>
    /// The handle of a ref-counted object with one new reference for native code that takes it (an <c>sk_sp</c> a
    /// callback returns). Zero for null.
    /// </summary>
    public static nint AddRef(SkRefCntObject? o)
    {
        var handle = HandleOrNull(o);
        if (handle != 0) Interop.Native.Runtime.SkRefCnt_ref(handle);
        GC.KeepAlive(o);
        return handle;
    }

    /// <summary>
    /// Hands the native object to native code, which takes ownership: returns its handle (zero for null) and marks the
    /// wrapper consumed. A C# implementation of a Skia interface uses it to return a new object.
    /// </summary>
    public static nint Release(SkObject? o)
    {
        var handle = HandleOrNull(o);
        o?.MarkConsumed();
        return handle;
    }

    /// <summary>Marks the wrapper as consumed by a function that took ownership (a <c>std::unique_ptr</c> argument).</summary>
    public void MarkConsumed()
    {
        if (_state != StateLive) return;
        _handle = 0;
        _state = StateDisposed;
        _owns = false;
        _parent = null;
        GC.SuppressFinalize(this);
    }

    void ReleaseNow()
    {
        var release = ReleaseFunction;
        if (release != null && _handle != 0) release(_handle);
    }

    /// <summary>Releases the native object at once (owning wrappers) or forgets it (borrowed wrappers).</summary>
    public void Dispose()
    {
        if (IsInterned) return;
        if (_state == StateLive && _owns)
        {
            if (!IsCpuOnly) ReleaseQueue.CheckDisposeThread(GetType().Name);
            OnDisposing();
            ReleaseNow();
        }
        _handle = 0;
        _state = StateDisposed;
        _owns = false;
        _parent = null;
        GC.SuppressFinalize(this);
    }

    /// <summary>Releases the native object of an owning wrapper that was never disposed.</summary>
    ~SkObject()
    {
        if (_state != StateLive || !_owns || _handle == 0) return;
        var release = ReleaseFunction;
        if (release == null) return;
        if (IsInterned)
        {
            OnFinalizeInterned();
            release(_handle);
        }
        else if (IsCpuOnly || ReleaseQueue.IsPassThrough)
            release(_handle);
        else
            ReleaseQueue.Enqueue(_handle, release);
        _handle = 0;
        _state = StateDisposed;
    }

    /// <summary>Adds a reference to a ref-counted native object (used by interned well-known instances).</summary>
    protected virtual void RefNative(nint handle) => throw new NotSupportedException();
}

/// <summary>Base of wrappers around ref-counted Skia objects (<c>SkRefCnt</c>). An owning wrapper holds one reference.</summary>
public abstract unsafe class SkRefCntObject : SkObject
{
    /// <summary>Makes an empty wrapper.</summary>
    protected SkRefCntObject() { }
    /// <summary>Makes an empty wrapper.</summary>
    protected SkRefCntObject(EmptyTag tag) : base(tag) { }
    /// <summary>Starts a native constructor call.</summary>
    protected SkRefCntObject(ConstructTag tag) : base(tag) { }
    /// <summary>Wraps a native pointer.</summary>
    protected SkRefCntObject(nint handle, bool owns, SkObject? parent) : base(handle, owns, parent) { }

    static void Unref(nint handle) => Interop.Native.Runtime.SkRefCnt_unref(handle);

    /// <inheritdoc/>
    protected override delegate*<nint, void> ReleaseFunction => &Unref;

    /// <inheritdoc/>
    protected override void RefNative(nint handle) => Interop.Native.Runtime.SkRefCnt_ref(handle);

    /// <summary>True when the native object has exactly one reference (<c>SkRefCnt::unique()</c>).</summary>
    public virtual bool IsUnique
    {
        get
        {
            var r = Interop.Native.Runtime.SkRefCnt_unique(Handle) != 0;
            GC.KeepAlive(this);
            return r;
        }
    }

    /// <summary>Returns a new owning wrapper that holds its own reference to the same native object.</summary>
    protected nint RefHandle()
    {
        var h = Handle;
        RefNative(h);
        GC.KeepAlive(this);
        return h;
    }
}

/// <summary>Base of wrappers around Skia objects that are deleted (not ref-counted).</summary>
public abstract unsafe class SkOwnedObject : SkObject
{
    /// <summary>Makes an empty wrapper.</summary>
    protected SkOwnedObject() { }
    /// <summary>Makes an empty wrapper.</summary>
    protected SkOwnedObject(EmptyTag tag) : base(tag) { }
    /// <summary>Starts a native constructor call.</summary>
    protected SkOwnedObject(ConstructTag tag) : base(tag) { }
    /// <summary>Wraps a native pointer.</summary>
    protected SkOwnedObject(nint handle, bool owns, SkObject? parent) : base(handle, owns, parent) { }
}
