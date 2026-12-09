using CppAst;

namespace NSkia.Generator;

/// <summary>A normalized C++ type. Typedefs are resolved, except the few that change the C# type (SkColor, size_t).</summary>
abstract record TRef
{
    /// <summary>C++ spelling usable in generated thunk code.</summary>
    public abstract string Cpp { get; }
}

sealed record TVoid : TRef { public override string Cpp => "void"; }

/// <param name="NeedsCast">An enum from a header no module owns (VkFormat): an integer in C#, cast to the enum in C++.</param>
sealed record TPrim(CppPrimitiveKind Kind, string? Typedef, bool NeedsCast = false) : TRef
{
    public override string Cpp => Typedef ?? Kind switch
    {
        CppPrimitiveKind.Bool => "bool",
        CppPrimitiveKind.Char => "char",
        CppPrimitiveKind.SignedChar => "signed char",
        CppPrimitiveKind.UnsignedChar => "unsigned char",
        CppPrimitiveKind.Short => "short",
        CppPrimitiveKind.UnsignedShort => "unsigned short",
        CppPrimitiveKind.Int => "int",
        CppPrimitiveKind.UnsignedInt => "unsigned int",
        CppPrimitiveKind.Long => "long",
        CppPrimitiveKind.UnsignedLong => "unsigned long",
        CppPrimitiveKind.LongLong => "long long",
        CppPrimitiveKind.UnsignedLongLong => "unsigned long long",
        CppPrimitiveKind.Float => "float",
        CppPrimitiveKind.Double => "double",
        CppPrimitiveKind.WChar => "wchar_t",
        _ => Kind.ToString(),
    };

    public bool IsSkColor => Typedef == "SkColor";
    public bool IsBool => Kind == CppPrimitiveKind.Bool;
    public bool IsChar => Kind == CppPrimitiveKind.Char;

    /// <summary>C type used in the thunk ABI.</summary>
    public string CAbi => Kind switch
    {
        CppPrimitiveKind.Bool => "uint8_t",
        _ when Typedef is "long" => "int64_t",
        _ when Typedef is "unsigned long" => "uint64_t",
        _ when Typedef is "size_t" or "ptrdiff_t" or "intptr_t" or "uintptr_t" or "int8_t" or "uint8_t" or "int16_t" or "uint16_t" or "int32_t" or "uint32_t" or "int64_t" or "uint64_t" => Typedef,
        CppPrimitiveKind.Char => "char",
        CppPrimitiveKind.SignedChar => "int8_t",
        CppPrimitiveKind.UnsignedChar => "uint8_t",
        CppPrimitiveKind.Short => "int16_t",
        CppPrimitiveKind.UnsignedShort => "uint16_t",
        CppPrimitiveKind.Int => "int32_t",
        CppPrimitiveKind.UnsignedInt => "uint32_t",
        CppPrimitiveKind.Long => "int64_t",
        CppPrimitiveKind.UnsignedLong => "uint64_t",
        CppPrimitiveKind.LongLong => "int64_t",
        CppPrimitiveKind.UnsignedLongLong => "uint64_t",
        CppPrimitiveKind.Float => "float",
        CppPrimitiveKind.Double => "double",
        CppPrimitiveKind.WChar => "int32_t",
        _ => throw new NotSupportedException(Kind.ToString()),
    };

    /// <summary>C# type used in the raw layer.</summary>
    public string CsRaw => Kind switch
    {
        CppPrimitiveKind.Bool => "byte",
        _ when Typedef is "size_t" => "nuint",
        _ when Typedef is "int8_t" => "sbyte",
        _ when Typedef is "uint8_t" => "byte",
        _ when Typedef is "ptrdiff_t" or "intptr_t" => "nint",
        _ when Typedef is "uintptr_t" => "nuint",
        CppPrimitiveKind.Char or CppPrimitiveKind.SignedChar => "sbyte",
        CppPrimitiveKind.UnsignedChar => "byte",
        CppPrimitiveKind.Short => "short",
        CppPrimitiveKind.UnsignedShort => "ushort",
        CppPrimitiveKind.Int => "int",
        CppPrimitiveKind.UnsignedInt => "uint",
        CppPrimitiveKind.Long => "long",
        CppPrimitiveKind.UnsignedLong => "ulong",
        CppPrimitiveKind.LongLong => "long",
        CppPrimitiveKind.UnsignedLongLong => "ulong",
        CppPrimitiveKind.Float => "float",
        CppPrimitiveKind.Double => "double",
        CppPrimitiveKind.WChar => "int",
        _ => throw new NotSupportedException(Kind.ToString()),
    };

    /// <summary>C# type used in the public API.</summary>
    public string CsPublic => IsSkColor ? "global::Avalonia.NSkia.SkColor" : IsBool ? "bool" : CsRaw;

    public static bool IsSupportedKind(CppPrimitiveKind k) => k is CppPrimitiveKind.Bool or CppPrimitiveKind.Char or CppPrimitiveKind.SignedChar
        or CppPrimitiveKind.UnsignedChar or CppPrimitiveKind.Short or CppPrimitiveKind.UnsignedShort or CppPrimitiveKind.Int
        or CppPrimitiveKind.UnsignedInt or CppPrimitiveKind.Long or CppPrimitiveKind.UnsignedLong or CppPrimitiveKind.LongLong
        or CppPrimitiveKind.UnsignedLongLong or CppPrimitiveKind.Float or CppPrimitiveKind.Double or CppPrimitiveKind.WChar;
}

sealed record TEnum(EnumModel Enum) : TRef { public override string Cpp => Enum.CppName; }

sealed record TClass(ClassModel Class) : TRef { public override string Cpp => Class.CppName; }

/// <summary>A struct that is never defined in a bound header (VkInstance_T). Only pointers to it are bound, as nint.</summary>
sealed record TOpaque(string Name) : TRef { public override string Cpp => Name; }

/// <summary>A pointer. A const pointer element is spelled after it: <c>const void* const*</c>.</summary>
sealed record TPtr(TRef Elem, bool ConstElem) : TRef
{
    public override string Cpp => Elem is TPtr ? Elem.Cpp + (ConstElem ? " const" : "") + "*" : (ConstElem ? "const " : "") + Elem.Cpp + "*";
}

sealed record TLRef(TRef Elem, bool ConstElem) : TRef
{
    public override string Cpp => Elem is TPtr ? Elem.Cpp + (ConstElem ? " const" : "") + "&" : (ConstElem ? "const " : "") + Elem.Cpp + "&";
}

sealed record TRRef(TRef Elem) : TRef { public override string Cpp => Elem.Cpp + "&&"; }

sealed record TArray(TRef Elem, int Size, bool ConstElem) : TRef { public override string Cpp => (ConstElem ? "const " : "") + Elem.Cpp + "[" + Size + "]"; }

/// <summary>std::array&lt;T, N&gt; by value.</summary>
sealed record TStdArray(TRef Elem, int Size, string Spelling) : TRef { public override string Cpp => Spelling; }

/// <summary>A function type R(A...). A pointer to it is TPtr(TFnPtr); the C++ spelling uses nskia::fn_t so it nests.</summary>
sealed record TFnPtr(TRef Ret, IReadOnlyList<TRef> Params, string Spelling) : TRef
{
    /// <summary>
    /// The context parameter when several void* parameters could be it and one is named as a context
    /// (<c>releaseProc(void* addr, void* context)</c>).
    /// </summary>
    public int? NamedContext { get; init; }

    public override string Cpp => Params.Count == 0 ? $"nskia::fn_t<{Ret.Cpp}>" : $"nskia::fn_t<{Ret.Cpp}, {string.Join(", ", Params.Select(p => p.Cpp))}>";

    /// <summary>R(A...) for std::function.</summary>
    public string Signature => $"{Ret.Cpp}({string.Join(", ", Params.Select(p => p.Cpp))})";
}

/// <summary>A template the adapters know: sk_sp, unique_ptr, SkSpan, optional, vector, function, strings.</summary>
sealed record TTemplate(string Kind, IReadOnlyList<TRef> Args, IReadOnlyList<bool> ArgConst, string Spelling) : TRef
{
    public override string Cpp => Spelling;
    public TRef Arg0 => Args[0];

    /// <summary>The element count of a fixed-extent SkSpan&lt;T, N&gt;; null for a dynamic extent.</summary>
    public int? Extent { get; init; }
}

/// <summary>std::chrono::duration with a period of <paramref name="Num"/>/<paramref name="Den"/> seconds: a TimeSpan in C#.</summary>
sealed record TDuration(long Num, long Den) : TRef
{
    public override string Cpp => $"std::chrono::duration<int64_t, std::ratio<{Num}, {Den}>>";

    /// <summary>C# expression converting the TimeSpan <paramref name="ts"/> to a count of periods.</summary>
    public string FromTimeSpan(string ts)
    {
        var ticksPerPeriod = 10_000_000.0 * Num / Den;
        return ticksPerPeriod >= 1 && ticksPerPeriod == Math.Floor(ticksPerPeriod)
            ? $"{ts}.Ticks / {(long)ticksPerPeriod}L"
            : $"checked({ts}.Ticks * {(long)(Den / (10_000_000.0 * Num))}L)";
    }
}

sealed record TUnsupported(string Spelling, string Reason) : TRef { public override string Cpp => Spelling; }

/// <summary>Turns CppAst types into <see cref="TRef"/>.</summary>
sealed class TypeResolver(ModelRegistry registry)
{
    static readonly string[] ContextNames = ["ctx", "context", "user"];

    /// <summary>The void* parameter named as a context, when there is more than one void* parameter.</summary>
    static int? NamedContext(CppFunctionType f, List<TRef> ps)
    {
        var candidates = ps.Select((t, i) => (t, i)).Where(x => x.t is TPtr { Elem: TVoid, ConstElem: false }).Select(x => x.i).ToList();
        if (candidates.Count < 2) return null;
        var named = candidates.Where(i => ContextNames.Any(n => f.Parameters[i].Name.Contains(n, StringComparison.OrdinalIgnoreCase))).ToList();
        return named.Count == 1 ? named[0] : null;
    }

    static readonly HashSet<string> KeptTypedefs =
    [
        "SkColor", "size_t", "ptrdiff_t", "intptr_t", "uintptr_t",
        "int8_t", "uint8_t", "int16_t", "uint16_t", "int32_t", "uint32_t", "int64_t", "uint64_t",
    ];

    /// <summary>The template arguments of the bound specialization whose members are resolved (T of SkRange&lt;T&gt;).</summary>
    public IReadOnlyDictionary<string, CppType>? TemplateArgs { get; set; }

    /// <summary>Template parameter name to argument type for a bound specialization; null for other classes.</summary>
    public static IReadOnlyDictionary<string, CppType>? TemplateArgsOf(ClassModel? cls)
    {
        if (cls is not { IsSpecialization: true, Cpp: { SpecializedTemplate: { } template } spec }) return null;
        var map = new Dictionary<string, CppType>(StringComparer.Ordinal);
        for (var i = 0; i < template.TemplateParameters.Count && i < spec.TemplateSpecializedArguments.Count; i++)
            if (template.TemplateParameters[i] is CppTemplateParameterType tp && spec.TemplateSpecializedArguments[i].ArgAsType is { } arg)
                map[tp.Name] = arg;
        return map;
    }

    public (TRef Type, bool Const) Resolve(CppType type) => Resolve(type, null);

    /// <summary>The name of a template parameter type: T, or T from "const T" when the parser leaves it unexposed.</summary>
    static string TemplateParameterName(CppType t)
    {
        var name = t is CppTemplateParameterType tp ? tp.Name : ((CppUnexposedType)t).Name.Trim();
        return name.StartsWith("const ", StringComparison.Ordinal) ? name["const ".Length..].Trim() : name;
    }

    (TRef, bool) Resolve(CppType? type, string? typedefName)
    {
        if (type == null) return (new TUnsupported("?", "type not reported by the parser"), false);
        switch (type)
        {
            case CppQualifiedType q:
            {
                var (inner, _) = Resolve(q.ElementType, typedefName);
                return (inner, q.Qualifier == CppTypeQualifier.Const || q.Qualifier == CppTypeQualifier.Volatile ? q.Qualifier == CppTypeQualifier.Const : false);
            }
            case CppTypedef td:
            {
                if (registry.FindClass(td.FullName) is { IsSpecialization: true } spec)
                    return (new TClass(spec), false);
                var keep = typedefName ?? (KeptTypedefs.Contains(td.Name) ? td.Name : null);
                return Resolve(td.ElementType, keep);
            }
            case CppPrimitiveType p:
                if (p.Kind == CppPrimitiveKind.Void) return (new TVoid(), false);
                if (!TPrim.IsSupportedKind(p.Kind)) return (new TUnsupported(p.ToString(), $"primitive {p.Kind}"), false);
                // long is 32 bits on Windows and wasm32: passed as int64_t and cast in the thunk.
                if (typedefName == null && p.Kind is CppPrimitiveKind.Long or CppPrimitiveKind.UnsignedLong)
                    return (new TPrim(p.Kind, p.Kind == CppPrimitiveKind.Long ? "long" : "unsigned long", NeedsCast: true), false);
                return (new TPrim(p.Kind, typedefName), false);
            case CppEnum { FullName: "std::byte" }:
                return (new TPrim(CppPrimitiveKind.UnsignedChar, "std::byte"), false);
            case CppEnum e:
            {
                var model = registry.FindEnum(e.FullName);
                if (model != null) return (new TEnum(model), false);
                if (registry.IsForeignEnum(e) && Resolve(e.IntegerType, null).Item1 is TPrim ip)
                    return (new TPrim(ip.Kind, e.FullName, NeedsCast: true), false);
                return (new TUnsupported(e.FullName, $"enum {e.FullName} is not bound"), false);
            }
            case CppPointerType ptr:
            {
                var (elem, c) = Resolve(ptr.ElementType, null);
                return (new TPtr(elem, c), false);
            }
            case CppReferenceType r:
            {
                var (elem, c) = Resolve(r.ElementType, null);
                return r.IsRValue ? (new TRRef(elem), false) : (new TLRef(elem, c), false);
            }
            case CppArrayType a:
            {
                var (elem, c) = Resolve(a.ElementType, null);
                return a.Size <= 0 ? (new TPtr(elem, c), false) : (new TArray(elem, a.Size, c), false);
            }
            case CppFunctionType f:
            {
                var (ret, _) = Resolve(f.ReturnType, null);
                var ps = f.Parameters.Select(p => Resolve(p.Type, null).Item1).ToList();
                return (new TFnPtr(ret, ps, f.GetDisplayName()) { NamedContext = NamedContext(f, ps) }, false);
            }
            case CppTemplateParameterType or CppUnexposedType when TemplateArgs != null && TemplateArgs.TryGetValue(TemplateParameterName(type), out var arg):
            {
                // Specialization arguments are canonical: SkRange<size_t> arrives as SkRange<unsigned long>.
                var constName = type is CppUnexposedType { Name: var un } && un.Trim().StartsWith("const ", StringComparison.Ordinal);
                if (Canonical(arg) is CppPrimitiveType { Kind: CppPrimitiveKind.UnsignedLong or CppPrimitiveKind.Long } lp)
                    return (new TPrim(lp.Kind, lp.Kind == CppPrimitiveKind.UnsignedLong ? "size_t" : "ptrdiff_t"), constName);
                var (resolved, isConst) = Resolve(arg, typedefName);
                return (resolved, isConst || constName);
            }
            case CppUnexposedType u:
                return ResolveUnexposed(u);
            case CppClass c:
                return (ResolveClass(c), false);
            default:
                return (new TUnsupported(type.GetDisplayName(), $"type kind {type.GetType().Name}"), false);
        }
    }

    (TRef, bool) ResolveUnexposed(CppUnexposedType u)
    {
        var name = u.Name.Trim();
        if (name == "char16_t") return (new TPrim(CppPrimitiveKind.UnsignedShort, "char16_t"), false);
        if (name == "char32_t") return (new TPrim(CppPrimitiveKind.UnsignedInt, "char32_t"), false);
        if (name.EndsWith("&&", StringComparison.Ordinal))
        {
            var inner = name.Substring(0, name.Length - 2).Trim();
            var cls = registry.FindClass(inner);
            if (cls != null) return (new TRRef(new TClass(cls)), false);
            var tmpl = registry.FindTemplateSpecialization(inner);
            if (tmpl != null) return (new TRRef(ResolveClass(tmpl)), false);
            return (new TUnsupported(name, "rvalue reference to an unbound type"), false);
        }
        return (new TUnsupported(name, "unexposed type"), false);
    }

    TRef ResolveClass(CppClass c)
    {
        var full = c.FullName;
        if (c.TemplateKind == CppTemplateKind.TemplateSpecializedClass)
        {
            var bound = registry.FindClass(full);
            if (bound != null) return new TClass(bound);
            return ResolveTemplate(c, full);
        }
        var model = registry.FindClass(full);
        if (model != null) return new TClass(model);
        if (registry.IsNeverDefined(full) || registry.IsForeignClass(c)) return new TOpaque(full);
        return new TUnsupported(full, $"type {full} is not bound");
    }

    TRef ResolveTemplate(CppClass c, string full)
    {
        string? kind = null;
        if (full.StartsWith("sk_sp<", StringComparison.Ordinal)) kind = "sk_sp";
        else if (full.StartsWith("sk_cfp<", StringComparison.Ordinal)) kind = "sk_cfp";
        else if (full.StartsWith("gr_cp<", StringComparison.Ordinal)) kind = "gr_cp";
        else if (full.StartsWith("std::unique_ptr<", StringComparison.Ordinal)) kind = "unique_ptr";
        else if (full.StartsWith("SkSpan<", StringComparison.Ordinal)) kind = "span";
        else if (full.StartsWith("std::optional<", StringComparison.Ordinal)) kind = "optional";
        else if (full.StartsWith("std::vector<", StringComparison.Ordinal)) kind = "vector";
        else if (full.StartsWith("std::function<", StringComparison.Ordinal)) kind = "function";
        else if (full.StartsWith("std::basic_string<char,", StringComparison.Ordinal)) kind = "string";
        else if (full.StartsWith("std::basic_string<char16_t", StringComparison.Ordinal)) kind = "u16string";
        else if (full.StartsWith("std::basic_string_view<char,", StringComparison.Ordinal)) kind = "string_view";
        else if (full.StartsWith("std::array<", StringComparison.Ordinal)) kind = "array";
        else if (full.StartsWith("std::tuple<", StringComparison.Ordinal)) kind = "tuple";
        else if (full.StartsWith("std::pair<", StringComparison.Ordinal)) kind = "pair";
        else if (full.StartsWith("SkSVGProperty<", StringComparison.Ordinal)) kind = "svgprop";
        else if (full.StartsWith("GrGLFunction<", StringComparison.Ordinal)) kind = "glfunction";
        else if (full.StartsWith("skia_private::TArray<", StringComparison.Ordinal) || full.StartsWith("skia_private::STArray<", StringComparison.Ordinal)) kind = "tarray";
        if (kind == null && System.Text.RegularExpressions.Regex.Match(full, @"^std::chrono::duration<[^,]+, std::ratio<(\d+), (\d+)>>$") is { Success: true } dm)
            return new TDuration(long.Parse(dm.Groups[1].Value), long.Parse(dm.Groups[2].Value));
        if (kind == null)
            return new TUnsupported(full, $"template {full}");

        var args = new List<TRef>();
        var consts = new List<bool>();
        // unique_ptr<T, std::default_delete<T>> and vector<T, std::allocator<T>>: the deleter and allocator are not part of the binding.
        var specArgs = kind is "unique_ptr" or "vector" ? c.TemplateSpecializedArguments.Take(1) : c.TemplateSpecializedArguments;
        foreach (var a in specArgs)
        {
            if (a.ArgAsType != null)
            {
                var (t, isConst) = Resolve(a.ArgAsType, null);
                // Specialization arguments are canonical: std::vector<size_t> arrives as std::vector<unsigned long>.
                if (Canonical(a.ArgAsType) is CppPrimitiveType { Kind: CppPrimitiveKind.UnsignedLong or CppPrimitiveKind.Long } lp)
                    t = new TPrim(lp.Kind, lp.Kind == CppPrimitiveKind.UnsignedLong ? "size_t" : "ptrdiff_t");
                args.Add(t);
                consts.Add(isConst);
            }
            else
            {
                args.Add(new TUnsupported(a.ArgString ?? "?", "non-type template argument"));
                consts.Add(false);
            }
        }
        if (kind == "glfunction")
        {
            // GrGLFunction<R(Args...)>: made from a plain function pointer of that type.
            var fn = args.Count > 0 ? args[0] switch { TFnPtr f => f, TPtr { Elem: TFnPtr f } => f, _ => null } : null;
            if (fn == null) return new TUnsupported(full, $"template {full}");
            return new TTemplate("glfunction", [fn], [false], $"GrGLFunction<{fn.Cpp}>");
        }
        if (kind == "svgprop")
        {
            // SkSVGProperty<T, kInheritable>: the parser reports the bool argument as an integer (true is -1).
            if (args.Count < 2 || args[0] is TUnsupported) return new TUnsupported(full, $"template {full}");
            var inheritable = c.TemplateSpecializedArguments[1].ArgString is not ("0" or "false");
            return new TTemplate("svgprop", [args[0]], [false], $"SkSVGProperty<{args[0].Cpp}, {(inheritable ? "true" : "false")}>");
        }
        if (kind == "tarray")
        {
            // TArray<T, MEM_MOVE> and STArray<N, T, MEM_MOVE>: the element type, and N for STArray.
            var elemIndex = args.FindIndex(a => a is not TUnsupported);
            if (elemIndex < 0) return new TUnsupported(full, $"template {full}");
            var n = full.StartsWith("skia_private::STArray<", StringComparison.Ordinal) ? c.TemplateSpecializedArguments[0].ArgString : null;
            var spelling = n != null ? $"skia_private::STArray<{n}, {args[elemIndex].Cpp}>" : $"skia_private::TArray<{args[elemIndex].Cpp}>";
            return new TTemplate("tarray", [args[elemIndex]], [consts[elemIndex]], spelling);
        }
        if (kind is "string" or "u16string" or "string_view")
            return new TTemplate(kind, [], [], kind switch { "string" => "std::string", "u16string" => "std::u16string", _ => "std::string_view" });
        if (kind == "array")
        {
            var sizeArg = c.TemplateSpecializedArguments.Count > 1 ? c.TemplateSpecializedArguments[1].ArgString : null;
            if (args.Count == 0 || !int.TryParse(sizeArg, out var size))
                return new TUnsupported(full, "std::array without a constant size");
            return new TStdArray(args[0], size, $"std::array<{args[0].Cpp}, {size}>");
        }
        if (args.Count == 0)
            return new TUnsupported(full, $"template {kind} without arguments");
        if (kind == "span")
        {
            // SkSpan<T, N>: SkDynamicExtent arrives as -1.
            var extentArg = c.TemplateSpecializedArguments.Count > 1 ? c.TemplateSpecializedArguments[1] : null;
            int? extent = extentArg is { ArgKind: CppTemplateArgumentKind.AsInteger, ArgAsInteger: >= 0 and <= int.MaxValue } e ? (int)e.ArgAsInteger : null;
            var elem = (consts[0] ? "const " : "") + args[0].Cpp;
            return new TTemplate(kind, [args[0]], [consts[0]], extent is { } n ? $"SkSpan<{elem}, {n}>" : $"SkSpan<{elem}>") { Extent = extent };
        }
        return new TTemplate(kind, args, consts, Spell(kind, args, consts, full));
    }

    static CppType Canonical(CppType t) => t is CppQualifiedType q ? Canonical(q.ElementType) : t;

    static string Spell(string kind, List<TRef> args, List<bool> consts, string full)
    {
        string A(int i) => (consts[i] ? "const " : "") + args[i].Cpp;
        return kind switch
        {
            "sk_sp" => $"sk_sp<{A(0)}>",
            "unique_ptr" => $"std::unique_ptr<{A(0)}>",
            "optional" => $"std::optional<{A(0)}>",
            "vector" => $"std::vector<{A(0)}>",
            "function" when args[0] is TFnPtr f => $"std::function<{f.Signature}>",
            "tuple" => $"std::tuple<{string.Join(", ", args.Select((_, i) => A(i)))}>",
            "sk_cfp" => $"sk_cfp<{A(0)}>",
            "gr_cp" => $"gr_cp<{A(0)}>",
            "pair" => $"std::pair<{A(0)}, {A(1)}>",
            _ => full,
        };
    }
}
