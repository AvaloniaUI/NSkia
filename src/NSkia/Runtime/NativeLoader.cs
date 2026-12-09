using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Avalonia.NSkia.Interop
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

            /// <summary>The platform's font manager (nskia_platform.cpp), with one reference.</summary>
            [LibraryImport(Library, EntryPoint = "nskia_SkFontMgr_platform")]
            public static partial nint SkFontMgr_platform();

            [LibraryImport(Library, EntryPoint = "nskia_binding_hash")]
            internal static partial byte* binding_hash();

            [LibraryImport(Library, EntryPoint = "nskia_check_layouts")]
            internal static partial int check_layouts();

            [LibraryImport(Library, EntryPoint = "nskia_layout_edge")]
            internal static partial byte* layout_edge(int index);

            [LibraryImport(Library, EntryPoint = "nskia_SkGraphics_Init")]
            internal static partial void SkGraphics_Init();
        }
    }
}

namespace Avalonia.NSkia.Runtime
{
    /// <summary>
    /// Loads the native library on the first native call, checks its binding hash and initializes Skia
    /// (SkGraphics::Init). On WebAssembly and Android the checks run when this assembly loads.
    /// </summary>
    public static unsafe class NativeLoader
    {
        static nint s_handle;

#pragma warning disable CA2255
        [ModuleInitializer]
#pragma warning restore CA2255
        internal static void Register()
        {
            if (OperatingSystem.IsBrowser() || OperatingSystem.IsWasi() || OperatingSystem.IsAndroid())
            {
                VerifyLinked();
                return;
            }
            NativeLibrary.SetDllImportResolver(typeof(NativeLoader).Assembly, Resolve);
        }

        static nint Resolve(string name, Assembly assembly, DllImportSearchPath? searchPath)
        {
            if (name != Interop.Native.Library) return 0;
            if (s_handle != 0) return s_handle;
            nint handle;
            var loaded = OperatingSystem.IsIOS() || OperatingSystem.IsTvOS() || OperatingSystem.IsMacCatalyst()
                ? NativeLibrary.TryLoad("@rpath/libnskia.framework/libnskia", out handle)
                : NativeLibrary.TryLoad(OperatingSystem.IsWindows() ? "libnskia.dll" : OperatingSystem.IsMacOS() ? "libnskia.dylib" : "libnskia.so", assembly, searchPath, out handle);
            if (!loaded) return 0;
            Verify(handle);
            s_handle = handle;
            return handle;
        }

        /// <summary>The binding hash compiled into the loaded native library.</summary>
        public static string? NativeBindingHash { get; private set; }

        static void Verify(nint handle) => Verify(
            (delegate* unmanaged<byte*>)NativeLibrary.GetExport(handle, "nskia_binding_hash"),
            (delegate* unmanaged<int>)NativeLibrary.GetExport(handle, "nskia_check_layouts"),
            (delegate* unmanaged<int, byte*>)NativeLibrary.GetExport(handle, "nskia_layout_edge"),
            (delegate* unmanaged<void>)NativeLibrary.GetExport(handle, "nskia_SkGraphics_Init"));

        static void VerifyLinked()
        {
            var hash = Marshal.PtrToStringUTF8((nint)Interop.Native.Runtime.binding_hash());
            Check(hash, Interop.Native.Runtime.check_layouts(), i => Marshal.PtrToStringUTF8((nint)Interop.Native.Runtime.layout_edge(i)));
            Interop.Native.Runtime.SkGraphics_Init();
        }

        static void Verify(delegate* unmanaged<byte*> hashFn, delegate* unmanaged<int> checkFn, delegate* unmanaged<int, byte*> edgeFn, delegate* unmanaged<void> initFn)
        {
            Check(Marshal.PtrToStringUTF8((nint)hashFn()), checkFn(), i => Marshal.PtrToStringUTF8((nint)edgeFn(i)));
            // Selects Skia's code for the CPU (SSE4, AVX2, AVX-512 on x64); without it Skia runs its baseline code.
            initFn();
        }

        static void Check(string? hash, int failed, Func<int, string?> edge)
        {
            NativeBindingHash = hash;
            if (hash != Interop.Native.BindingHash)
                throw new InvalidOperationException(
                    $"The native NSkia library was built from different bindings (native {hash}, managed {Interop.Native.BindingHash}). Rebuild it with ./build.sh Native.");
            if (failed >= 0)
                throw new InvalidOperationException(
                    $"Base class {edge(failed)} is not at offset 0. Add the edge to castEdges in bindings/overrides.jsonc.");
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
