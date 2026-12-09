using System.Text;

namespace NSkia.Generator;

/// <summary>
/// A callback signature that crosses into C#. One dispatcher is generated per signature:
/// an [UnmanagedCallersOnly] method that finds the managed callback through a GCHandle in the context argument.
/// </summary>
sealed class CallbackSig
{
    public required string Id { get; init; }
    public required TRef Ret { get; init; }

    /// <summary>The native argument list, including the context argument.</summary>
    public required List<TRef> NativeArgs { get; init; }

    /// <summary>Index of the void* context in <see cref="NativeArgs"/>.</summary>
    public required int CtxIndex { get; init; }

    /// <summary>The GCHandle is freed after the first invocation (release procs).</summary>
    public required bool OneShot { get; init; }

    public IEnumerable<(TRef Type, int Index)> ManagedArgs => NativeArgs.Select((t, i) => (t, i)).Where(x => x.i != CtxIndex);

    public string ClassName => "Callback_" + Id;
    public string InterfaceName => "ICallback_" + Id;

    /// <summary>Public C# delegate type: Func&lt;TState, A..., R&gt; or Action&lt;TState, A...&gt;.</summary>
    public string DelegateType(string state)
    {
        var args = new List<string> { state };
        args.AddRange(ManagedArgs.Select(a => Callbacks.PubType(a.Type)));
        if (Ret is TVoid) return $"global::System.Action<{string.Join(", ", args)}>";
        args.Add(Callbacks.PubType(Ret));
        return $"global::System.Func<{string.Join(", ", args)}>";
    }

    /// <summary>The unmanaged function pointer type a raw overload takes.</summary>
    public string UnmanagedType => $"delegate* unmanaged<{string.Join(", ", NativeArgs.Select(Callbacks.RawType).Append(Callbacks.RawType(Ret)))}>";
}

/// <summary>A callback without a context argument, bound at one site (a function parameter or a field).</summary>
sealed class StaticCallbackSig
{
    public required string Id { get; init; }
    public required string Site { get; init; }
    public required TRef Ret { get; init; }
    public required List<TRef> Args { get; init; }
    public string ClassName => "StaticCallback_" + Id;
}

static class Callbacks
{
    /// <summary>C# type of a callback argument in the unmanaged signature.</summary>
    public static string RawType(TRef t) => t switch
    {
        TVoid => "void",
        TPrim p => p.IsBool ? "byte" : p.CsRaw,
        TEnum e => e.Enum.CsFullName,
        TPtr { Elem: TPrim { IsChar: true }, ConstElem: true } => "byte*",
        TLRef { Elem: TTemplate { Kind: "string" }, ConstElem: true } => "byte*",
        TLRef { Elem: TTemplate { Kind: "vector" }, ConstElem: true } => $"{Marshal.Rt}.NativeSpan",
        TPtr or TLRef or TRRef or TArray => "nint",
        TClass { Class.Kind: ClassKind.Blittable } c => c.Class.CsFullName,
        TTemplate { Kind: "unique_ptr" or "sk_sp", Arg0: TClass { Class.IsBound: true } } => "nint",
        _ => throw new UnsupportedException("callback argument " + t.Cpp),
    };

    /// <summary>The wrapper class of a unique_ptr or sk_sp argument, which the callback receives as an owned wrapper.</summary>
    static ClassModel? Owned(TRef t) => t is TTemplate { Kind: "unique_ptr" or "sk_sp", Arg0: TClass { Class: var c } } ? c : null;

    /// <summary>True when the native callback must go through nskia::cb_arg (an argument C# cannot take as is).</summary>
    public static bool NeedsConversion(TRef t) => Owned(t) != null || t is TLRef { Elem: TTemplate { Kind: "string" or "vector" }, ConstElem: true };

    /// <summary>C# type of a callback argument in the managed delegate.</summary>
    public static string PubType(TRef t) => t switch
    {
        TPrim p when p.IsBool => "bool",
        TPrim p when p.IsSkColor => "global::Avalonia.NSkia.SkColor",
        TPtr { Elem: TPrim { IsChar: true }, ConstElem: true } => "nint",
        _ when Owned(t) is { } c => c.CsFullName + "?",
        TLRef { Elem: TTemplate { Kind: "string" } } => "string",
        _ => RawType(t),
    };

    static string ToPub(TRef t, string expr) => t switch
    {
        _ when Owned(t) is { Kind: ClassKind.Interned } c => $"{c.CsFullName}.Intern({expr})",
        _ when Owned(t) is { } c => $"{c.CsFullName}.Adopt({expr})",
        TLRef { Elem: TTemplate { Kind: "string" } } => $"{Marshal.Rt}.NativeString.FromUtf8({expr}) ?? \"\"",
        TPrim p when p.IsBool => $"{expr} != 0",
        TPrim p when p.IsSkColor => $"new global::Avalonia.NSkia.SkColor({expr})",
        TPtr { Elem: TPrim { IsChar: true }, ConstElem: true } => $"(nint){expr}",
        _ => expr,
    };

    static string ToRaw(TRef t, string expr) => t switch
    {
        TTemplate { Kind: "sk_sp" } => $"{Marshal.Rt}.SkObject.AddRef({expr})",
        _ when Owned(t) != null => $"{Marshal.Rt}.SkObject.Release({expr})",
        TPrim p when p.IsBool => $"{expr} ? (byte)1 : (byte)0",
        TPrim p when p.IsSkColor => $"{expr}.Value",
        TPtr { Elem: TPrim { IsChar: true }, ConstElem: true } => $"(byte*){expr}",
        _ => expr,
    };

    public static bool IsSupported(TRef t)
    {
        try
        {
            RawType(t);
            return t is not TTemplate || NeedsConversion(t);
        }
        catch (UnsupportedException)
        {
            return false;
        }
    }

    /// <summary>True for a callback result C# can hand over: a <c>std::unique_ptr</c> of a bound class.</summary>
    public static bool IsReturnConvertible(TRef t) => t is TTemplate { Kind: "unique_ptr", Arg0: TClass { Class: { IsObject: true, IsBound: true } } }
        or TTemplate { Kind: "sk_sp", Arg0: TClass { Class: { IsRefCounted: true, IsNVRefCnt: false, IsBound: true } } };

    /// <summary>The handler class of a callback without a context: its delegate is kept in a static field.</summary>
    public static void EmitStatic(StringBuilder sb, StaticCallbackSig s)
    {
        var args = s.Args.Select((t, i) => (Type: t, Index: i)).ToList();
        var pubArgs = args.Select(a => PubType(a.Type)).ToList();
        var del = s.Ret is TVoid
            ? (pubArgs.Count == 0 ? "global::System.Action" : $"global::System.Action<{string.Join(", ", pubArgs)}>")
            : $"global::System.Func<{string.Join(", ", pubArgs.Append(PubType(s.Ret)))}>";
        var rawRet = s.Ret is TVoid ? "void" : RawType(s.Ret);
        sb.AppendLine($"    /// <summary>Handler of a native callback without a context ({Xml(s.Site)}). Setting it replaces the previous one.</summary>");
        sb.AppendLine($"    public static unsafe class {s.ClassName}");
        sb.AppendLine("    {");
        sb.AppendLine($"        /// <summary>The delegate the native callback calls.</summary>");
        sb.AppendLine($"        public static {del}? Handler;");
        sb.AppendLine();
        sb.AppendLine("        [global::System.Runtime.InteropServices.UnmanagedCallersOnly]");
        sb.AppendLine($"        static {rawRet} Dispatch({string.Join(", ", args.Select(a => $"{RawType(a.Type)} a{a.Index}"))})");
        sb.AppendLine("        {");
        sb.AppendLine("            try");
        sb.AppendLine("            {");
        var invoke = $"Handler!({string.Join(", ", args.Select(a => ToPub(a.Type, $"a{a.Index}")))})";
        sb.AppendLine(s.Ret is TVoid ? $"                {invoke};" : $"                return {ToRaw(s.Ret, invoke)};");
        sb.AppendLine("            }");
        sb.AppendLine("            catch (global::System.Exception ex)");
        sb.AppendLine("            {");
        sb.AppendLine("                NSkiaRuntime.ReportCallbackException(ex);");
        if (s.Ret is not TVoid) sb.AppendLine("                return default;");
        sb.AppendLine("            }");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        /// <summary>The dispatcher, for the native function pointer argument.</summary>");
        sb.AppendLine($"        public static void* DispatchPointer => (void*)(delegate* unmanaged<{string.Join(", ", args.Select(a => RawType(a.Type)).Append(rawRet))}>)&Dispatch;");
        sb.AppendLine("    }");
        sb.AppendLine();
    }

    public static string Emit(IEnumerable<CallbackSig> sigs, IEnumerable<StaticCallbackSig>? statics = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine("// <auto-generated/> Generated by NSkia.Generator. Do not edit.");
        sb.AppendLine("#nullable enable");
        sb.AppendLine("#pragma warning disable CS1591");
        sb.AppendLine("namespace Avalonia.NSkia.Runtime");
        sb.AppendLine("{");
        foreach (var s in sigs.OrderBy(s => s.Id, StringComparer.Ordinal))
        {
            var managed = s.ManagedArgs.ToList();
            var pubArgs = string.Join(", ", managed.Select(a => $"{PubType(a.Type)} a{a.Index}"));
            var pubRet = s.Ret is TVoid ? "void" : PubType(s.Ret);
            sb.AppendLine($"    /// <summary>Managed side of a native callback ({Xml(s.Ret.Cpp)}({Xml(string.Join(", ", s.NativeArgs.Select(a => a.Cpp)))})).</summary>");
            sb.AppendLine($"    public interface {s.InterfaceName} {{ {pubRet} Invoke({pubArgs}); }}");
            sb.AppendLine();
            sb.AppendLine($"    sealed class {s.ClassName}Box<TState> : {s.InterfaceName}");
            sb.AppendLine("    {");
            sb.AppendLine("        readonly TState _state;");
            sb.AppendLine($"        readonly {s.DelegateType("TState")} _fn;");
            sb.AppendLine($"        public {s.ClassName}Box(TState state, {s.DelegateType("TState")} fn) {{ _state = state; _fn = fn; }}");
            var callArgs = string.Join("", managed.Select(a => $", a{a.Index}"));
            sb.AppendLine($"        public {pubRet} Invoke({pubArgs}) {(s.Ret is TVoid ? "{ _fn(_state" + callArgs + "); }" : "=> _fn(_state" + callArgs + ");")}");
            sb.AppendLine("    }");
            sb.AppendLine();
            sb.AppendLine($"    /// <summary>Dispatcher for one callback signature. The context argument is a GCHandle to an <see cref=\"{s.InterfaceName}\"/>.</summary>");
            sb.AppendLine($"    public static unsafe class {s.ClassName}");
            sb.AppendLine("    {");
            var rawParams = string.Join(", ", s.NativeArgs.Select((t, i) => i == s.CtxIndex ? "nint ctx" : $"{RawType(t)} a{i}"));
            var rawRet = RawType(s.Ret);
            sb.AppendLine("        [global::System.Runtime.InteropServices.UnmanagedCallersOnly]");
            sb.AppendLine($"        static {rawRet} Dispatch({rawParams})");
            sb.AppendLine("        {");
            sb.AppendLine("            try");
            sb.AppendLine("            {");
            sb.AppendLine("                var handle = global::System.Runtime.InteropServices.GCHandle.FromIntPtr(ctx);");
            sb.AppendLine($"                var cb = ({s.InterfaceName})handle.Target!;");
            var invokeArgs = string.Join(", ", managed.Select(a => ToPub(a.Type, $"a{a.Index}")));
            if (s.Ret is TVoid)
            {
                sb.AppendLine($"                cb.Invoke({invokeArgs});");
                if (s.OneShot) sb.AppendLine("                handle.Free();");
            }
            else
            {
                sb.AppendLine($"                var r = cb.Invoke({invokeArgs});");
                if (s.OneShot) sb.AppendLine("                handle.Free();");
                sb.AppendLine($"                return {ToRaw(s.Ret, "r")};");
            }
            sb.AppendLine("            }");
            sb.AppendLine("            catch (global::System.Exception ex)");
            sb.AppendLine("            {");
            sb.AppendLine("                NSkiaRuntime.ReportCallbackException(ex);");
            if (s.Ret is not TVoid) sb.AppendLine("                return default;");
            sb.AppendLine("            }");
            sb.AppendLine("        }");
            sb.AppendLine();
            sb.AppendLine("        [global::System.Runtime.InteropServices.UnmanagedCallersOnly]");
            sb.AppendLine("        static void Release(nint ctx) => global::System.Runtime.InteropServices.GCHandle.FromIntPtr(ctx).Free();");
            sb.AppendLine();
            sb.AppendLine("        /// <summary>The dispatcher, for the native function pointer argument.</summary>");
            sb.AppendLine("        public static void* DispatchPointer => (void*)(delegate* unmanaged<" + string.Join(", ", s.NativeArgs.Select((t, i) => i == s.CtxIndex ? "nint" : RawType(t)).Append(rawRet)) + ">)&Dispatch;");
            sb.AppendLine("        /// <summary>The release dispatcher (frees the GCHandle).</summary>");
            sb.AppendLine("        public static void* ReleasePointer => (void*)(delegate* unmanaged<nint, void>)&Release;");
            sb.AppendLine("        /// <summary>Allocates the GCHandle that carries the callback and its state.</summary>");
            sb.AppendLine($"        public static nint Create<TState>(TState state, {s.DelegateType("TState")} fn)");
            sb.AppendLine("        {");
            sb.AppendLine("            global::System.ArgumentNullException.ThrowIfNull(fn);");
            sb.AppendLine($"            return global::System.Runtime.InteropServices.GCHandle.ToIntPtr(global::System.Runtime.InteropServices.GCHandle.Alloc(new {s.ClassName}Box<TState>(state, fn)));");
            sb.AppendLine("        }");
            sb.AppendLine("        /// <summary>Frees a handle made by Create.</summary>");
            sb.AppendLine("        public static void Free(nint handle) => global::System.Runtime.InteropServices.GCHandle.FromIntPtr(handle).Free();");
            sb.AppendLine("    }");
            sb.AppendLine();
        }
        foreach (var st in (statics ?? []).OrderBy(x => x.Id, StringComparer.Ordinal)) EmitStatic(sb, st);
        sb.AppendLine("}");
        return sb.ToString();
    }

    static string Xml(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
