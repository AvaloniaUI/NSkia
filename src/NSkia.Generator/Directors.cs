using System.Text;
using CppAst;

namespace NSkia.Generator;

/// <summary>
/// C# implementations of C++ interfaces. For each class in "directors" a C++ subclass forwards every virtual method to
/// a C# <c>Managed{Name}</c> class through a table of function pointers. A method C# does not override runs the native
/// base implementation through a non-virtual "base" thunk.
/// </summary>
sealed class Directors(BindingConfig config, ModelRegistry registry, Builder builder)
{
    const string Rt = "global::Avalonia.NSkia.Runtime";

    /// <summary>C++ subclass definitions, emitted before the thunks of their module.</summary>
    public List<(ModuleConfig Module, string Header, string Code)> CppDefinitions { get; } = new();

    /// <summary>The C# Managed classes, by module.</summary>
    public Dictionary<ModuleConfig, StringBuilder> Cs { get; } = new();

    readonly TypeResolver _types = new(registry);
    readonly HashSet<string> _lazyThunks = new(StringComparer.Ordinal);

    /// <summary>How one value crosses between C++ and C# (argument or return).</summary>
    sealed class Conv
    {
        public required string CType { get; init; }
        public required string RawCs { get; init; }
        public required string PubCs { get; init; }
        /// <summary>C++ value → C ABI value.</summary>
        public required Func<string, string> CppToC { get; init; }
        /// <summary>C ABI value → C++ value.</summary>
        public required Func<string, string> CToCpp { get; init; }
        /// <summary>Raw C# value → public C# value.</summary>
        public required Func<string, string> RawToPub { get; init; }
        /// <summary>Public C# value → raw C# value (may use the pre statements).</summary>
        public required Func<string, string> PubToRaw { get; init; }
        /// <summary>C# statements that prepare <see cref="PubToRaw"/> (UTF-8 copies, struct locals); {0} is the value.</summary>
        public List<string> PubToRawPre { get; init; } = [];
        /// <summary>C# statements that close what <see cref="PubToRawPre"/> opened (fixed blocks).</summary>
        public List<string> PubToRawPost { get; init; } = [];
        /// <summary>A struct returned through an out pointer instead of the C return value.</summary>
        public bool ByOutPointer { get; init; }
        /// <summary>An empty tag struct (SkImageGenerator::Options): not passed to C#; the base call makes a new one.</summary>
        public bool Omit { get; init; }
    }

    public void Build()
    {
        foreach (var cls in registry.Classes.Where(c => c.IsBound && config.Directors.Contains(c.CppName)).OrderBy(c => c.CppName, StringComparer.Ordinal))
        {
            try
            {
                BuildDirector(cls);
            }
            catch (UnsupportedException e)
            {
                throw new InvalidOperationException($"directors: {cls.CppName} cannot be implemented in C#: {e.Message}");
            }
        }
    }

    /// <summary>The virtual methods a subclass can override, most derived first (destructors and final methods excluded).</summary>
    List<(CppFunction Fn, CppClass Decl)> Virtuals(CppClass c)
    {
        var result = new List<(CppFunction, CppClass)>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        void Walk(CppClass k)
        {
            if (k.FullName is "SkRefCntBase" or "SkRefCnt" || k.FullName.StartsWith("SkNVRefCnt<", StringComparison.Ordinal)) return;
            foreach (var f in k.Functions.Where(f => f.IsVirtual))
            {
                var key = f.Name + "(" + string.Join(",", f.Parameters.Select(p => p.Type.GetDisplayName())) + ")" + ((f.Flags & CppFunctionFlags.Const) != 0 ? "const" : "");
                if (seen.Add(key)) result.Add((f, k));
            }
            foreach (var b in k.BaseTypes)
                if (b.Type is CppClass bc && (registry.FindClass(bc.FullName)?.Cpp ?? bc) is { } bd)
                    Walk(bd);
        }
        Walk(c);
        return result;
    }

    void BuildDirector(ClassModel cls)
    {
        var c = cls.Cpp;
        if (cls.Outer != null) throw new UnsupportedException("a nested class");
        var (ctorParams, ctorPlans) = Constructor(cls);
        var director = $"nskia_{cls.CIdent}_director";
        var managed = "Managed" + cls.CsName;
        var methods = new List<(CppFunction Fn, string CsName, Conv? Ret, List<(string Name, Conv Conv)> Args, bool Pure, bool Const)>();
        var usedNames = new HashSet<string>(StringComparer.Ordinal) { "Native", "Dispose" };
        foreach (var (fn, decl) in Virtuals(c))
        {
            List<(string, Conv)> args;
            Conv? ret;
            try
            {
                args = fn.Parameters.Select((p, i) => (Naming.Param(string.IsNullOrEmpty(p.Name) ? "arg" + i : p.Name, i),
                    EmptyTag(p.Type) is { } tag ? Omitted(tag) : ArgConv(_types.Resolve(p.Type).Type, cls))).ToList();
                var (rt, _) = _types.Resolve(fn.ReturnType);
                ret = rt is TVoid ? null : RetConv(rt);
            }
            catch (UnsupportedException) when (!fn.IsPureVirtual)
            {
                // The native implementation stays: C# cannot express this signature.
                continue;
            }
            if (fn.Visibility == CppVisibility.Private && !fn.IsPureVirtual) continue;
            var name = Naming.Pascal(fn.Name);
            while (!usedNames.Add(name)) name += "_";
            methods.Add((fn, name, ret, args, fn.IsPureVirtual, (fn.Flags & CppFunctionFlags.Const) != 0));
        }
        if (methods.Count == 0) throw new UnsupportedException("no virtual method C# can implement");

        // C++: the subclass, its constructor thunk and the base thunks.
        var cpp = new StringBuilder();
        cpp.AppendLine($"// {cls.CppName} implemented in C#: each virtual method calls the C# dispatcher in the table.");
        cpp.AppendLine($"class {director} final : public {cls.CppName} {{");
        cpp.AppendLine("public:");
        var ctorDecl = string.Concat(ctorParams.Select((p, k) => $", {ParamSpelling(p)} c{k}"));
        var ctorPass = string.Join(", ", ctorParams.Select((p, k) => _types.Resolve(p.Type).Type is TRRef or TTemplate { Kind: "unique_ptr" } ? $"std::move(c{k})" : $"c{k}"));
        cpp.AppendLine($"    {director}(void* const* table, void* ctx{ctorDecl}) : {cls.CppName}({ctorPass}), fTable(table), fCtx(ctx) {{}}");
        cpp.AppendLine($"    ~{director}() override {{ reinterpret_cast<void (*)(void*)>(fTable[0])(fCtx); }}");
        for (var i = 0; i < methods.Count; i++)
        {
            var (fn, _, ret, args, pure, isConst) = methods[i];
            var (rt, _) = _types.Resolve(fn.ReturnType);
            var ps = string.Join(", ", fn.Parameters.Select((p, k) => $"{ParamSpelling(p)} p{k}"));
            var cArgs = new List<string> { "void*" };
            cArgs.AddRange(args.Where(a => !a.Conv.Omit).Select(a => a.Conv.CType));
            if (ret is { ByOutPointer: true }) cArgs.Add(ret.CType + "*");
            var cRet = ret == null || ret.ByOutPointer ? "void" : ret.CType;
            var fnType = $"{cRet} (*)({string.Join(", ", cArgs)})";
            var callArgs = new List<string> { "fCtx" };
            callArgs.AddRange(args.Select((a, k) => (a, k)).Where(x => !x.a.Conv.Omit).Select(x => x.a.Conv.CppToC($"p{x.k}")));
            var call = $"reinterpret_cast<{fnType}>(fTable[{i + 1}])";
            cpp.AppendLine($"    {rt.Cpp} {fn.Name}({ps}){(isConst ? " const" : "")} override {{");
            if (ret == null) cpp.AppendLine($"        {call}({string.Join(", ", callArgs)});");
            else if (ret.ByOutPointer)
            {
                cpp.AppendLine($"        {ret.CType} r{{}};");
                callArgs.Add("&r");
                cpp.AppendLine($"        {call}({string.Join(", ", callArgs)});");
                cpp.AppendLine($"        return {ret.CToCpp("r")};");
            }
            else cpp.AppendLine($"        return {ret.CToCpp($"{call}({string.Join(", ", callArgs)})")};");
            cpp.AppendLine("    }");
            if (!pure)
            {
                // Omitted tag arguments are made here, where protected nested types are accessible.
                var bps = string.Join(", ", fn.Parameters.Select((p, k) => (p, k)).Where(x => !args[x.k].Conv.Omit).Select(x => $"{ParamSpelling(x.p)} p{x.k}"));
                var bargs = string.Join(", ", fn.Parameters.Select((_, k) => args[k].Conv.Omit ? args[k].Conv.CToCpp("") : $"p{k}"));
                cpp.AppendLine($"    {rt.Cpp} base_{i}({bps}){(isConst ? " const" : "")} {{ return {cls.CppName}::{fn.Name}({bargs}); }}");
            }
        }
        cpp.AppendLine("private:");
        cpp.AppendLine("    void* const* fTable;");
        cpp.AppendLine("    void* fCtx;");
        cpp.AppendLine("};");
        CppDefinitions.Add((cls.Module, cls.Header, cpp.ToString()));

        var newThunk = Thunk(cls, $"{director}_new", "void*", "nint");
        newThunk.CParams.Add(("void* const*", "table"));
        newThunk.CParams.Add(("void*", "ctx"));
        newThunk.RawParams.Add(("nint", "table"));
        newThunk.RawParams.Add(("nint", "ctx"));
        foreach (var cp in ctorPlans)
        {
            newThunk.CParams.AddRange(cp.CParams);
            newThunk.RawParams.AddRange(cp.RawParams);
            newThunk.Body.AddRange(cp.CppPre);
        }
        newThunk.Body.Add($"return static_cast<{cls.CppName}*>(new {director}(table, ctx{string.Concat(ctorPlans.Select(cp => ", " + cp.CppArg))}));");

        var baseThunks = new Dictionary<int, ThunkModel>();
        for (var i = 0; i < methods.Count; i++)
        {
            var (fn, _, ret, args, pure, isConst) = methods[i];
            if (pure) continue;
            var t = Thunk(cls, $"{director}_base_{i}", ret == null || ret.ByOutPointer ? "void" : ret.CType, ret == null || ret.ByOutPointer ? "void" : ret.RawCs);
            t.CParams.Add(((isConst ? "const " : "") + cls.CppName + "*", "self"));
            t.RawParams.Add(("nint", "self"));
            for (var k = 0; k < args.Count; k++)
            {
                if (args[k].Conv.Omit) continue;
                t.CParams.Add((args[k].Conv.CType, $"p{k}"));
                t.RawParams.Add((args[k].Conv.RawCs, $"p{k}"));
            }
            if (ret is { ByOutPointer: true })
            {
                t.CParams.Add((ret.CType + "*", "ret"));
                t.RawParams.Add((ret.RawCs + "*", "ret"));
            }
            var self = $"static_cast<{(isConst ? "const " : "")}{director}*>(self)";
            var inner = $"{self}->base_{i}({string.Join(", ", args.Select((a, k) => (a, k)).Where(x => !x.a.Conv.Omit).Select(x => x.a.Conv.CToCpp($"p{x.k}")))})";
            t.Body.Add(ret == null ? inner + ";" : ret.ByOutPointer ? $"*ret = {ret.CppToC(inner)};" : $"return {ret.CppToC(inner)};");
            baseThunks[i] = t;
        }

        // C#: the Managed class.
        var native = $"global::Avalonia.NSkia.Interop.Native.{cls.Module.NativeClass}";
        var sb = Cs.TryGetValue(cls.Module, out var existing) ? existing : Cs[cls.Module] = new StringBuilder();
        var full = cls.CsFullName.StartsWith("global::", StringComparison.Ordinal) ? cls.CsFullName["global::".Length..] : cls.CsFullName;
        var ns = full.Substring(0, full.LastIndexOf('.'));
        sb.AppendLine($"namespace {ns}");
        sb.AppendLine("{");
        sb.AppendLine($"    /// <summary>");
        sb.AppendLine($"    /// A C# implementation of <c>{Xml(cls.CppName)}</c>. Override its methods and pass <see cref=\"Native\"/> where Skia takes a");
        sb.AppendLine($"    /// <see cref=\"{cls.CsFullName}\"/>. A method that is not overridden runs the native implementation. The native object");
        sb.AppendLine($"    /// keeps this object alive until it is destroyed; dispose this object to release the reference it holds.");
        sb.AppendLine($"    /// </summary>");
        sb.AppendLine($"    public abstract unsafe class {managed} : global::System.IDisposable");
        sb.AppendLine("    {");
        sb.AppendLine($"        static readonly nint s_table = CreateTable();");
        if (methods.Any(m => m.Ret != null)) sb.AppendLine($"        object? _keep;");
        sb.AppendLine("        // The native object, for the base implementations: valid while native code calls this object, also after");
        sb.AppendLine("        // Native was handed to a function that took ownership of it.");
        sb.AppendLine("        readonly nint _native;");
        sb.AppendLine();
        sb.AppendLine($"        /// <summary>Creates the native object that calls this object.</summary>");
        sb.AppendLine($"        protected {managed}({string.Join(", ", ctorPlans.Select(cp => (cp.PubModifier.Length > 0 ? cp.PubModifier + " " : "") + cp.PubType + " " + cp.Name + (cp.CsDefault != null ? " = " + cp.CsDefault : "")))})");
        sb.AppendLine("        {");
        foreach (var cp in ctorPlans) foreach (var line in cp.CsPre) sb.AppendLine("            " + line);
        foreach (var cp in ctorPlans) foreach (var line in cp.CsFixed) sb.AppendLine("            " + line);
        sb.AppendLine("            {");
        sb.AppendLine("                var self = global::System.Runtime.InteropServices.GCHandle.ToIntPtr(global::System.Runtime.InteropServices.GCHandle.Alloc(this));");
        sb.AppendLine($"                _native = {native}.{newThunk.RawName}(s_table, self{string.Concat(ctorPlans.SelectMany(cp => cp.RawArgs).Select(a => ", " + a))});");
        sb.AppendLine($"                Native = {cls.CsFullName}.Adopt(_native)!;");
        foreach (var cp in ctorPlans) foreach (var line in cp.CsPost) sb.AppendLine("                " + line);
        sb.AppendLine("            }");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine($"        /// <summary>The native object, with one reference held by this object.</summary>");
        sb.AppendLine($"        public {cls.CsFullName} Native {{ get; }}");
        sb.AppendLine();
        sb.AppendLine($"        /// <summary>Releases this object's reference to the native object.</summary>");
        sb.AppendLine($"        public void Dispose() => Native.Dispose();");
        sb.AppendLine();
        sb.AppendLine("        static nint CreateTable()");
        sb.AppendLine("        {");
        sb.AppendLine($"            var table = (nint*)global::System.Runtime.InteropServices.NativeMemory.Alloc({methods.Count + 1}, (nuint)sizeof(nint));");
        sb.AppendLine("            table[0] = (nint)(delegate* unmanaged<nint, void>)&Release;");
        for (var i = 0; i < methods.Count; i++)
        {
            var (_, _, ret, args, _, _) = methods[i];
            var raws = new List<string> { "nint" };
            raws.AddRange(args.Where(a => !a.Conv.Omit).Select(a => a.Conv.RawCs));
            if (ret is { ByOutPointer: true }) raws.Add(ret.RawCs + "*");
            raws.Add(ret == null || ret.ByOutPointer ? "void" : ret.RawCs);
            sb.AppendLine($"            table[{i + 1}] = (nint)(delegate* unmanaged<{string.Join(", ", raws)}>)&Dispatch{i};");
        }
        sb.AppendLine("            return (nint)table;");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine("        [global::System.Runtime.InteropServices.UnmanagedCallersOnly]");
        sb.AppendLine("        static void Release(nint self) => global::System.Runtime.InteropServices.GCHandle.FromIntPtr(self).Free();");
        for (var i = 0; i < methods.Count; i++)
        {
            var (fn, name, ret, args, pure, _) = methods[i];
            var pubRet = ret?.PubCs ?? "void";
            var pubParams = string.Join(", ", args.Where(a => !a.Conv.Omit).Select(a => $"{a.Conv.PubCs} {a.Name}"));
            sb.AppendLine();
            sb.AppendLine($"        /// <summary>Implements <c>{Xml(cls.CppName)}::{Xml(fn.Name)}</c>.{(pure ? "" : " The base implementation is the native one.")}</summary>");
            if (pure)
                sb.AppendLine($"        protected abstract {pubRet} {name}({pubParams});");
            else
            {
                var t = baseThunks[i];
                sb.AppendLine($"        protected virtual {pubRet} {name}({pubParams})");
                sb.AppendLine("        {");
                for (var k = 0; k < args.Count; k++)
                    if (!args[k].Conv.Omit)
                        foreach (var pre in args[k].Conv.PubToRawPre) sb.AppendLine("            " + string.Format(pre, args[k].Name, k));
                var rawArgs = new List<string> { "_native" };
                rawArgs.AddRange(args.Select((a, k) => (a, k)).Where(x => !x.a.Conv.Omit).Select(x => x.a.Conv.PubToRaw(x.a.Name).Replace("{k}", x.k.ToString())));
                if (ret is { ByOutPointer: true })
                {
                    sb.AppendLine($"            {ret.RawCs} __ret;");
                    rawArgs.Add("&__ret");
                }
                var callExpr = $"{native}.{t.RawName}({string.Join(", ", rawArgs)})";
                var closers = args.SelectMany(a => a.Conv.PubToRawPost).ToList();
                if (ret == null) sb.AppendLine($"            {callExpr};");
                else if (ret.ByOutPointer) { sb.AppendLine($"            {callExpr};"); sb.AppendLine("            global::System.GC.KeepAlive(this);"); sb.AppendLine($"            return {ret.RawToPub("__ret")};"); }
                else { sb.AppendLine($"            var __r = {callExpr};"); sb.AppendLine("            global::System.GC.KeepAlive(this);"); sb.AppendLine($"            return {ret.RawToPub("__r")};"); }
                foreach (var closer in closers) sb.AppendLine("            " + closer);
                sb.AppendLine("        }");
            }
            var rawParams = new List<string> { "nint self" };
            rawParams.AddRange(args.Select((a, k) => (a, k)).Where(x => !x.a.Conv.Omit).Select(x => $"{x.a.Conv.RawCs} a{x.k}"));
            if (ret is { ByOutPointer: true }) rawParams.Add($"{ret.RawCs}* ret");
            var rawRet = ret == null || ret.ByOutPointer ? "void" : ret.RawCs;
            sb.AppendLine();
            sb.AppendLine("        [global::System.Runtime.InteropServices.UnmanagedCallersOnly]");
            sb.AppendLine($"        static {rawRet} Dispatch{i}({string.Join(", ", rawParams)})");
            sb.AppendLine("        {");
            sb.AppendLine("            try");
            sb.AppendLine("            {");
            sb.AppendLine($"                var o = ({managed})global::System.Runtime.InteropServices.GCHandle.FromIntPtr(self).Target!;");
            var invoke = $"o.{name}({string.Join(", ", args.Select((a, k) => (a, k)).Where(x => !x.a.Conv.Omit).Select(x => x.a.Conv.RawToPub($"a{x.k}")))})";
            if (ret == null) sb.AppendLine($"                {invoke};");
            else
            {
                sb.AppendLine($"                var r = {invoke};");
                sb.AppendLine("                o._keep = r;");
                foreach (var pre in ret.PubToRawPre) sb.AppendLine("                " + string.Format(pre, "r", "r"));
                if (ret.ByOutPointer) sb.AppendLine($"                *ret = {ret.PubToRaw("r")};");
                else sb.AppendLine($"                return {ret.PubToRaw("r")};");
            }
            sb.AppendLine("            }");
            sb.AppendLine("            catch (global::System.Exception ex)");
            sb.AppendLine("            {");
            sb.AppendLine($"                {Rt}.NSkiaRuntime.ReportCallbackException(ex);");
            if (ret != null && !ret.ByOutPointer) sb.AppendLine("                return default;");
            sb.AppendLine("            }");
            sb.AppendLine("        }");
        }
        foreach (var (structName, elem, thunk) in _pendingLazy)
        {
            sb.AppendLine();
            sb.AppendLine($"        /// <summary>A handle that Skia makes on request: <see cref=\"Get\"/> returns a new <see cref=\"{elem.CsFullName}\"/>. Valid during the call it is passed to.</summary>");
            sb.AppendLine($"        public readonly unsafe struct {structName}");
            sb.AppendLine("        {");
            sb.AppendLine("            readonly nint _fn;");
            sb.AppendLine($"            internal {structName}(nint fn) => _fn = fn;");
            sb.AppendLine("            internal nint Fn => _fn;");
            sb.AppendLine($"            /// <summary>Calls the native function and takes ownership of the handle it returns.</summary>");
            sb.AppendLine($"            public {elem.CsFullName}? Get() => {elem.CsFullName}.Adopt({native}.{thunk.RawName}(_fn));");
            sb.AppendLine("        }");
        }
        _pendingLazy.Clear();
        sb.AppendLine("    }");
        sb.AppendLine("}");
        sb.AppendLine();
    }

    readonly List<(string StructName, ClassModel Elem, ThunkModel Thunk)> _pendingLazy = new();

    /// <summary>The constructor the subclass calls: the default one, or the accessible one with the fewest parameters whose
    /// parameters C# can pass.</summary>
    (List<CppParameter> Params, List<ParamPlan> Plans) Constructor(ClassModel cls)
    {
        var c = cls.Cpp;
        if (c.Constructors.Count == 0) return ([], []);
        bool Self(CppType t) => _types.Resolve(t).Type switch
        {
            TLRef { Elem: TClass { Class: var k } } => k == cls,
            TRRef { Elem: TClass { Class: var k } } => k == cls,
            _ => false,
        };
        foreach (var ctor in c.Constructors.Where(f => f.Visibility != CppVisibility.Private && (f.Flags & CppFunctionFlags.Deleted) == 0
                     && !(f.Parameters.Count == 1 && Self(f.Parameters[0].Type))).OrderBy(f => f.Parameters.Count))
        {
            try
            {
                var plans = ctor.Parameters.Select((p, i) => Marshal.Param(_types.Resolve(p.Type).Type, string.IsNullOrEmpty(p.Name) ? "arg" + i : p.Name, i, Builder.DefaultOf(p), null)).ToList();
                // The director constructor declares the parameters with their C++ types and the thunk passes them on.
                return (ctor.Parameters.ToList(), plans);
            }
            catch (UnsupportedException)
            {
            }
        }
        throw new UnsupportedException("no constructor a subclass can call with C# arguments");
    }

    ThunkModel Thunk(ClassModel cls, string name, string cRet, string rawRet)
    {
        var t = new ThunkModel { Name = name, Module = cls.Module, Header = cls.Header, CReturn = cRet, RawReturn = rawRet };
        builder.Thunks.Add(t);
        return t;
    }

    string ParamSpelling(CppParameter p) => _types.Resolve(p.Type).Type.Cpp;

    Conv ArgConv(TRef t, ClassModel owner)
    {
        switch (t)
        {
            case TPrim { IsBool: true }:
                return new Conv { CType = "uint8_t", RawCs = "byte", PubCs = "bool", CppToC = a => $"{a} ? 1 : 0", CToCpp = a => $"{a} != 0", RawToPub = a => $"{a} != 0", PubToRaw = a => $"{a} ? (byte)1 : (byte)0" };
            case TPrim p:
                return new Conv
                {
                    CType = p.CAbi, RawCs = p.CsRaw, PubCs = p.IsSkColor ? "global::Avalonia.NSkia.SkColor" : p.CsRaw,
                    CppToC = a => $"static_cast<{p.CAbi}>({a})", CToCpp = a => $"static_cast<{p.Cpp}>({a})",
                    RawToPub = a => p.IsSkColor ? $"new global::Avalonia.NSkia.SkColor({a})" : a, PubToRaw = a => p.IsSkColor ? $"{a}.Value" : a,
                };
            case TEnum e:
                return new Conv
                {
                    CType = e.Enum.Underlying.CAbi, RawCs = e.Enum.CsFullName, PubCs = e.Enum.CsFullName,
                    CppToC = a => $"static_cast<{e.Enum.Underlying.CAbi}>({a})", CToCpp = a => $"static_cast<{e.Enum.CppName}>({a})", RawToPub = a => a, PubToRaw = a => a,
                };
            case TClass or TLRef { ConstElem: true } when (t is TLRef lr ? lr.Elem : t) is TClass { Class: { Kind: ClassKind.Blittable } bc }:
                return new Conv
                {
                    CType = $"const {bc.CppName}*", RawCs = $"{bc.CsFullName}*", PubCs = bc.CsFullName,
                    CppToC = a => $"&{a}", CToCpp = a => $"*{a}", RawToPub = a => $"*{a}",
                    PubToRawPre = ["var __v{1} = {0};"], PubToRaw = _ => "&__v{k}",
                };
            case TClass or TLRef { ConstElem: true } when (t is TLRef mr ? mr.Elem : t) is TClass { Class: { Kind: ClassKind.Mirror } mc }:
                return new Conv
                {
                    CType = $"const {Marshal.Twin(mc)}*", RawCs = $"{Marshal.CsTwin(mc)}*", PubCs = mc.CsFullName,
                    CppToC = a => $"&nskia::as_lvalue(nskia::make_twin<{Marshal.Twin(mc)}>({a}))", CToCpp = a => $"nskia::from_twin(*{a})",
                    RawToPub = a => $"{mc.CsFullName}.FromTwin(in *{a})",
                    PubToRawPre = ["var __t{1} = {0}.ToTwin();"], PubToRaw = _ => "&__t{k}",
                };
            case TTemplate { Kind: "span" } sp when Marshal.IsElementBlittable(sp.Arg0):
            {
                var cs = Marshal.CsElem(sp.Arg0);
                var readOnly = sp.ArgConst[0];
                var spanType = readOnly ? $"global::System.ReadOnlySpan<{cs}>" : $"global::System.Span<{cs}>";
                var elemC = (readOnly ? "const " : "") + Marshal.CElem(sp.Arg0);
                return new Conv
                {
                    CType = "nskia_span", RawCs = $"{Rt}.NativeSpan", PubCs = spanType,
                    CppToC = a => $"nskia_span{{{a}.data(), {a}.size()}}", CToCpp = a => $"{sp.Cpp}(static_cast<{elemC}*>(const_cast<void*>({a}.data)), {a}.length)",
                    RawToPub = a => readOnly ? $"{a}.AsSpan<{cs}>()" : $"new {spanType}((void*){a}.Address, {a}.Length)",
                    PubToRawPre = [$"fixed ({cs}* __sp{{1}} = {{0}}) {{{{ var __ns{{1}} = {Rt}.NativeSpan.Create(__sp{{1}}, {{0}}.Length);"], PubToRaw = _ => "__ns{k}",
                    PubToRawPost = ["}"],
                };
            }
            case TPtr { Elem: TPrim { IsChar: true }, ConstElem: true }:
                return new Conv
                {
                    CType = "const char*", RawCs = "byte*", PubCs = "string?", CppToC = a => a, CToCpp = a => a,
                    RawToPub = a => $"{Rt}.NativeString.FromUtf8({a})",
                    PubToRawPre = [$"var __s{{1}} = new {Rt}.NativeUtf8String({{0}});"], PubToRaw = _ => "__s{k}.Pointer",
                };
            case TPtr { Elem: TVoid }:
                return new Conv { CType = "void*", RawCs = "nint", PubCs = "nint", CppToC = a => $"const_cast<void*>(static_cast<const void*>({a}))", CToCpp = a => a, RawToPub = a => a, PubToRaw = a => a };
            case TPtr { Elem: TClass { Class: { IsObject: true, IsBound: true } oc } } ptr:
                return new Conv
                {
                    CType = "void*", RawCs = "nint", PubCs = oc.CsFullName + "?",
                    CppToC = a => $"const_cast<void*>(static_cast<const void*>({a}))", CToCpp = a => $"static_cast<{(ptr.ConstElem ? "const " : "")}{oc.CppName}*>({a})",
                    RawToPub = a => $"{oc.CsFullName}.Borrow({a}, null)", PubToRaw = a => $"{Rt}.SkObject.HandleOrNull({a})",
                };
            case TLRef { Elem: TClass { Class: { IsObject: true, IsBound: true } oc } } r:
                return new Conv
                {
                    CType = "void*", RawCs = "nint", PubCs = oc.CsFullName,
                    CppToC = a => $"const_cast<void*>(static_cast<const void*>(&{a}))", CToCpp = a => $"*static_cast<{(r.ConstElem ? "const " : "")}{oc.CppName}*>({a})",
                    RawToPub = a => $"{oc.CsFullName}.Borrow({a}, null)!", PubToRaw = a => $"{a}.Handle",
                };
            case TPtr { Elem: TPrim } or TPtr { Elem: TClass { Class.Kind: ClassKind.Blittable } }:
                return new Conv { CType = "void*", RawCs = "nint", PubCs = "nint", CppToC = a => $"const_cast<void*>(static_cast<const void*>({a}))", CToCpp = a => $"static_cast<{t.Cpp}>({a})", RawToPub = a => a, PubToRaw = a => a };
            case TLRef { Elem: TTemplate { Kind: "function", Arg0: TFnPtr { Params.Count: 0, Ret: TTemplate { Kind: "unique_ptr", Arg0: TClass { Class: { IsBound: true } lc } } } } fnT, ConstElem: true }:
            {
                // LazyHandle<T> (std::function<std::unique_ptr<T>()>): a struct whose Get() calls it.
                var thunkName = $"nskia_lazy_{lc.CIdent}";
                var structName = "Lazy" + lc.CsName;
                if (_lazyThunks.Add(thunkName))
                {
                    var thunk = Thunk(lc, thunkName, $"{lc.CppName}*", "nint");
                    thunk.CParams.Add(("const void*", "fn"));
                    thunk.RawParams.Add(("nint", "fn"));
                    thunk.Body.Add($"return (*static_cast<const {fnT.Cpp}*>(fn))().release();");
                    _lazyThunkModels[thunkName] = thunk;
                }
                if (!_pendingLazy.Any(l => l.StructName == structName)) _pendingLazy.Add((structName, lc, _lazyThunkModels[thunkName]));
                var managed = "Managed" + owner.CsName;
                return new Conv
                {
                    CType = "const void*", RawCs = "nint", PubCs = $"{managed}.{structName}",
                    CppToC = a => $"static_cast<const void*>(&{a})", CToCpp = a => $"*static_cast<const {fnT.Cpp}*>({a})",
                    RawToPub = a => $"new {managed}.{structName}({a})", PubToRaw = a => $"{a}.Fn",
                };
            }
            default:
                throw new UnsupportedException("director argument " + t.Cpp);
        }
    }

    readonly Dictionary<string, ThunkModel> _lazyThunkModels = new(StringComparer.Ordinal);

    /// <summary>The C++ spelling of a parameter whose type is an empty struct (a tag such as SkImageGenerator::Options).</summary>
    static string? EmptyTag(CppType t)
    {
        while (true)
        {
            switch (t)
            {
                case CppQualifiedType q: t = q.ElementType; continue;
                case CppReferenceType r: t = r.ElementType; continue;
                case CppTypedef td: t = td.ElementType; continue;
                case CppClass c when c.ClassKind == CppClassKind.Struct && c.Fields.Count == 0 && c.BaseTypes.Count == 0 && !c.Functions.Any(f => f.IsVirtual):
                    return c.FullName;
                default: return null;
            }
        }
    }

    static Conv Omitted(string type) => new()
    {
        CType = "", RawCs = "", PubCs = "", Omit = true,
        CppToC = _ => "", CToCpp = _ => type + "{}", RawToPub = _ => "", PubToRaw = _ => "",
    };

    Conv RetConv(TRef t)
    {
        switch (t)
        {
            case TPrim or TEnum:
                return ArgConv(t, null!);
            case TClass { Class: { Kind: ClassKind.Blittable } bc }:
                return new Conv
                {
                    CType = bc.CppName, RawCs = bc.CsFullName, PubCs = bc.CsFullName, ByOutPointer = true,
                    CppToC = a => a, CToCpp = a => a, RawToPub = a => a, PubToRaw = a => a,
                };
            case TTemplate { Kind: "sk_sp", Arg0: TClass { Class: { IsRefCounted: true, IsBound: true } rc } } sp:
            {
                var elem = (sp.ArgConst[0] ? "const " : "") + rc.CppName;
                return new Conv
                {
                    CType = "void*", RawCs = "nint", PubCs = rc.CsFullName + "?",
                    // C# returns a borrowed pointer and keeps its wrapper alive until the next call; C++ takes its own reference.
                    CToCpp = a => $"sk_ref_sp(static_cast<{elem}*>({a}))", CppToC = a => $"const_cast<void*>(static_cast<const void*>(({a}).release()))",
                    RawToPub = a => rc.Kind == ClassKind.Interned ? $"{rc.CsFullName}.Intern({a})" : $"{rc.CsFullName}.Adopt({a})",
                    PubToRaw = a => $"{Rt}.SkObject.HandleOrNull({a})",
                };
            }
            case TTemplate { Kind: "unique_ptr" } or TPtr when (t is TTemplate ut ? ut.Arg0 : ((TPtr)t).Elem) is TClass { Class: { IsBound: true } uc }
                                                              && (t is TTemplate ? uc.IsObject : uc.Kind == ClassKind.Owned):
            {
                var unique = t is TTemplate;
                return new Conv
                {
                    CType = "void*", RawCs = "nint", PubCs = uc.CsFullName + "?",
                    // The new object passes to native code, which deletes it.
                    CToCpp = a => unique ? $"std::unique_ptr<{uc.CppName}>(static_cast<{uc.CppName}*>({a}))" : $"static_cast<{uc.CppName}*>({a})",
                    CppToC = a => unique ? $"static_cast<void*>(({a}).release())" : $"static_cast<void*>({a})",
                    RawToPub = a => $"{uc.CsFullName}.Adopt({a})",
                    PubToRaw = a => $"{Rt}.SkObject.Release({a})",
                };
            }
            case TPtr { Elem: TVoid, ConstElem: true }:
                return new Conv { CType = "const void*", RawCs = "nint", PubCs = "nint", CppToC = a => a, CToCpp = a => a, RawToPub = a => a, PubToRaw = a => a };
            default:
                throw new UnsupportedException("director return " + t.Cpp);
        }
    }

    static string Xml(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
}
