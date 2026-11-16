using System.Collections.Concurrent;

namespace NSkia.Runtime;

/// <summary>
/// Shared wrappers of immutable ref-counted types, keyed by native pointer (spec section 7.5).
/// A hit drops the extra native reference and returns the cached wrapper; a miss allocates one wrapper and
/// one <see cref="WeakReference{T}"/>. Steady state allocates nothing.
/// </summary>
public static unsafe class InternTable<T> where T : SkObject
{
    static readonly ConcurrentDictionary<nint, WeakReference<T>> s_table = new();

    /// <summary>Number of entries, live or dead (tests).</summary>
    public static int Count => s_table.Count;

    /// <summary>Returns the shared wrapper for <paramref name="handle"/>, which carries one reference.</summary>
    public static T? Intern(nint handle, delegate*<nint, T> create, delegate*<nint, void> release)
    {
        if (handle == 0) return null;
        while (true)
        {
            if (s_table.TryGetValue(handle, out var entry))
            {
                if (entry.TryGetTarget(out var existing))
                {
                    release(handle);
                    return existing;
                }
                var replacement = create(handle);
                if (s_table.TryUpdate(handle, new WeakReference<T>(replacement), entry))
                    return replacement;
                GC.SuppressFinalize(replacement);
                continue;
            }
            var wrapper = create(handle);
            if (s_table.TryAdd(handle, new WeakReference<T>(wrapper)))
                return wrapper;
            GC.SuppressFinalize(wrapper);
        }
    }

    /// <summary>Removes the entry of a wrapper that is being finalized, unless the entry already refers to a newer wrapper.</summary>
    public static void Remove(nint handle, T wrapper)
    {
        if (!s_table.TryGetValue(handle, out var entry)) return;
        if (entry.TryGetTarget(out var target) && !ReferenceEquals(target, wrapper)) return;
        s_table.TryRemove(KeyValuePair.Create(handle, entry));
    }

    /// <summary>True if <paramref name="handle"/> has an entry with a live wrapper (tests).</summary>
    public static bool ContainsLive(nint handle) => s_table.TryGetValue(handle, out var e) && e.TryGetTarget(out _);
}
