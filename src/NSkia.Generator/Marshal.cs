using System.Globalization;
using CppAst;

namespace NSkia.Generator;

sealed class UnsupportedException(string reason) : Exception(reason);

/// <summary>How one C++ parameter crosses the thunk boundary and appears in C#.</summary>
sealed class ParamPlan
{
    public required string Name { get; init; }
    public required int Index { get; init; }

    // Thunk side
    public List<(string Type, string Name)> CParams { get; } = new();
    public string CppArg { get; set; } = "";
    public List<string> CppPre { get; } = new();
    public List<string> CppPost { get; } = new();

    // Raw C# side
    public List<(string Type, string Name)> RawParams { get; } = new();

    // Public C# side
    public string PubType { get; set; } = "";
    public string PubModifier { get; set; } = "";
    public List<string> CsPre { get; } = new();
    public List<string> CsFixed { get; } = new();
    public List<string> RawArgs { get; } = new();
    public List<string> CsPost { get; } = new();
    public List<string> CsAfter { get; } = new();

    /// <summary>Raw arguments to pass when the C# overload omits this parameter (its C++ default is nullptr or a literal).</summary>
    public List<string>? RawOmitArgs { get; set; }

    /// <summary>A C# default value for an optional parameter, when the C++ default can be written in C#.</summary>
    public string? CsDefault { get; set; }

    /// <summary>The parameter is the count of a preceding span and has no C# parameter of its own.</summary>
    public bool Hidden { get; set; }

    /// <summary>A callback without a context whose delegate is kept in a static field (a process-wide factory).</summary>
    public bool IsStaticCallback { get; set; }

    /// <summary>A C callback with owned arguments: the nskia::c_trampoline type that adapts it (its context is rewrapped).</summary>
    public string? Trampoline { get; set; }

    /// <summary>The parameter is a const char* that gets a string overload and a raw byte* overload.</summary>
    public bool IsCString { get; set; }

    /// <summary>A (pointer, length) UTF-8 string that also gets a ReadOnlySpan&lt;byte&gt; overload.</summary>
    public bool IsUtf8Pair { get; set; }

    /// <summary>The element count of a fixed-size array parameter (<c>const SkPoint[4]</c>).</summary>
    public int? FixedArraySize { get; set; }

    /// <summary>Text bytes whose encoding is the given later parameter: they also take a C# string (UTF-16).</summary>
    public ParamPlan? TextEncoding { get; set; }

    /// <summary>The encoding parameter of a text span (see <see cref="TextEncoding"/>).</summary>
    public bool IsTextEncoding { get; set; }

    /// <summary>A span of value-class wrappers, copied element by element.</summary>
    public bool IsCopiedWrapperSpan { get; set; }

    /// <summary>A unique_ptr argument: the C# wrapper is consumed.</summary>
    public bool Consumes { get; set; }

    public string Alloc { get; set; } = "none";
    public bool IsWrapper { get; set; }

    // Callbacks. The main fields describe the raw overload; the Convenience* fields the
    // overload that takes a TState and a delegate.
    public CallbackSig? Callback { get; set; }
    public List<(string Modifier, string Type, string Name, string? Default)>? PubParams { get; set; }
    public List<(string Modifier, string Type, string Name, string? Default)>? ConveniencePubParams { get; set; }
    public List<string>? ConvenienceRawArgs { get; set; }
    public List<string> ConvenienceCsPre { get; } = new();
    public List<string> ConvenienceCsPost { get; } = new();
    public string? ConvenienceTypeParam { get; set; }

    /// <summary>A void* context parameter that the convenience overload fills with the callback's GCHandle.</summary>
    public bool IsCallbackContext { get; set; }
}

/// <summary>How a C++ return value crosses the thunk boundary and appears in C#.</summary>
sealed class ReturnPlan
{
    public string CRet { get; set; } = "void";
    public List<(string Type, string Name)> COutParams { get; } = new();
    public Func<string, string> CppBody { get; set; } = call => call + ";";

    public string RawRet { get; set; } = "void";
    public List<(string Type, string Name)> RawOutParams { get; } = new();

    public string PubType { get; set; } = "void";
    public List<string> CsPre { get; } = new();
    public List<string> RawOutArgs { get; } = new();
    public Func<string, string> CsCall { get; set; } = call => call + ";";
    public string? CsReturn { get; set; }

    public string Alloc { get; set; } = "none";
    public ClassModel? Wrapper { get; set; }
    public bool OwningWrapper { get; set; }
    public bool BorrowedWrapper { get; set; }
    public bool Fluent { get; set; }
    public bool IsValueCopy { get; set; }
    public bool IsCheapForProperty { get; set; }
    public TRef? CppType { get; set; }
}

static class Marshal
{
    public const string Rt = "global::Avalonia.NSkia.Runtime";

    static string CsStruct(ClassModel c) => c.CsFullName;
    public static string Twin(ClassModel c) => "nskia_" + c.CIdent;
    public static string CsTwin(ClassModel c) => "global::Avalonia.NSkia.Interop." + c.CsName + "Twin";

    public static bool IsElementBlittable(TRef t) => t switch
    {
        TPrim p => !p.IsBool,
        TEnum => true,
        TClass { Class.Kind: ClassKind.Blittable } => true,
        _ => false,
    };

    /// <summary>C# raw type of a blittable element (span elements, out pointers).</summary>
    public static string CsElem(TRef t) => t switch
    {
        TPrim p => p.IsSkColor ? "global::Avalonia.NSkia.SkColor" : p.CsRaw,
        TEnum e => e.Enum.CsFullName,
        TClass c => CsStruct(c.Class),
        _ => throw new UnsupportedException("not a blittable element " + t.Cpp),
    };

    /// <summary>C type of a blittable element in the thunk ABI.</summary>
    public static string CElem(TRef t) => t switch
    {
        TPrim { Typedef: "long" or "unsigned long" } => throw new UnsupportedException("long has a platform-dependent width"),
        TPrim p => p.Typedef is "char16_t" or "char32_t" || p.NeedsCast ? p.Typedef! : p.IsSkColor ? "SkColor" : p.CAbi,
        TEnum e => e.Enum.CppName,
        TClass c => c.Class.CppName,
        _ => throw new UnsupportedException("not a blittable element " + t.Cpp),
    };

    static void RequireBound(ClassModel c)
    {
        if (!c.IsBound) throw new UnsupportedException($"type {c.CppName} is {c.State.ToString().ToLowerInvariant()}");
    }

    static void RequireBound(EnumModel e)
    {
        if (!e.IsBound) throw new UnsupportedException($"enum {e.CppName} is {e.State.ToString().ToLowerInvariant()}");
    }

    static string WrapperHandle(string name, bool nullable) =>
        nullable ? $"{Rt}.SkObject.HandleOrNull({name})" : $"{name}.Handle";

    // ------------------------------------------------------------------ parameters

    public static ParamPlan Param(TRef type, string cppName, int index, CppExpression? defaultExpr, string? csDefaultHint)
    {
        var name = Naming.Param(cppName, index);
        var c = "p" + index;
        var plan = new ParamPlan { Name = name, Index = index };
        switch (type)
        {
            case TPrim p:
                PrimValue(plan, p, name, c);
                break;
            case TEnum e:
                RequireBound(e.Enum);
                plan.CParams.Add((e.Enum.Underlying.CAbi, c));
                plan.CppArg = $"static_cast<{e.Enum.CppName}>({c})";
                plan.RawParams.Add((e.Enum.CsFullName, name));
                plan.PubType = e.Enum.CsFullName;
                plan.RawArgs.Add(name);
                break;
            case TLRef { Elem: TPrim p } r when r.ConstElem:
                PrimValue(plan, p, name, c);
                break;
            case TLRef { Elem: TEnum e } r when r.ConstElem:
                RequireBound(e.Enum);
                plan.CParams.Add((e.Enum.Underlying.CAbi, c));
                plan.CppArg = $"static_cast<{e.Enum.CppName}>({c})";
                plan.RawParams.Add((e.Enum.CsFullName, name));
                plan.PubType = e.Enum.CsFullName;
                plan.RawArgs.Add(name);
                break;
            case TClass cls:
                ClassByValue(plan, cls.Class, name, c);
                break;
            case TLRef { Elem: TClass cls } r:
                ClassByRef(plan, cls.Class, r.ConstElem, name, c);
                break;
            case TLRef { Elem: TOpaque o } r:
                plan.CParams.Add(((r.ConstElem ? "const " : "") + o.Name + "*", c));
                plan.CppArg = $"*{c}";
                plan.RawParams.Add(("nint", name));
                plan.PubType = "nint";
                plan.RawArgs.Add(name);
                break;
            case TRRef rr when rr.Elem is not TLRef and not TRRef:
            {
                // T&&: marshal T, then move the temporary (or the copy on the C# side) into the call.
                if (rr.Elem is TClass { Class: { Kind: ClassKind.Owned, IsMovable: true, IsAbstract: false } mo })
                {
                    // T&& of a move-only object: its contents move into the call; the wrapper keeps the moved-from object.
                    RequireBound(mo);
                    var mp = new ParamPlan { Name = Naming.Param(cppName, index), Index = index };
                    mp.CParams.Add(($"{mo.CppName}*", "p" + index));
                    mp.CppArg = $"std::move(*p{index})";
                    mp.RawParams.Add(("nint", mp.Name));
                    mp.PubType = mo.CsFullName;
                    mp.RawArgs.Add(WrapperHandle(mp.Name, false));
                    mp.CsPost.Add($"global::System.GC.KeepAlive({mp.Name});");
                    mp.IsWrapper = true;
                    return mp;
                }
                if (rr.Elem is TClass { Class.Kind: not (ClassKind.ValueClass or ClassKind.Blittable or ClassKind.Mirror) } oc)
                    throw new UnsupportedException("rvalue reference to " + oc.Class.CppName);
                var moved = Param(rr.Elem, cppName, index, defaultExpr, csDefaultHint);
                if (rr.Elem is TClass && moved.CParams.Count > 0 && moved.CParams[0].Type.StartsWith("const ", StringComparison.Ordinal))
                    moved.CParams[0] = (moved.CParams[0].Type.Substring("const ".Length), moved.CParams[0].Name);
                moved.CppArg = $"std::move({moved.CppArg})";
                return moved;
            }
            case TLRef { Elem: TTemplate t } r when r.ConstElem && t.Kind is "sk_sp" or "string" or "vector" or "optional" or "function" or "u16string" or "span" or "sk_cfp" or "gr_cp" or "svgprop":
                return Param(t, cppName, index, defaultExpr, csDefaultHint);
            case TLRef { Elem: TTemplate { Kind: "sk_sp", Arg0: TClass { Class: { IsRefCounted: true } rc } } } r when !r.ConstElem:
            {
                // sk_sp<T>& in-out parameter: C# passes its object and receives the one the callee leaves there.
                RequireBound(rc);
                var ip = new ParamPlan { Name = name, Index = index };
                ip.CParams.Add(($"{rc.CppName}**", c));
                ip.CppPre.Add($"sk_sp<{rc.CppName}> __sp{index} = sk_ref_sp(*{c});");
                ip.CppArg = $"__sp{index}";
                ip.CppPost.Add($"*{c} = __sp{index}.release();");
                ip.RawParams.Add(("nint*", name));
                ip.PubType = rc.CsFullName + "?";
                ip.PubModifier = "ref";
                ip.CsPre.Add($"nint __o{index} = {Rt}.SkObject.HandleOrNull({name});");
                ip.RawArgs.Add($"&__o{index}");
                ip.CsPost.Add($"global::System.GC.KeepAlive({name});");
                ip.CsPost.Add($"{name} = {rc.CsFullName}.{(rc.Kind == ClassKind.Interned ? "Intern" : "Adopt")}(__o{index});");
                ip.Alloc = "wrapper";
                return ip;
            }
            case TLRef { Elem: TTemplate t } r when !r.ConstElem && t.Kind is "vector" or "string":
                throw new UnsupportedException($"non-const reference to {t.Cpp}");
            case TPtr ptr:
                Pointer(plan, ptr, name, c);
                break;
            case TArray arr:
                FixedArray(plan, arr, name, c);
                break;
            case TTemplate t:
                Template(plan, t, name, c);
                break;
            case TDuration d:
                plan.CParams.Add(("int64_t", c));
                plan.CppArg = $"{d.Cpp}({c})";
                plan.RawParams.Add(("long", name));
                plan.PubType = "global::System.TimeSpan";
                plan.RawArgs.Add(d.FromTimeSpan(name));
                break;
            case TUnsupported u:
                throw new UnsupportedException(u.Reason);
            default:
                throw new UnsupportedException("parameter type " + type.Cpp);
        }
        ApplyDefault(plan, type, defaultExpr);
        return plan;
    }

    static void PrimValue(ParamPlan plan, TPrim p, string name, string c)
    {
        if (p.IsBool)
        {
            plan.CParams.Add(("uint8_t", c));
            plan.CppArg = $"{c} != 0";
            plan.RawParams.Add(("byte", name));
            plan.PubType = "bool";
            plan.RawArgs.Add($"{name} ? (byte)1 : (byte)0");
            return;
        }
        plan.CParams.Add((p.CAbi, c));
        plan.CppArg = p.Typedef is "char16_t" or "char32_t" || p.NeedsCast ? $"static_cast<{p.Typedef}>({c})" : c;
        plan.RawParams.Add((p.CsRaw, name));
        plan.PubType = p.CsPublic;
        plan.RawArgs.Add(p.IsSkColor ? $"{name}.Value" : name);
    }

    static bool IsSkString(ClassModel cls) => cls.CppName == "SkString";

    static void SkStringParam(ParamPlan plan, string name, string c)
    {
        plan.CParams.Add(("const char*", c));
        plan.CParams.Add(("size_t", c + "_n"));
        plan.CppArg = $"SkString({c}, {c}_n)";
        Utf8Span(plan, name);
    }

    static void ClassByValue(ParamPlan plan, ClassModel cls, string name, string c)
    {
        RequireBound(cls);
        if (IsSkString(cls))
        {
            SkStringParam(plan, name, c);
            return;
        }
        switch (cls.Kind)
        {
            case ClassKind.Blittable:
                plan.CParams.Add(($"const {cls.CppName}*", c));
                plan.CppArg = $"*{c}";
                plan.RawParams.Add(($"{CsStruct(cls)}*", name));
                plan.PubType = CsStruct(cls);
                plan.PubModifier = "in";
                plan.CsFixed.Add($"fixed ({CsStruct(cls)}* __p{plan.Index} = &{name})");
                plan.RawArgs.Add($"__p{plan.Index}");
                break;
            case ClassKind.Mirror:
                plan.CParams.Add(($"const {Twin(cls)}*", c));
                plan.CppArg = $"nskia::from_twin(*{c})";
                plan.RawParams.Add(($"{CsTwin(cls)}*", name));
                plan.PubType = CsStruct(cls);
                plan.PubModifier = "in";
                plan.CsPre.Add($"var __t{plan.Index} = {name}.ToTwin();");
                plan.RawArgs.Add($"&__t{plan.Index}");
                plan.CsPost.Add($"{name}.KeepAlive();");
                break;
            case ClassKind.ValueClass:
                plan.CParams.Add(($"const {cls.CppName}*", c));
                plan.CppArg = $"*{c}";
                plan.RawParams.Add(("nint", name));
                plan.PubType = cls.CsFullName;
                plan.RawArgs.Add(WrapperHandle(name, false));
                plan.CsPost.Add($"global::System.GC.KeepAlive({name});");
                plan.IsWrapper = true;
                break;
            default:
                throw new UnsupportedException($"{cls.CppName} passed by value");
        }
    }

    static void ClassByRef(ParamPlan plan, ClassModel cls, bool isConst, string name, string c)
    {
        RequireBound(cls);
        if (IsSkString(cls) && isConst)
        {
            SkStringParam(plan, name, c);
            return;
        }
        switch (cls.Kind)
        {
            case ClassKind.Blittable:
                plan.CParams.Add(((isConst ? "const " : "") + cls.CppName + "*", c));
                plan.CppArg = $"*{c}";
                plan.RawParams.Add(($"{CsStruct(cls)}*", name));
                plan.PubType = CsStruct(cls);
                plan.PubModifier = isConst ? "in" : "ref";
                plan.CsFixed.Add($"fixed ({CsStruct(cls)}* __p{plan.Index} = &{name})");
                plan.RawArgs.Add($"__p{plan.Index}");
                break;
            case ClassKind.Mirror when isConst:
                ClassByValue(plan, cls, name, c);
                break;
            case ClassKind.Mirror:
                MirrorOut(plan, cls, name, c, refParam: true);
                break;
            default:
                plan.CParams.Add(((isConst ? "const " : "") + cls.CppName + "*", c));
                plan.CppArg = $"*{c}";
                plan.RawParams.Add(("nint", name));
                plan.PubType = cls.CsFullName;
                plan.RawArgs.Add(WrapperHandle(name, false));
                plan.CsPost.Add($"global::System.GC.KeepAlive({name});");
                plan.IsWrapper = true;
                break;
        }
    }

    static void MirrorOut(ParamPlan plan, ClassModel cls, string name, string c, bool refParam)
    {
        plan.CParams.Add(($"{Twin(cls)}*", c));
        plan.CppPre.Add($"{cls.CppName} __m{plan.Index};");
        plan.CppArg = refParam ? $"__m{plan.Index}" : $"&__m{plan.Index}";
        plan.CppPost.Add($"if ({c}) nskia::to_twin(__m{plan.Index}, {c});");
        plan.RawParams.Add(($"{CsTwin(cls)}*", name));
        plan.PubType = CsStruct(cls);
        plan.PubModifier = "out";
        plan.CsPre.Add($"{CsTwin(cls)} __t{plan.Index} = default;");
        plan.RawArgs.Add($"&__t{plan.Index}");
        plan.CsAfter.Add($"{name} = {CsStruct(cls)}.FromTwin(in __t{plan.Index});");
        plan.RawOmitArgs = refParam ? null : ["null"];
    }

    static void Pointer(ParamPlan plan, TPtr ptr, string name, string c)
    {
        var elem = ptr.Elem;
        var cst = ptr.ConstElem ? "const " : "";
        switch (elem)
        {
            case TTemplate { Kind: "sk_sp", Arg0: TClass { Class: { IsRefCounted: true } spc } } when !ptr.ConstElem:
                // sk_sp<T>* result parameter: the callee stores a reference, which C# adopts.
                RequireBound(spc);
                plan.CParams.Add(($"{spc.CppName}**", c));
                plan.CppPre.Add($"sk_sp<{spc.CppName}> __sp{plan.Index};");
                plan.CppArg = $"{c} ? &__sp{plan.Index} : nullptr";
                plan.CppPost.Add($"if ({c}) *{c} = __sp{plan.Index}.release();");
                plan.RawParams.Add(("nint*", name));
                plan.PubType = spc.CsFullName + "?";
                plan.PubModifier = "out";
                plan.CsPre.Add($"nint __o{plan.Index} = 0;");
                plan.RawArgs.Add($"&__o{plan.Index}");
                plan.CsPost.Add($"{name} = {spc.CsFullName}.{(spc.Kind == ClassKind.Interned ? "Intern" : "Adopt")}(__o{plan.Index});");
                plan.Alloc = "wrapper";
                return;
            case TPtr { Elem: TClass { Class: { IsRefCounted: true } rc }, ConstElem: false } when !ptr.ConstElem:
                // T** out parameter of a ref-counted type: the callee stores a new reference (asColorFilter).
                RequireBound(rc);
                plan.CParams.Add(($"{rc.CppName}**", c));
                plan.CppArg = c;
                plan.RawParams.Add(("nint*", name));
                plan.PubType = rc.CsFullName + "?";
                plan.PubModifier = "out";
                plan.CsPre.Add($"nint __o{plan.Index} = 0;");
                plan.RawArgs.Add($"&__o{plan.Index}");
                plan.CsPost.Add($"{name} = {rc.CsFullName}.{(rc.Kind == ClassKind.Interned ? "Intern" : "Adopt")}(__o{plan.Index});");
                plan.Alloc = "wrapper";
                return;
            case TPtr { Elem: TVoid } inner:
                // An array of opaque pointers (per-plane contexts), or one the callee fills (a drawable): nint values.
                plan.CParams.Add(($"{(inner.ConstElem ? "const " : "")}void*{(ptr.ConstElem ? " const" : "")}*", c));
                plan.CppArg = c;
                plan.RawParams.Add(("nint*", name));
                plan.PubType = ptr.ConstElem ? "global::System.ReadOnlySpan<nint>" : "global::System.Span<nint>";
                plan.CsFixed.Add($"fixed (nint* __p{plan.Index} = {name})");
                plan.RawArgs.Add($"__p{plan.Index}");
                plan.RawOmitArgs = ["null"];
                return;
            case TTemplate { Kind: "vector" or "tarray" } vt when !ptr.ConstElem && IsElementBlittable(vt.Arg0):
            {
                // std::vector<T>* and TArray<T>* results: filled in a local container, returned as an array.
                var cs = CsElem(vt.Arg0);
                plan.CParams.Add(("nskia_vector**", c));
                plan.CppPre.Add($"{(vt.Kind == "vector" ? $"std::vector<{vt.Arg0.Cpp}>" : vt.Cpp)} __v{plan.Index};");
                plan.CppArg = $"&__v{plan.Index}";
                plan.CppPost.Add($"if ({c}) *{c} = nskia::make_vector(__v{plan.Index});");
                plan.RawParams.Add(("nint*", name));
                plan.PubType = cs + "[]";
                plan.PubModifier = "out";
                plan.CsPre.Add($"nint __vr{plan.Index} = 0;");
                plan.RawArgs.Add($"&__vr{plan.Index}");
                plan.CsPost.Add($"{name} = {Rt}.NativeVector.Take<{cs}>(__vr{plan.Index});");
                plan.Alloc = "array";
                return;
            }
            case TPrim { IsChar: true } when ptr.ConstElem:
                plan.CParams.Add(("const char*", c));
                plan.CppArg = c;
                plan.RawParams.Add(("byte*", name));
                plan.PubType = "string?";
                plan.IsCString = true;
                plan.CsPre.Add($"using var __s{plan.Index} = new {Rt}.Utf8Arg({name}, stackalloc byte[{Rt}.Utf8Arg.StackSize]);");
                plan.CsFixed.Add($"fixed (byte* __p{plan.Index} = __s{plan.Index}.Bytes)");
                plan.RawArgs.Add($"{name} is null ? null : __p{plan.Index}");
                plan.RawOmitArgs = ["null"];
                plan.Alloc = "none";
                return;
            case TVoid:
                plan.CParams.Add(($"{cst}void*", c));
                plan.CppArg = c;
                plan.RawParams.Add(("void*", name));
                plan.PubType = "nint";
                plan.RawArgs.Add($"(void*){name}");
                plan.RawOmitArgs = ["null"];
                return;
            case TOpaque o:
                plan.CParams.Add(($"{cst}{o.Name}*", c));
                plan.CppArg = c;
                plan.RawParams.Add(("nint", name));
                plan.PubType = "nint";
                plan.RawArgs.Add(name);
                plan.RawOmitArgs = ["0"];
                return;
            case TPrim { IsBool: true } when !ptr.ConstElem:
                plan.CParams.Add(("bool*", c));
                plan.CppArg = c;
                plan.RawParams.Add(("bool*", name));
                plan.PubType = "bool";
                plan.PubModifier = "ref";
                plan.CsFixed.Add($"fixed (bool* __p{plan.Index} = &{name})");
                plan.RawArgs.Add($"__p{plan.Index}");
                plan.RawOmitArgs = ["null"];
                return;
            case TClass { Class: var cls } when cls.Kind == ClassKind.Blittable:
                RequireBound(cls);
                plan.CParams.Add(($"{cst}{cls.CppName}*", c));
                plan.CppArg = c;
                plan.RawParams.Add(($"{CsStruct(cls)}*", name));
                if (ptr.ConstElem)
                {
                    plan.PubType = CsStruct(cls) + "?";
                    plan.CsPre.Add($"var __v{plan.Index} = {name}.GetValueOrDefault();");
                    plan.RawArgs.Add($"{name}.HasValue ? &__v{plan.Index} : null");
                }
                else
                {
                    plan.PubType = CsStruct(cls);
                    plan.PubModifier = "ref";
                    plan.CsFixed.Add($"fixed ({CsStruct(cls)}* __p{plan.Index} = &{name})");
                    plan.RawArgs.Add($"__p{plan.Index}");
                }
                plan.RawOmitArgs = ["null"];
                return;
            case TClass { Class: var cls } when cls.Kind == ClassKind.Mirror:
                RequireBound(cls);
                if (ptr.ConstElem)
                {
                    plan.CParams.Add(($"const {Twin(cls)}*", c));
                    plan.CppPre.Add($"std::optional<{cls.CppName}> __m{plan.Index}; if ({c}) __m{plan.Index}.emplace(nskia::from_twin(*{c}));");
                    plan.CppArg = $"__m{plan.Index} ? &*__m{plan.Index} : nullptr";
                    plan.RawParams.Add(($"{CsTwin(cls)}*", name));
                    plan.PubType = CsStruct(cls) + "?";
                    plan.CsPre.Add($"var __t{plan.Index} = {name}.HasValue ? {name}.GetValueOrDefault().ToTwin() : default;");
                    plan.RawArgs.Add($"{name}.HasValue ? &__t{plan.Index} : null");
                    plan.CsPost.Add($"{name}?.KeepAlive();");
                    plan.RawOmitArgs = ["null"];
                }
                else MirrorOut(plan, cls, name, c, refParam: false);
                return;
            case TClass { Class: var cls }:
                RequireBound(cls);
                if (!cls.IsObject) throw new UnsupportedException("pointer to " + cls.CppName);
                plan.CParams.Add(($"{cst}{cls.CppName}*", c));
                plan.CppArg = c;
                plan.RawParams.Add(("nint", name));
                plan.PubType = cls.CsFullName + "?";
                plan.RawArgs.Add(WrapperHandle(name, true));
                plan.CsPost.Add($"global::System.GC.KeepAlive({name});");
                plan.RawOmitArgs = ["0"];
                plan.IsWrapper = true;
                return;
            case TPrim or TEnum:
                plan.CParams.Add(($"{cst}{CElem(elem)}*", c));
                plan.CppArg = c;
                plan.RawParams.Add(($"{CsElem(elem)}*", name));
                if (ptr.ConstElem)
                {
                    plan.PubType = $"global::System.ReadOnlySpan<{CsElem(elem)}>";
                    plan.CsFixed.Add($"fixed ({CsElem(elem)}* __p{plan.Index} = {name})");
                }
                else
                {
                    plan.PubType = CsElem(elem);
                    plan.PubModifier = "ref";
                    plan.CsFixed.Add($"fixed ({CsElem(elem)}* __p{plan.Index} = &{name})");
                }
                plan.RawArgs.Add($"__p{plan.Index}");
                plan.RawOmitArgs = ["null"];
                return;
            case TPtr { Elem: TClass { Class: var inner } } when inner.IsObject && ptr.ConstElem:
                plan.CParams.Add(($"{inner.CppName}* const*", c));
                plan.CppArg = c;
                plan.RawParams.Add(("nint*", name));
                plan.PubType = $"global::System.ReadOnlySpan<nint>";
                plan.CsFixed.Add($"fixed (nint* __p{plan.Index} = {name})");
                plan.RawArgs.Add($"__p{plan.Index}");
                return;
            default:
                throw new UnsupportedException("pointer to " + elem.Cpp);
        }
    }

    static void FixedArray(ParamPlan plan, TArray arr, string name, string c)
    {
        if (!IsElementBlittable(arr.Elem)) throw new UnsupportedException($"array of {arr.Elem.Cpp}");
        var cs = CsElem(arr.Elem);
        plan.CParams.Add(((arr.ConstElem ? "const " : "") + CElem(arr.Elem) + "*", c));
        plan.CppArg = c;
        plan.RawParams.Add(($"{cs}*", name));
        plan.PubType = arr.ConstElem ? $"global::System.ReadOnlySpan<{cs}>" : $"global::System.Span<{cs}>";
        plan.CsPre.Add($"if ({name}.Length < {arr.Size}) throw new global::System.ArgumentException(\"Expected at least {arr.Size} elements.\", nameof({name}));");
        plan.FixedArraySize = arr.Size;
        plan.CsFixed.Add($"fixed ({cs}* __p{plan.Index} = {name})");
        plan.RawArgs.Add($"__p{plan.Index}");
    }

    static void Template(ParamPlan plan, TTemplate t, string name, string c)
    {
        switch (t.Kind)
        {
            case "sk_sp":
            {
                if (t.Arg0 is not TClass { Class: var cls } || !cls.IsRefCounted) throw new UnsupportedException("sk_sp of " + t.Arg0.Cpp);
                RequireBound(cls);
                var cst = t.ArgConst[0] ? "const " : "";
                plan.CParams.Add(($"{cst}{cls.CppName}*", c));
                plan.CppArg = $"sk_ref_sp({c})";
                plan.RawParams.Add(("nint", name));
                plan.PubType = cls.CsFullName + "?";
                plan.RawArgs.Add(WrapperHandle(name, true));
                plan.CsPost.Add($"global::System.GC.KeepAlive({name});");
                plan.RawOmitArgs = ["0"];
                plan.IsWrapper = true;
                return;
            }
            case "unique_ptr":
            {
                if (t.Arg0 is not TClass { Class: var cls } || !cls.IsObject || cls.IsRefCounted || !cls.HasPublicDestructor)
                    throw new UnsupportedException("unique_ptr of " + t.Arg0.Cpp);
                RequireBound(cls);
                plan.CParams.Add(($"{cls.CppName}*", c));
                plan.CppArg = $"std::unique_ptr<{cls.CppName}>({c})";
                plan.RawParams.Add(("nint", name));
                plan.PubType = cls.CsFullName + "?";
                plan.RawArgs.Add(WrapperHandle(name, true));
                plan.CsPost.Add($"{name}?.MarkConsumed();");
                plan.RawOmitArgs = ["0"];
                plan.Consumes = true;
                plan.IsWrapper = true;
                return;
            }
            case "span":
            case "vector":
            {
                var elem = t.Arg0;
                var isConst = t.ArgConst[0] || t.Kind == "vector";
                var cppT = t.Kind == "span" ? t.Cpp : $"std::vector<{elem.Cpp}>";
                if (t.Extent is { } extent)
                    plan.CsPre.Add($"if ({name}.Length != {extent}) throw new global::System.ArgumentException(\"Expected {extent} elements.\", nameof({name}));");
                if (elem is TTemplate { Kind: "span", Arg0: TTemplate { Kind: "sk_sp", Arg0: TClass { Class: { IsRefCounted: true } ic } } } && isConst && t.Kind == "span")
                {
                    // A span of spans of ref-counted objects (PrecompileChildOptions): arrays of wrappers, flattened
                    // into one handle array and one length array.
                    RequireBound(ic);
                    plan.CParams.Add(($"{ic.CppName}* const*", c));
                    plan.CParams.Add(("const size_t*", c + "_lens"));
                    plan.CParams.Add(("size_t", c + "_n"));
                    plan.CppPre.Add($"std::vector<nskia::sp_array<{ic.CppName}>> __a{plan.Index}; std::vector<SkSpan<const sk_sp<{ic.CppName}>>> __s{plan.Index}; " +
                                    $"for (size_t __i = 0, __o = 0; __i < {c}_n; __o += {c}_lens[__i++]) __a{plan.Index}.emplace_back({c} + __o, {c}_lens[__i]); " +
                                    $"for (auto& __e : __a{plan.Index}) __s{plan.Index}.emplace_back(__e.data(), __e.size());");
                    plan.CppArg = $"SkSpan<const SkSpan<const sk_sp<{ic.CppName}>>>(__s{plan.Index})";
                    plan.RawParams.Add(("nint*", name));
                    plan.RawParams.Add(("nuint*", name + "Lengths"));
                    plan.RawParams.Add(("nuint", name + "Length"));
                    plan.PubType = $"global::System.ReadOnlySpan<{ic.CsFullName}[]>";
                    plan.CsPre.Add($"var __total{plan.Index} = 0; foreach (var __e in {name}) __total{plan.Index} += __e.Length;");
                    plan.CsPre.Add($"var __h{plan.Index} = new nint[__total{plan.Index}]; var __l{plan.Index} = new nuint[{name}.Length];");
                    plan.CsPre.Add($"for (int __i = 0, __o = 0; __i < {name}.Length; __i++) {{ __l{plan.Index}[__i] = (nuint){name}[__i].Length; foreach (var __w in {name}[__i]) __h{plan.Index}[__o++] = {Rt}.SkObject.HandleOrNull(__w); }}");
                    plan.CsFixed.Add($"fixed (nint* __p{plan.Index} = __h{plan.Index})");
                    plan.CsFixed.Add($"fixed (nuint* __pl{plan.Index} = __l{plan.Index})");
                    plan.RawArgs.Add($"__p{plan.Index}");
                    plan.RawArgs.Add($"__pl{plan.Index}");
                    plan.RawArgs.Add($"(nuint){name}.Length");
                    plan.RawOmitArgs = ["null", "null", "0"];
                    plan.CsPost.Add($"foreach (var __e in {name}) foreach (var __w in __e) global::System.GC.KeepAlive(__w);");
                    plan.Alloc = "array";
                    return;
                }
                if (elem is TTemplate { Kind: "pair", Args: [TTemplate { Kind: "sk_sp", Arg0: TClass { Class: { IsRefCounted: true } fc } }, TTemplate { Kind: "sk_sp", Arg0: TClass { Class: { IsRefCounted: true } pc2 } }] } && isConst)
                {
                    // A span of pairs of ref-counted objects: two handle arrays.
                    RequireBound(fc);
                    RequireBound(pc2);
                    plan.CParams.Add(($"{fc.CppName}* const*", c + "_first"));
                    plan.CParams.Add(($"{pc2.CppName}* const*", c + "_second"));
                    plan.CParams.Add(("size_t", c + "_n"));
                    plan.CppPre.Add($"std::vector<std::pair<sk_sp<{fc.CppName}>, sk_sp<{pc2.CppName}>>> __v{plan.Index}; for (size_t __i = 0; __i < {c}_n; ++__i) __v{plan.Index}.emplace_back(sk_ref_sp({c}_first[__i]), sk_ref_sp({c}_second[__i]));");
                    plan.CppArg = t.Kind == "span" ? $"{cppT}(__v{plan.Index})" : $"__v{plan.Index}";
                    plan.RawParams.Add(("nint*", name + "First"));
                    plan.RawParams.Add(("nint*", name + "Second"));
                    plan.RawParams.Add(("nuint", name + "Length"));
                    plan.PubType = $"global::System.ReadOnlySpan<({fc.CsFullName}? First, {pc2.CsFullName}? Second)>";
                    plan.CsPre.Add($"var __f{plan.Index} = new nint[{name}.Length]; var __g{plan.Index} = new nint[{name}.Length];");
                    plan.CsPre.Add($"for (var __i = 0; __i < {name}.Length; __i++) {{ __f{plan.Index}[__i] = {Rt}.SkObject.HandleOrNull({name}[__i].First); __g{plan.Index}[__i] = {Rt}.SkObject.HandleOrNull({name}[__i].Second); }}");
                    plan.CsFixed.Add($"fixed (nint* __pf{plan.Index} = __f{plan.Index})");
                    plan.CsFixed.Add($"fixed (nint* __pg{plan.Index} = __g{plan.Index})");
                    plan.RawArgs.Add($"__pf{plan.Index}");
                    plan.RawArgs.Add($"__pg{plan.Index}");
                    plan.RawArgs.Add($"(nuint){name}.Length");
                    plan.CsPost.Add($"foreach (var __e in {name}) {{ global::System.GC.KeepAlive(__e.First); global::System.GC.KeepAlive(__e.Second); }}");
                    plan.Alloc = "array";
                    return;
                }
                if (elem is TClass { Class: { Kind: ClassKind.Mirror } mc } && isConst)
                {
                    // Mirror structs (SkColorInfo): their twins, converted into a native array for the call.
                    RequireBound(mc);
                    plan.CParams.Add(($"const {Twin(mc)}*", c));
                    plan.CParams.Add(("size_t", c + "_n"));
                    plan.CppPre.Add($"std::vector<{mc.CppName}> __m{plan.Index}; __m{plan.Index}.reserve({c}_n); for (size_t __i = 0; __i < {c}_n; ++__i) __m{plan.Index}.push_back(nskia::from_twin({c}[__i]));");
                    plan.CppArg = t.Kind == "span" ? $"{cppT}(__m{plan.Index})" : $"__m{plan.Index}";
                    plan.RawParams.Add(($"{CsTwin(mc)}*", name));
                    plan.RawParams.Add(("nuint", name + "Length"));
                    plan.PubType = $"global::System.ReadOnlySpan<{CsStruct(mc)}>";
                    plan.CsPre.Add($"var __tw{plan.Index} = new {CsTwin(mc)}[{name}.Length];");
                    plan.CsPre.Add($"for (var __i = 0; __i < {name}.Length; __i++) __tw{plan.Index}[__i] = {name}[__i].ToTwin();");
                    plan.CsFixed.Add($"fixed ({CsTwin(mc)}* __p{plan.Index} = __tw{plan.Index})");
                    plan.RawArgs.Add($"__p{plan.Index}");
                    plan.RawArgs.Add($"(nuint){name}.Length");
                    plan.CsPost.Add($"foreach (var __e in {name}) __e.KeepAlive();");
                    plan.Alloc = "array";
                    return;
                }
                if (IsElementBlittable(elem))
                {
                    var cs = CsElem(elem);
                    plan.CParams.Add(((isConst ? "const " : "") + CElem(elem) + "*", c));
                    plan.CParams.Add(("size_t", c + "_n"));
                    plan.CppArg = t.Kind == "span" ? $"{cppT}({c}, {c}_n)" : $"{cppT}({c}, {c} + {c}_n)";
                    plan.RawParams.Add(($"{cs}*", name));
                    plan.RawParams.Add(("nuint", name + "Length"));
                    plan.PubType = isConst ? $"global::System.ReadOnlySpan<{cs}>" : $"global::System.Span<{cs}>";
                    plan.CsFixed.Add($"fixed ({cs}* __p{plan.Index} = {name})");
                    plan.RawArgs.Add($"__p{plan.Index}");
                    plan.RawArgs.Add($"(nuint){name}.Length");
                    plan.RawOmitArgs = ["null", "0"];
                    return;
                }
                if (elem is TClass { Class.CppName: "SkString" } || elem is TTemplate { Kind: "string" })
                {
                    var strType = elem.Cpp;
                    plan.CParams.Add(("const char* const*", c));
                    plan.CParams.Add(("size_t", c + "_n"));
                    plan.CppPre.Add($"auto __v{plan.Index} = nskia::string_vector<{strType}>({c}, {c}_n);");
                    plan.CppArg = t.Kind == "span" ? $"{cppT}(__v{plan.Index})" : $"__v{plan.Index}";
                    plan.RawParams.Add(("byte**", name));
                    plan.RawParams.Add(("nuint", name + "Length"));
                    plan.PubType = "global::System.ReadOnlySpan<string>";
                    plan.CsPre.Add($"using var __sa{plan.Index} = new {Rt}.Utf8StringArray({name});");
                    plan.RawArgs.Add($"__sa{plan.Index}.Pointers");
                    plan.RawArgs.Add($"(nuint){name}.Length");
                    plan.Alloc = "string";
                    return;
                }
                if (elem is TTemplate { Kind: "sk_sp", Arg0: TClass { Class: var sc } } && sc.IsRefCounted)
                {
                    RequireBound(sc);
                    plan.CParams.Add(($"{sc.CppName}* const*", c));
                    plan.CParams.Add(("size_t", c + "_n"));
                    plan.CppPre.Add($"nskia::sp_array<{sc.CppName}> __a{plan.Index}({c}, {c}_n);");
                    plan.CppArg = t.Kind == "span" ? $"{cppT}(__a{plan.Index}.data(), __a{plan.Index}.size())" : $"__a{plan.Index}.vector()";
                    WrapperArray(plan, sc, name);
                    return;
                }
                if (elem is TClass { Class: { Kind: ClassKind.ValueClass, IsCopyable: true } vc } && vc.CppName != "SkString" && (isConst || t.Kind == "span"))
                {
                    // Copies of the wrapped objects; the callee sees a span or vector of its own.
                    RequireBound(vc);
                    plan.CParams.Add(($"const {vc.CppName}* const*", c));
                    plan.CParams.Add(("size_t", c + "_n"));
                    plan.CppPre.Add($"auto __v{plan.Index} = nskia::copy_array<{vc.CppName}>({c}, {c}_n);");
                    plan.CppArg = t.Kind == "span" ? $"{cppT}(__v{plan.Index})" : $"std::move(__v{plan.Index})";
                    WrapperArray(plan, vc, name);
                    plan.CsPre.Insert(1, $"foreach (var __e in {name}) global::System.ArgumentNullException.ThrowIfNull(__e, nameof({name}));");
                    plan.IsCopiedWrapperSpan = true;
                    return;
                }
                if (elem is TPtr { Elem: TClass { Class: var pc } } && pc.IsObject)
                {
                    RequireBound(pc);
                    plan.CParams.Add(($"{pc.CppName}* const*", c));
                    plan.CParams.Add(("size_t", c + "_n"));
                    plan.CppArg = t.Kind == "span" ? $"{cppT}(const_cast<{elem.Cpp}*>({c}), {c}_n)" : $"{cppT}({c}, {c} + {c}_n)";
                    WrapperArray(plan, pc, name);
                    return;
                }
                throw new UnsupportedException($"{t.Kind} of {elem.Cpp}");
            }
            case "string_view":
            case "string":
                plan.CParams.Add(("const char*", c));
                plan.CParams.Add(("size_t", c + "_n"));
                plan.CppArg = t.Kind == "string" ? $"std::string({c}, {c}_n)" : $"std::string_view({c}, {c}_n)";
                Utf8Span(plan, name);
                return;
            case "u16string":
                plan.CParams.Add(("const char16_t*", c));
                plan.CParams.Add(("size_t", c + "_n"));
                plan.CppArg = $"std::u16string({c}, {c}_n)";
                plan.RawParams.Add(("char*", name));
                plan.RawParams.Add(("nuint", name + "Length"));
                plan.PubType = "global::System.ReadOnlySpan<char>";
                plan.CsFixed.Add($"fixed (char* __p{plan.Index} = {name})");
                plan.RawArgs.Add($"__p{plan.Index}");
                plan.RawArgs.Add($"(nuint){name}.Length");
                return;
            case "svgprop" when IsElementBlittable(t.Arg0):
            {
                // An SVG attribute: a value, or null for unspecified (inherited where the attribute inherits).
                var cs = CsElem(t.Arg0);
                plan.CParams.Add(($"const {CElem(t.Arg0)}*", c));
                plan.CppArg = $"{c} ? {t.Cpp}(*{c}) : {t.Cpp}()";
                plan.RawParams.Add(($"{cs}*", name));
                plan.PubType = cs + "?";
                plan.CsPre.Add($"var __v{plan.Index} = {name}.GetValueOrDefault();");
                plan.RawArgs.Add($"{name}.HasValue ? &__v{plan.Index} : null");
                plan.RawOmitArgs = ["null"];
                return;
            }
            case "svgprop" when t.Arg0 is TClass { Class: { Kind: ClassKind.ValueClass or ClassKind.Owned, IsCopyable: true } pc }:
                RequireBound(pc);
                plan.CParams.Add(($"const {pc.CppName}*", c));
                plan.CppArg = $"{c} ? {t.Cpp}(*{c}) : {t.Cpp}()";
                plan.RawParams.Add(("nint", name));
                plan.PubType = pc.CsFullName + "?";
                plan.RawArgs.Add(WrapperHandle(name, true));
                plan.CsPost.Add($"global::System.GC.KeepAlive({name});");
                plan.RawOmitArgs = ["0"];
                plan.IsWrapper = true;
                return;
            case "sk_cfp" or "gr_cp":
            {
                // A Core Foundation or COM smart pointer: a handle (nint) that the callee retains.
                var elem = t.Arg0 is TPtr p0 ? p0.Cpp : t.Arg0.Cpp + "*";
                plan.CParams.Add(("const void*", c));
                plan.CppArg = t.Kind == "sk_cfp"
                    ? $"sk_ret_cfp(static_cast<{elem}>({c}))"
                    : $"gr_cp<{t.Arg0.Cpp}>(GrSafeComAddRef(static_cast<{elem}>(const_cast<void*>({c}))))";
                plan.RawParams.Add(("nint", name));
                plan.PubType = "nint";
                plan.RawArgs.Add(name);
                plan.RawOmitArgs = ["0"];
                return;
            }
            case "optional" when t.Arg0 is TDuration d:
                plan.CParams.Add(("const int64_t*", c));
                plan.CppArg = $"{c} ? std::optional<{d.Cpp}>({d.Cpp}(*{c})) : std::nullopt";
                plan.RawParams.Add(("long*", name));
                plan.PubType = "global::System.TimeSpan?";
                plan.CsPre.Add($"var __v{plan.Index} = {name} is {{ }} __d{plan.Index} ? {d.FromTimeSpan($"__d{plan.Index}")} : 0L;");
                plan.RawArgs.Add($"{name}.HasValue ? &__v{plan.Index} : null");
                plan.RawOmitArgs = ["null"];
                return;
            case "optional" when t.Arg0 is TPrim { IsBool: true }:
                plan.CParams.Add(("int8_t", c));
                plan.CppArg = $"{c} < 0 ? std::optional<bool>() : std::optional<bool>({c} != 0)";
                plan.RawParams.Add(("sbyte", name));
                plan.PubType = "bool?";
                plan.RawArgs.Add($"{name} is {{ }} __b{plan.Index} ? (__b{plan.Index} ? (sbyte)1 : (sbyte)0) : (sbyte)-1");
                plan.RawOmitArgs = ["-1"];
                return;
            case "optional" when t.Arg0 is TClass { Class: { Kind: ClassKind.ValueClass or ClassKind.Owned, IsCopyable: true } oc }:
                RequireBound(oc);
                plan.CParams.Add(($"const {oc.CppName}*", c));
                plan.CppArg = $"{c} ? std::optional<{oc.CppName}>(*{c}) : std::nullopt";
                plan.RawParams.Add(("nint", name));
                plan.PubType = oc.CsFullName + "?";
                plan.RawArgs.Add(WrapperHandle(name, true));
                plan.CsPost.Add($"global::System.GC.KeepAlive({name});");
                plan.RawOmitArgs = ["0"];
                plan.IsWrapper = true;
                return;
            case "optional":
            {
                var elem = t.Arg0;
                if (!IsElementBlittable(elem)) throw new UnsupportedException("optional of " + elem.Cpp);
                var cs = CsElem(elem);
                plan.CParams.Add(($"const {CElem(elem)}*", c));
                plan.CppArg = $"{c} ? std::optional<{elem.Cpp}>(*{c}) : std::nullopt";
                plan.RawParams.Add(($"{cs}*", name));
                plan.PubType = cs + "?";
                plan.CsPre.Add($"var __v{plan.Index} = {name}.GetValueOrDefault();");
                plan.RawArgs.Add($"{name}.HasValue ? &__v{plan.Index} : null");
                plan.RawOmitArgs = ["null"];
                return;
            }
            default:
                throw new UnsupportedException($"{t.Kind} parameter");
        }
    }

    static void WrapperArray(ParamPlan plan, ClassModel elemClass, string name)
    {
        plan.RawParams.Add(("nint*", name));
        plan.RawParams.Add(("nuint", name + "Length"));
        plan.PubType = $"global::System.ReadOnlySpan<{elemClass.CsFullName}>";
        plan.CsPre.Add($"scoped global::System.Span<nint> __h{plan.Index} = {name}.Length <= {Rt}.HandleArray.StackCount ? stackalloc nint[{name}.Length] : new nint[{name}.Length];");
        plan.CsPre.Add($"for (var __i = 0; __i < {name}.Length; __i++) __h{plan.Index}[__i] = {Rt}.SkObject.HandleOrNull({name}[__i]);");
        plan.CsFixed.Add($"fixed (nint* __p{plan.Index} = __h{plan.Index})");
        plan.RawArgs.Add($"__p{plan.Index}");
        plan.RawArgs.Add($"(nuint){name}.Length");
        plan.CsPost.Add($"foreach (var __e in {name}) global::System.GC.KeepAlive(__e);");
    }

    static void Utf8Span(ParamPlan plan, string name)
    {
        plan.RawParams.Add(("byte*", name));
        plan.RawParams.Add(("nuint", name + "Length"));
        plan.PubType = "string?";
        plan.CsPre.Add($"using var __s{plan.Index} = new {Rt}.Utf8Arg({name}, stackalloc byte[{Rt}.Utf8Arg.StackSize]);");
        plan.CsFixed.Add($"fixed (byte* __p{plan.Index} = __s{plan.Index}.Bytes)");
        plan.RawArgs.Add($"__p{plan.Index}");
        plan.RawArgs.Add($"__s{plan.Index}.Length");
        plan.IsCString = false;
        plan.IsUtf8Pair = true;
    }

    /// <summary>(sk_sp&lt;T&gt;* items, size_t count): an array of references, passed from a span of wrappers.</summary>
    public static ParamPlan SpArrayPair(ClassModel elem, string cppName, int index, TPrim countType)
    {
        RequireBound(elem);
        var name = Naming.Param(cppName, index);
        var c = "p" + index;
        var plan = new ParamPlan { Name = name, Index = index };
        plan.CParams.Add(($"{elem.CppName}* const*", c));
        plan.CParams.Add(("size_t", c + "_n"));
        plan.CppPre.Add($"nskia::sp_array<{elem.CppName}> __a{index}({c}, {c}_n);");
        plan.CppArg = $"const_cast<sk_sp<{elem.CppName}>*>(__a{index}.data()), static_cast<{countType.Cpp}>({c}_n)";
        WrapperArray(plan, elem, name);
        return plan;
    }

    /// <summary>A (const char* array[], count) pair: a span of strings, copied to NUL-terminated UTF-8 for the call.</summary>
    public static ParamPlan CStringArrayPair(string cppName, int index, TPrim countType, bool countFirst = false)
    {
        var name = Naming.Param(cppName, index);
        var c = "p" + index;
        var plan = new ParamPlan { Name = name, Index = index };
        plan.CParams.Add(("const char**", c));
        plan.CParams.Add(("size_t", c + "_n"));
        plan.CppArg = countFirst ? $"static_cast<{countType.Cpp}>({c}_n), {c}" : $"{c}, static_cast<{countType.Cpp}>({c}_n)";
        plan.RawParams.Add(("byte**", name));
        plan.RawParams.Add(("nuint", name + "Length"));
        plan.PubType = "global::System.ReadOnlySpan<string>";
        plan.CsPre.Add($"using var __sa{index} = new {Rt}.Utf8StringArray({name});");
        plan.RawArgs.Add($"__sa{index}.Pointers");
        plan.RawArgs.Add($"(nuint){name}.Length");
        plan.Alloc = "string";
        return plan;
    }

    /// <summary>Marks a const char* (pointer, length) pair as a string parameter.</summary>
    public static ParamPlan StringPair(string cppName, int index)
    {
        var name = Naming.Param(cppName, index);
        var plan = new ParamPlan { Name = name, Index = index };
        var c = "p" + index;
        plan.CParams.Add(("const char*", c));
        plan.CParams.Add(("size_t", c + "_n"));
        plan.CppArg = c;
        Utf8Span(plan, name);
        return plan;
    }

    /// <summary>Turns a pointer parameter into a span whose length is passed in a following count parameter.</summary>
    public static void MakeSpanPair(ParamPlan ptr, TPtr type, ParamPlan count, TPrim countType)
    {
        ptr.CsFixed.Clear();
        ptr.CsPre.Clear();
        ptr.RawArgs.Clear();
        ptr.PubModifier = "";
        if (type.Elem is TVoid)
        {
            ptr.PubType = type.ConstElem ? "global::System.ReadOnlySpan<byte>" : "global::System.Span<byte>";
            ptr.CsFixed.Add($"fixed (byte* __p{ptr.Index} = {ptr.Name})");
            ptr.RawArgs.Add($"__p{ptr.Index}");
        }
        else
        {
            var cs = CsElem(type.Elem);
            ptr.PubType = type.ConstElem ? $"global::System.ReadOnlySpan<{cs}>" : $"global::System.Span<{cs}>";
            ptr.CsFixed.Add($"fixed ({cs}* __p{ptr.Index} = {ptr.Name})");
            ptr.RawArgs.Add($"__p{ptr.Index}");
        }
        ptr.RawOmitArgs = null;
        count.Hidden = true;
        count.RawArgs.Clear();
        count.RawArgs.Add($"({countType.CsRaw}){ptr.Name}.Length");
    }

    // ------------------------------------------------------------------ defaults

    static void ApplyDefault(ParamPlan plan, TRef type, CppExpression? expr)
    {
        if (expr == null) return;
        var text = expr.ToString()?.Trim() ?? "";
        var isNull = expr.Kind is CppExpressionKind.CXXNullPtrLiteral or CppExpressionKind.GNUNull || text is "nullptr" or "NULL" or "0" && plan.RawOmitArgs != null && type is TPtr or TTemplate;
        if (isNull)
        {
            if (plan.PubType.EndsWith("?", StringComparison.Ordinal) || plan.PubType.StartsWith("global::System.ReadOnlySpan", StringComparison.Ordinal))
                plan.CsDefault = plan.PubType.EndsWith("?", StringComparison.Ordinal) ? "null" : "default";
            plan.RawOmitArgs ??= plan.CParams.Select(_ => "default").ToList();
            return;
        }
        // const T& = {} for a wrapped class: null passes a default-constructed T.
        if (text == "{}" && type is TLRef { ConstElem: true, Elem: TClass { Class: { HasPublicDefaultCtor: true } wc } } && plan.IsWrapper && plan.RawArgs.Count == 1)
        {
            var cName = plan.CParams[0].Name;
            plan.CppArg = $"({cName} ? *{cName} : {wc.CppName}{{}})";
            plan.PubType = wc.CsFullName + "?";
            plan.RawArgs[0] = $"{Rt}.SkObject.HandleOrNull({plan.Name})";
            plan.CsDefault = "null";
            plan.RawOmitArgs = ["0"];
            return;
        }
        if (text is "std::nullopt" or "nullopt" && type is TTemplate { Kind: "optional" } or TLRef { Elem: TTemplate { Kind: "optional" } })
            text = "{}";
        if (text == "{}" && type is TTemplate { Kind: "span" or "optional" or "string_view" } or TLRef { Elem: TTemplate { Kind: "span" or "optional" } })
        {
            plan.CsDefault = plan.PubType.EndsWith("?", StringComparison.Ordinal) ? "null" : "default";
            plan.RawOmitArgs = plan.RawParams.Select(_ => "default").ToList();
            return;
        }
        var lit = Literal(type, text, expr);
        if (lit != null)
        {
            plan.CsDefault = lit.Value.Cs;
            plan.RawOmitArgs = [lit.Value.Raw];
        }
        else plan.RawOmitArgs = null;
    }

    static (string Cs, string Raw)? Literal(TRef type, string text, CppExpression expr)
    {
        var t = type is TLRef { ConstElem: true } r ? r.Elem : type;
        switch (t)
        {
            case TPrim p when p.IsBool:
                if (text is "true" or "false") return (text, text == "true" ? "1" : "0");
                return null;
            case TPrim p when p.IsSkColor:
                return null;
            case TPrim p:
            {
                var s = text.TrimEnd('f', 'F', 'u', 'U', 'l', 'L');
                if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) && ulong.TryParse(s.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var hex))
                    return Num(p, hex.ToString(CultureInfo.InvariantCulture));
                if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                    return Num(p, s);
                return null;
            }
            case TEnum e:
            {
                var member = text.Split("::").Last().Trim();
                var m = e.Enum.Members.FirstOrDefault(x => x.Cpp == member);
                if (m.Cpp == null) return null;
                return ($"{e.Enum.CsFullName}.{m.Cs}", $"{e.Enum.CsFullName}.{m.Cs}");
            }
            default:
                return null;
        }
    }

    static (string, string)? Num(TPrim p, string s)
    {
        var isFloat = p.Kind is CppPrimitiveKind.Float or CppPrimitiveKind.Double;
        if (!isFloat && s.Contains('.')) return null;
        var lit = p.Kind == CppPrimitiveKind.Float ? s + "f" : s;
        if (p.Kind == CppPrimitiveKind.Float && !s.Contains('.') && !s.Contains('e')) lit = s + ".0f";
        return ($"({p.CsRaw}){lit}", $"({p.CsRaw}){lit}");
    }

    // ------------------------------------------------------------------ returns

    public static ReturnPlan Return(TRef type, string ownership, TypeModel? owner, bool isStatic)
    {
        var plan = new ReturnPlan { CppType = type };
        if (type is TLRef { ConstElem: true, Elem: TPrim or TEnum } cref) type = cref.Elem;
        switch (type)
        {
            case TVoid:
                plan.IsCheapForProperty = false;
                return plan;
            case TPrim p:
                if (p.IsBool)
                {
                    plan.CRet = "uint8_t";
                    plan.CppBody = call => $"return ({call}) ? 1 : 0;";
                    plan.RawRet = "byte";
                    plan.PubType = "bool";
                    plan.CsCall = call => $"var __r = {call};";
                    plan.CsReturn = "__r != 0";
                }
                else
                {
                    plan.CRet = p.CAbi;
                    plan.CppBody = call => $"return static_cast<{p.CAbi}>({call});";
                    plan.RawRet = p.CsRaw;
                    plan.PubType = p.CsPublic;
                    plan.CsCall = call => $"var __r = {call};";
                    plan.CsReturn = p.IsSkColor ? "new global::Avalonia.NSkia.SkColor(__r)" : "__r";
                }
                plan.IsCheapForProperty = true;
                return plan;
            case TEnum e:
                RequireBound(e.Enum);
                plan.CRet = e.Enum.Underlying.CAbi;
                plan.CppBody = call => $"return static_cast<{e.Enum.Underlying.CAbi}>({call});";
                plan.RawRet = e.Enum.CsFullName;
                plan.PubType = e.Enum.CsFullName;
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = "__r";
                plan.IsCheapForProperty = true;
                return plan;
            case TClass { Class: var cls }:
                ClassReturn(plan, cls, byRef: false, isConst: true, ownership, owner, isStatic);
                return plan;
            case TLRef { Elem: TClass { Class: var cls } } r:
                ClassReturn(plan, cls, byRef: true, isConst: r.ConstElem, ownership, owner, isStatic);
                return plan;
            case TPtr { Elem: TClass { Class: var cls } } ptr when cls.IsObject:
                RequireBound(cls);
                ObjectPointerReturn(plan, cls, ownership, owner, isStatic, deref: false);
                return plan;
            case TPtr { Elem: TPrim { IsChar: true }, ConstElem: false }:
                // A writable char buffer (SkString::data, RunBuffer::utf8text): its address.
                plan.CRet = "char*";
                plan.CppBody = call => $"return {call};";
                plan.RawRet = "nint";
                plan.PubType = "nint";
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = "__r";
                plan.IsCheapForProperty = true;
                return plan;
            case TPtr { Elem: TPrim { IsChar: true }, ConstElem: true }:
                plan.CRet = "const char*";
                plan.CppBody = call => $"return {call};";
                plan.RawRet = "byte*";
                plan.PubType = "string?";
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = $"{Rt}.NativeString.FromUtf8(__r)";
                plan.Alloc = "string";
                return plan;
            case TPtr { Elem: TVoid } ptr:
                plan.CRet = (ptr.ConstElem ? "const " : "") + "void*";
                plan.CppBody = call => $"return const_cast<void*>(static_cast<const void*>({call}));";
                plan.RawRet = "void*";
                plan.PubType = "nint";
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = "(nint)__r";
                plan.IsCheapForProperty = true;
                return plan;
            case TPtr { Elem: var e } ptr when e is not TPrim { IsChar: true } && e is not TFnPtr && IsElementBlittable(e):
            {
                // T* to a primitive or struct: a ref to the first element (MemoryMarshal.CreateSpan gives a span).
                var cs = CsElem(e);
                plan.CRet = $"{CElem(e)}*";
                plan.CppBody = call => $"return const_cast<{CElem(e)}*>({call});";
                plan.RawRet = $"{cs}*";
                plan.PubType = (ptr.ConstElem ? "ref readonly " : "ref ") + cs;
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = "ref *__r";
                return plan;
            }
            case TPtr { Elem: TFnPtr }:
                // A function pointer (the previous factory a setter returns): its address.
                plan.CRet = "void*";
                plan.CppBody = call => $"return reinterpret_cast<void*>({call});";
                plan.RawRet = "nint";
                plan.PubType = "nint";
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = "__r";
                return plan;
            case TPtr { Elem: TOpaque o } ptr:
                plan.CRet = "void*";
                plan.CppBody = call => $"return const_cast<void*>(static_cast<const void*>({call}));";
                plan.RawRet = "nint";
                plan.PubType = "nint";
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = "__r";
                plan.IsCheapForProperty = true;
                return plan;
            case TTemplate t:
                TemplateReturn(plan, t, ownership, owner, isStatic);
                return plan;
            case TLRef { Elem: TTemplate t, ConstElem: true } when t.Kind is "string" or "vector" or "sk_sp" or "u16string" or "optional" or "tarray" or "svgprop":
                TemplateReturn(plan, t, ownership, owner, isStatic);
                return plan;
            case TStdArray or TLRef { Elem: TStdArray } when (type is TStdArray a0 ? a0 : (TStdArray)((TLRef)type).Elem) is { Elem: TClass { Class.Kind: ClassKind.Mirror } } arr:
            {
                // std::array of a mirror struct (SkYUVAPixmaps::planes): converted element by element into a C# array.
                var cls = ((TClass)arr.Elem).Class;
                RequireBound(cls);
                plan.COutParams.Add(($"{Twin(cls)}*", "__ret"));
                plan.CppBody = call => $"const auto& __a = {call}; for (size_t __i = 0; __i < {arr.Size}; ++__i) nskia::to_twin(__a[__i], &__ret[__i]);";
                plan.RawOutParams.Add(($"{CsTwin(cls)}*", "__ret"));
                plan.PubType = CsStruct(cls) + "[]";
                plan.CsPre.Add($"var __ret = stackalloc {CsTwin(cls)}[{arr.Size}];");
                plan.RawOutArgs.Add("__ret");
                plan.CsCall = call => call + ";";
                plan.CsReturn = "new[] { " + string.Join(", ", Enumerable.Range(0, arr.Size).Select(i => $"{CsStruct(cls)}.FromTwin(in __ret[{i}])")) + " }";
                plan.Alloc = "array";
                return plan;
            }
            case TLRef { Elem: TStdArray { Elem: TClass { Class: { Kind: ClassKind.ValueClass } vc } } arr } when !isStatic && owner is ClassModel:
            {
                // const std::array<T, N>& of a value class (GrYUVABackendTextures::textures): wrappers borrowed from this object.
                RequireBound(vc);
                plan.CRet = $"{vc.CppName}*";
                plan.COutParams.Add(("size_t*", "__len"));
                plan.COutParams.Add(("size_t*", "__stride"));
                plan.CppBody = call => $"const auto& __a = {call}; *__len = __a.size(); *__stride = sizeof({vc.CppName}); return const_cast<{vc.CppName}*>(__a.data());";
                plan.RawRet = "nint";
                plan.RawOutParams.Add(("nuint*", "__len"));
                plan.RawOutParams.Add(("nuint*", "__stride"));
                plan.PubType = vc.CsFullName + "[]";
                plan.CsPre.Add("nuint __len, __stride;");
                plan.RawOutArgs.Add("&__len");
                plan.RawOutArgs.Add("&__stride");
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = $"{Rt}.WrapperArray.Borrow(__r, __len, __stride, this, static (h, p) => {vc.CsFullName}.Borrow(h, p)!)";
                plan.Alloc = "array";
                return plan;
            }
            case TStdArray arr when IsElementBlittable(arr.Elem):
            {
                var cs = CsElem(arr.Elem);
                plan.COutParams.Add(($"{CElem(arr.Elem)}*", "__ret"));
                plan.CppBody = call => $"auto __a = {call}; std::copy(__a.begin(), __a.end(), __ret);";
                plan.RawOutParams.Add(($"{cs}*", "__ret"));
                plan.PubType = cs + "[]";
                plan.CsPre.Add($"var __ret = new {cs}[{arr.Size}];");
                plan.CsPre.Add($"fixed ({cs}* __pret = __ret)");
                plan.RawOutArgs.Add("__pret");
                plan.CsCall = call => call + ";";
                plan.CsReturn = "__ret";
                plan.Alloc = "array";
                return plan;
            }
            case TUnsupported u:
                throw new UnsupportedException(u.Reason);
            default:
                throw new UnsupportedException("return type " + type.Cpp);
        }
    }

    static void ClassReturn(ReturnPlan plan, ClassModel cls, bool byRef, bool isConst, string ownership, TypeModel? owner, bool isStatic)
    {
        RequireBound(cls);
        if (IsSkString(cls) && (!byRef || isConst) && !(owner == cls && byRef))
        {
            TemplateReturn(plan, new TTemplate("string", [], [], "SkString"), ownership, owner, isStatic);
            return;
        }
        if (cls.Kind == ClassKind.Blittable && byRef && !isConst && !isStatic && owner == cls)
        {
            // T& to itself (SkMatrix::setScale): a returned copy would drop changes made by chained calls.
            plan.CppBody = call => $"{call};";
            return;
        }
        switch (cls.Kind)
        {
            case ClassKind.Blittable:
                plan.COutParams.Add(($"{cls.CppName}*", "__ret"));
                plan.CppBody = call => $"*__ret = {call};";
                plan.RawOutParams.Add(($"{CsStruct(cls)}*", "__ret"));
                plan.PubType = CsStruct(cls);
                plan.CsPre.Add($"{CsStruct(cls)} __ret;");
                plan.RawOutArgs.Add("&__ret");
                plan.CsCall = call => call + ";";
                plan.CsReturn = "__ret";
                plan.IsCheapForProperty = true;
                return;
            case ClassKind.Mirror:
                plan.COutParams.Add(($"{Twin(cls)}*", "__ret"));
                plan.CppBody = call => $"nskia::to_twin({call}, __ret);";
                plan.RawOutParams.Add(($"{CsTwin(cls)}*", "__ret"));
                plan.PubType = CsStruct(cls);
                plan.CsPre.Add($"{CsTwin(cls)} __ret;");
                plan.RawOutArgs.Add("&__ret");
                plan.CsCall = call => call + ";";
                plan.CsReturn = $"{CsStruct(cls)}.FromTwin(in __ret)";
                plan.IsCheapForProperty = true;
                return;
        }
        if (byRef && ownership != "copy" && (!isConst || cls.Kind != ClassKind.ValueClass || ownership == "borrowed"))
        {
            if (owner is ClassModel oc && oc == cls && !isConst && !isStatic && ownership != "borrowed")
            {
                plan.CppBody = call => $"{call};";
                plan.PubType = cls.CsFullName;
                plan.CsCall = call => call + ";";
                plan.CsReturn = "this";
                plan.Fluent = true;
                plan.Wrapper = cls;
                return;
            }
            ObjectPointerReturn(plan, cls, "borrowed", owner, isStatic, deref: true);
            return;
        }
        if (cls.Kind == ClassKind.RefCounted && !byRef && cls.IsCopyable && !cls.IsAbstract)
        {
            // A ref-counted object returned by value: the heap copy starts with one reference, which C# adopts.
            plan.CRet = $"{cls.CppName}*";
            plan.CppBody = call => $"return new {cls.CppName}({call});";
            plan.RawRet = "nint";
            plan.PubType = cls.CsFullName;
            plan.CsCall = call => $"var __r = {call};";
            plan.CsReturn = $"{cls.CsFullName}.Adopt(__r)!";
            plan.Alloc = "wrapper";
            plan.Wrapper = cls;
            plan.OwningWrapper = true;
            return;
        }
        if (cls.Kind is ClassKind.ValueClass or ClassKind.Owned && cls.IsCopyable && cls.HasPublicDestructor)
        {
            plan.CRet = $"{cls.CppName}*";
            plan.CppBody = call => $"return new {cls.CppName}({call});";
            plan.RawRet = "nint";
            plan.PubType = cls.CsFullName;
            plan.CsCall = call => $"var __r = {call};";
            plan.CsReturn = $"{cls.CsFullName}.Adopt(__r)!";
            plan.Alloc = "copy";
            plan.Wrapper = cls;
            plan.OwningWrapper = true;
            plan.IsValueCopy = true;
            return;
        }
        if (cls.Kind is ClassKind.ValueClass or ClassKind.Owned && !byRef && cls.IsMovable && cls.HasPublicDestructor && !cls.IsAbstract)
        {
            // A move-only object returned by value: moved into a heap object that C# owns.
            plan.CRet = $"{cls.CppName}*";
            plan.CppBody = call => $"return new {cls.CppName}({call});";
            plan.RawRet = "nint";
            plan.PubType = cls.CsFullName;
            plan.CsCall = call => $"var __r = {call};";
            plan.CsReturn = $"{cls.CsFullName}.Adopt(__r)!";
            plan.Alloc = "wrapper";
            plan.Wrapper = cls;
            plan.OwningWrapper = true;
            return;
        }
        throw new UnsupportedException($"{cls.CppName} returned by value");
    }

    static void ObjectPointerReturn(ReturnPlan plan, ClassModel cls, string ownership, TypeModel? owner, bool isStatic, bool deref)
    {
        plan.CRet = $"{cls.CppName}*";
        plan.CppBody = deref
            ? call => $"return const_cast<{cls.CppName}*>(&({call}));"
            : call => $"return const_cast<{cls.CppName}*>({call});";
        plan.RawRet = "nint";
        plan.Wrapper = cls;
        plan.CsCall = call => $"var __r = {call};";
        if (ownership == "owned")
        {
            plan.PubType = deref ? cls.CsFullName : cls.CsFullName + "?";
            plan.CsReturn = cls.IsRefCounted ? $"{cls.CsFullName}.Adopt(__r)" : $"{cls.CsFullName}.Adopt(__r)";
            plan.OwningWrapper = true;
            plan.Alloc = "wrapper";
            if (deref) plan.CsReturn += "!";
            return;
        }
        if (cls.Kind == ClassKind.Interned)
        {
            plan.CppBody = deref
                ? call => $"return nskia::ref_raw(&({call}));"
                : call => $"return nskia::ref_raw({call});";
            plan.PubType = deref ? cls.CsFullName : cls.CsFullName + "?";
            plan.CsReturn = $"{cls.CsFullName}.Intern(__r)" + (deref ? "!" : "");
            plan.Alloc = "intern-miss";
            plan.IsCheapForProperty = true;
            return;
        }
        var parent = !isStatic && owner is ClassModel ? "this" : "null";
        plan.PubType = deref ? cls.CsFullName : cls.CsFullName + "?";
        plan.CsReturn = $"{cls.CsFullName}.Borrow(__r, {parent})" + (deref ? "!" : "");
        plan.BorrowedWrapper = true;
        plan.Alloc = "borrowed-wrapper";
        plan.IsCheapForProperty = parent == "this";
    }

    static void TemplateReturn(ReturnPlan plan, TTemplate t, string ownership, TypeModel? owner, bool isStatic)
    {
        switch (t.Kind)
        {
            case "sk_sp":
            {
                if (t.Arg0 is not TClass { Class: var cls } || !cls.IsRefCounted) throw new UnsupportedException("sk_sp of " + t.Arg0.Cpp);
                RequireBound(cls);
                plan.CRet = $"{cls.CppName}*";
                plan.CppBody = call => $"return const_cast<{cls.CppName}*>(nskia::release({call}));";
                plan.RawRet = "nint";
                plan.PubType = cls.CsFullName + "?";
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = cls.Kind == ClassKind.Interned ? $"{cls.CsFullName}.Intern(__r)" : $"{cls.CsFullName}.Adopt(__r)";
                plan.Wrapper = cls;
                plan.OwningWrapper = cls.Kind != ClassKind.Interned;
                plan.Alloc = cls.Kind == ClassKind.Interned ? "intern-miss" : "wrapper";
                plan.IsCheapForProperty = cls.Kind == ClassKind.Interned;
                return;
            }
            case "unique_ptr":
            {
                if (t.Arg0 is not TClass { Class: var cls } || !cls.IsObject || cls.IsRefCounted) throw new UnsupportedException("unique_ptr of " + t.Arg0.Cpp);
                RequireBound(cls);
                plan.CRet = $"{cls.CppName}*";
                plan.CppBody = call => $"return {call}.release();";
                plan.RawRet = "nint";
                plan.PubType = cls.CsFullName + "?";
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = $"{cls.CsFullName}.Adopt(__r)";
                plan.Wrapper = cls;
                plan.OwningWrapper = true;
                plan.Alloc = "wrapper";
                return;
            }
            case "string":
            case "u16string":
                plan.CRet = "nskia_string*";
                plan.CppBody = call => $"return nskia::make_string({call});";
                plan.RawRet = "nint";
                plan.PubType = "string";
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = $"{Rt}.NativeString.Take(__r)";
                plan.Alloc = "string";
                return;
            case "string_view":
                plan.CRet = "const char*";
                plan.COutParams.Add(("size_t*", "__len"));
                plan.CppBody = call => $"auto __v = {call}; *__len = __v.size(); return __v.data();";
                plan.RawRet = "byte*";
                plan.RawOutParams.Add(("nuint*", "__len"));
                plan.PubType = "string";
                plan.CsPre.Add("nuint __len;");
                plan.RawOutArgs.Add("&__len");
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = $"{Rt}.NativeString.FromUtf8(__r, __len)";
                plan.Alloc = "string";
                return;
            case "tuple":
            {
                // std::tuple<A, B, ...>: each element through an out pointer, a C# value tuple.
                var names = new List<string>();
                var elems = new List<(string Cs, string Pre, string Out, string Read)>();
                for (var i = 0; i < t.Args.Count; i++)
                {
                    var a = t.Args[i];
                    var o = $"__tr{i}";
                    switch (a)
                    {
                        case TTemplate { Kind: "sk_sp", Arg0: TClass { Class: { IsRefCounted: true } sc } }:
                            RequireBound(sc);
                            plan.COutParams.Add(($"{sc.CppName}**", o));
                            plan.RawOutParams.Add(("nint*", o));
                            elems.Add((sc.CsFullName + "?", $"nint {o};", $"&{o}", sc.Kind == ClassKind.Interned ? $"{sc.CsFullName}.Intern({o})" : $"{sc.CsFullName}.Adopt({o})"));
                            names.Add($"*{o} = const_cast<{sc.CppName}*>(std::get<{i}>(__t).release());");
                            break;
                        case TPrim { IsBool: true }:
                            plan.COutParams.Add(("uint8_t*", o));
                            plan.RawOutParams.Add(("byte*", o));
                            elems.Add(("bool", $"byte {o};", $"&{o}", $"{o} != 0"));
                            names.Add($"*{o} = std::get<{i}>(__t) ? 1 : 0;");
                            break;
                        case var e when IsElementBlittable(e):
                            plan.COutParams.Add(($"{CElem(e)}*", o));
                            plan.RawOutParams.Add(($"{CsElem(e)}*", o));
                            elems.Add((CsElem(e), $"{CsElem(e)} {o};", $"&{o}", o));
                            names.Add($"*{o} = std::get<{i}>(__t);");
                            break;
                        default:
                            throw new UnsupportedException("tuple element " + a.Cpp);
                    }
                }
                plan.CppBody = call => $"auto __t = {call}; {string.Join(" ", names)}";
                plan.PubType = "(" + string.Join(", ", elems.Select(e => e.Cs)) + ")";
                foreach (var e in elems) plan.CsPre.Add(e.Pre);
                plan.RawOutArgs.AddRange(elems.Select(e => e.Out));
                plan.CsCall = call => call + ";";
                plan.CsReturn = "(" + string.Join(", ", elems.Select(e => e.Read)) + ")";
                plan.Alloc = t.Args.Any(a => a is TTemplate) ? "wrapper" : "none";
                return;
            }
            case "vector" or "span" or "tarray" when t.Arg0 is TClass { Class.CppName: "SkString" } or TTemplate { Kind: "string" }:
                plan.CRet = "nskia_vector*";
                plan.CppBody = call => $"return nskia::make_string_list({call});";
                plan.RawRet = "nint";
                plan.PubType = "string[]";
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = $"{Rt}.NativeVector.TakeStrings(__r)";
                plan.Alloc = "array";
                return;
            case "vector" or "span" when t.Arg0 is TTemplate { Kind: "sk_sp", Arg0: TClass { Class: { IsRefCounted: true } ec } }:
            {
                RequireBound(ec);
                plan.CRet = "nskia_vector*";
                plan.CppBody = call => $"const auto& __v = {call}; std::vector<{ec.CppName}*> __p; __p.reserve(__v.size()); for (const auto& __s : __v) __p.push_back(const_cast<{ec.CppName}*>(nskia::release(__s))); return nskia::make_vector(__p);";
                plan.RawRet = "nint";
                plan.PubType = ec.CsFullName + "[]";
                plan.CsCall = call => $"var __r = {call};";
                var wrap = ec.Kind == ClassKind.Interned ? "Intern" : "Adopt";
                plan.CsReturn = $"{Rt}.NativeVector.TakeWrappers(__r, static h => {ec.CsFullName}.{wrap}(h))";
                plan.Alloc = "array";
                return;
            }
            case "vector":
            {
                var elem = t.Arg0;
                if (!IsElementBlittable(elem)) throw new UnsupportedException("vector of " + elem.Cpp);
                var cs = CsElem(elem);
                plan.CRet = "nskia_vector*";
                plan.CppBody = call => $"return nskia::make_vector({call});";
                plan.RawRet = "nint";
                plan.PubType = cs + "[]";
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = $"{Rt}.NativeVector.Take<{cs}>(__r)";
                plan.Alloc = "array";
                return;
            }
            case "span" when t.Arg0 is TClass { Class: { Kind: ClassKind.ValueClass } vc } && vc.CppName != "SkString" && !isStatic && owner is ClassModel:
            {
                // Borrowed wrappers of the elements, kept valid by this object.
                RequireBound(vc);
                plan.CRet = $"{vc.CppName}*";
                plan.COutParams.Add(("size_t*", "__len"));
                plan.COutParams.Add(("size_t*", "__stride"));
                plan.CppBody = call => $"auto __s = {call}; *__len = __s.size(); *__stride = sizeof({vc.CppName}); return const_cast<{vc.CppName}*>(__s.data());";
                plan.RawRet = "nint";
                plan.RawOutParams.Add(("nuint*", "__len"));
                plan.RawOutParams.Add(("nuint*", "__stride"));
                plan.PubType = vc.CsFullName + "[]";
                plan.CsPre.Add("nuint __len, __stride;");
                plan.RawOutArgs.Add("&__len");
                plan.RawOutArgs.Add("&__stride");
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = $"{Rt}.WrapperArray.Borrow(__r, __len, __stride, this, static (h, p) => {vc.CsFullName}.Borrow(h, p)!)";
                plan.Alloc = "array";
                return;
            }
            case "span":
            {
                var elem = t.Arg0;
                if (!IsElementBlittable(elem)) throw new UnsupportedException("span of " + elem.Cpp);
                var cs = CsElem(elem);
                plan.CRet = $"{CElem(elem)}*";
                plan.COutParams.Add(("size_t*", "__len"));
                plan.CppBody = call => $"auto __s = {call}; *__len = __s.size(); return const_cast<{CElem(elem)}*>(__s.data());";
                plan.RawRet = $"{cs}*";
                plan.RawOutParams.Add(("nuint*", "__len"));
                var span = t.ArgConst[0] ? "global::System.ReadOnlySpan" : "global::System.Span";
                plan.PubType = $"{span}<{cs}>";
                plan.CsPre.Add("nuint __len;");
                plan.RawOutArgs.Add("&__len");
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = $"new {span}<{cs}>(__r, checked((int)__len))";
                plan.IsCheapForProperty = true;
                return;
            }
            case "optional" when t.Arg0 is TClass { Class: { Kind: ClassKind.ValueClass or ClassKind.Owned, IsCopyable: true, HasPublicDestructor: true } oc }:
                RequireBound(oc);
                plan.CRet = $"{oc.CppName}*";
                plan.CppBody = call => $"auto __o = {call}; return __o ? new {oc.CppName}(std::move(*__o)) : nullptr;";
                plan.RawRet = "nint";
                plan.PubType = oc.CsFullName + "?";
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = $"{oc.CsFullName}.Adopt(__r)";
                plan.Wrapper = oc;
                plan.OwningWrapper = true;
                plan.IsValueCopy = false;
                plan.Alloc = "wrapper";
                return;
            case "svgprop" when IsElementBlittable(t.Arg0):
            {
                var cs = CsElem(t.Arg0);
                plan.CRet = "uint8_t";
                plan.COutParams.Add(($"{CElem(t.Arg0)}*", "__ret"));
                plan.CppBody = call => $"const auto& __p = {call}; if (!__p.isValue()) return 0; *__ret = *__p; return 1;";
                plan.RawRet = "byte";
                plan.RawOutParams.Add(($"{cs}*", "__ret"));
                plan.PubType = cs + "?";
                plan.CsPre.Add($"{cs} __ret;");
                plan.RawOutArgs.Add("&__ret");
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = "__r != 0 ? __ret : null";
                plan.IsCheapForProperty = true;
                return;
            }
            case "svgprop" when t.Arg0 is TClass { Class: { Kind: ClassKind.ValueClass or ClassKind.Owned, IsCopyable: true, HasPublicDestructor: true } pc }:
                RequireBound(pc);
                plan.CRet = $"{pc.CppName}*";
                plan.CppBody = call => $"const auto& __p = {call}; return __p.isValue() ? new {pc.CppName}(*__p) : nullptr;";
                plan.RawRet = "nint";
                plan.PubType = pc.CsFullName + "?";
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = $"{pc.CsFullName}.Adopt(__r)";
                plan.Wrapper = pc;
                plan.OwningWrapper = true;
                plan.Alloc = "wrapper";
                return;
            case "sk_cfp" or "gr_cp":
                // The handle the smart pointer holds, without a new reference.
                plan.CRet = "const void*";
                plan.CppBody = call => $"return static_cast<const void*>(({call}).get());";
                plan.RawRet = "nint";
                plan.PubType = "nint";
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = "__r";
                plan.IsCheapForProperty = true;
                return;
            case "optional" when t.Arg0 is TPrim { IsBool: true }:
                plan.CRet = "int8_t";
                plan.CppBody = call => $"auto __o = {call}; return __o ? (*__o ? 1 : 0) : -1;";
                plan.RawRet = "sbyte";
                plan.PubType = "bool?";
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = "__r < 0 ? null : __r != 0";
                plan.IsCheapForProperty = true;
                return;
            case "optional":
            {
                var elem = t.Arg0;
                if (!IsElementBlittable(elem)) throw new UnsupportedException("optional of " + elem.Cpp);
                var cs = CsElem(elem);
                plan.CRet = "uint8_t";
                plan.COutParams.Add(($"{CElem(elem)}*", "__ret"));
                plan.CppBody = call => $"auto __o = {call}; if (!__o) return 0; *__ret = *__o; return 1;";
                plan.RawRet = "byte";
                plan.RawOutParams.Add(($"{cs}*", "__ret"));
                plan.PubType = cs + "?";
                plan.CsPre.Add($"{cs} __ret;");
                plan.RawOutArgs.Add("&__ret");
                plan.CsCall = call => $"var __r = {call};";
                plan.CsReturn = $"__r != 0 ? __ret : null";
                plan.IsCheapForProperty = true;
                return;
            }
            default:
                throw new UnsupportedException($"{t.Kind} return");
        }
    }
}
