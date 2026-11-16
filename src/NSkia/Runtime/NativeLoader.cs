using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace NSkia.Interop
{
    public static unsafe partial class Native
    {
        /// <summary>Name of the native library in <c>LibraryImport</c>.</summary>
        public const string Library = "nskia";

        /// <summary>Hand-written thunks in native/manual.</summary>
        public static unsafe partial class Runtime
        {
            [LibraryImport(Library, EntryPoint = "nskia_SkRefCnt_unref")]
            public static partial void SkRefCnt_unref(nint self);

            [LibraryImport(Library, EntryPoint = "nskia_SkRefCnt_ref")]
            [SuppressGCTransition]
            public static partial void SkRefCnt_ref(nint self);

            [LibraryImport(Library, EntryPoint = "nskia_SkRefCnt_unique")]
            [SuppressGCTransition]
            public static partial byte SkRefCnt_unique(nint self);

            [LibraryImport(Library, EntryPoint = "nskia_string_free")]
            [SuppressGCTransition]
            public static partial void string_free(nint s);

            [LibraryImport(Library, EntryPoint = "nskia_vector_free")]
            [SuppressGCTransition]
            public static partial void vector_free(nint v);
        }
    }
}

namespace NSkia.Runtime
{
    /// <summary>
    /// Loads libnskia.so on the first native call, checks that it was built from the same generated
    /// bindings as this assembly, and initializes Skia (SkGraphics::Init).
    /// </summary>
    public static unsafe class NativeLoader
    {
        static nint s_handle;

#pragma warning disable CA2255
        [ModuleInitializer]
#pragma warning restore CA2255
        internal static void Register()
        {
            NativeLibrary.SetDllImportResolver(typeof(NativeLoader).Assembly, Resolve);
        }

        static nint Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath)
        {
            if (name != Interop.Native.Library) return 0;
            if (s_handle != 0) return s_handle;
            if (!NativeLibrary.TryLoad("libnskia.so", assembly, searchPath, out var handle) &&
                !NativeLibrary.TryLoad(Interop.Native.Library, assembly, searchPath, out handle))
                return 0;
            Verify(handle);
            s_handle = handle;
            return handle;
        }

        /// <summary>The binding hash compiled into the loaded native library.</summary>
        public static string? NativeBindingHash { get; private set; }

        static void Verify(nint handle)
        {
            var hashFn = (delegate* unmanaged<byte*>)NativeLibrary.GetExport(handle, "nskia_binding_hash");
            var hash = Marshal.PtrToStringUTF8((nint)hashFn());
            NativeBindingHash = hash;
            if (hash != Interop.Native.BindingHash)
                throw new InvalidOperationException(
                    $"libnskia.so was built from different bindings (native {hash}, managed {Interop.Native.BindingHash}). Rebuild it with ./build.sh Native.");
            var check = (delegate* unmanaged<int>)NativeLibrary.GetExport(handle, "nskia_check_layouts");
            var failed = check();
            if (failed >= 0)
            {
                var edge = (delegate* unmanaged<int, byte*>)NativeLibrary.GetExport(handle, "nskia_layout_edge");
                throw new InvalidOperationException(
                    $"Base class {Marshal.PtrToStringUTF8((nint)edge(failed))} is not at offset 0. Add the edge to castEdges in bindings/overrides.jsonc.");
            }
            // Selects Skia's code for the CPU (SSE4, AVX2, AVX-512 on x64); without it Skia runs its baseline code.
            var init = (delegate* unmanaged<void>)NativeLibrary.GetExport(handle, "nskia_SkGraphics_Init");
            init();
        }
    }

    /// <summary>Process-wide hooks.</summary>
    public static class NSkiaRuntime
    {
        /// <summary>
        /// Raised when a managed callback that Skia called throws. The exception does not unwind through native
        /// frames; the callback returns the default value instead.
        /// </summary>
        public static event Action<Exception>? UnhandledCallbackException;

        internal static void ReportCallbackException(Exception ex)
        {
            var handler = UnhandledCallbackException;
            if (handler != null) handler(ex);
            else Console.Error.WriteLine($"NSkia: unhandled exception in a callback: {ex}");
        }
    }
}
