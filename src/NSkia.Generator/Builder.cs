using System.Text;
using CppAst;

namespace NSkia.Generator;

/// <summary>One extern "C" function in the generated C++ and its LibraryImport in C#.</summary>
sealed class ThunkModel
{
    public required string Name { get; init; }
    public required ModuleConfig Module { get; init; }
    public required string Header { get; init; }
    public string CReturn { get; set; } = "void";
    public List<(string Type, string Name)> CParams { get; } = new();
    public List<string> Body { get; } = new();
    public string RawReturn { get; set; } = "void";
    public List<(string Type, string Name)> RawParams { get; } = new();
    public bool Fast { get; set; }
    public string RawName => Name.Substring("nskia_".Length);
}

enum CsMethodKind { Method, Constructor, Getter, Setter, StaticGetter, Const }

/// <summary>A public C# member of a wrapper or struct.</summary>
sealed class CsMethod
{
    public required string Name { get; set; }
    public required MemberModel Member { get; init; }
    public CsMethodKind Kind { get; set; } = CsMethodKind.Method;
    public bool IsStatic { get; set; }
    public string ReturnType { get; set; } = "void";
    public List<(string Modifier, string Type, string Name, string? Default)> Params { get; } = new();
    public List<string> Body { get; } = new();
    public string Alloc { get; set; } = "none";
    public string? AllocAlternative { get; set; }
    public bool IsNew { get; set; }
    public bool ReadonlyStructMember { get; set; }

    /// <summary>Returns a ref or span into the struct itself ([UnscopedRef]).</summary>
    public bool UnscopedRef { get; set; }
    public string? PropertyName { get; set; }
    public bool Cacheable { get; set; }
    public ReturnPlan? Ret { get; set; }
    public bool IsPrimary { get; set; } = true;
    public string Visibility { get; set; } = "public";

    /// <summary>OverloadResolutionPriority; lower for overloads that copy spans of wrappers, so that [] picks another overload.</summary>
    public int Priority { get; set; }
    public List<string> TypeParams { get; } = new();

    /// <summary>Overload identity: name plus parameter types (C# cannot overload on in/ref/out alone).</summary>
    public string Key => Name + (TypeParams.Count > 0 ? "`" + TypeParams.Count : "") + "(" + string.Join(",", Params.Select(p => p.Type.TrimEnd('?'))) + ")";
}

sealed class Builder(BindingConfig config, ModelRegistry registry)
{
    /// <summary>Callbacks without a context, by site id.</summary>
    public Dictionary<string, StaticCallbackSig> StaticCallbacks { get; } = new(StringComparer.Ordinal);

    MemberModel? _site;

    /// <summary>Set while building a function pointer field: a callback without a context then gets a static slot.</summary>
    bool _staticFieldCallback;

    /// <summary>The C# implementations of C++ interfaces, built after the members.</summary>
    public Directors? Directors { get; set; }

    readonly HashSet<string> _thunkNames = new(StringComparer.Ordinal);
    readonly TypeResolver _types = new(registry);
    public List<ThunkModel> Thunks { get; } = new();

    public void Build()
    {
        foreach (var m in registry.AllMembers.OrderBy(m => m.Signature, StringComparer.Ordinal).ToList())
        {
            if (m.State != DeclState.Bound) continue;
            try
            {
                BuildMember(m);
            }
            catch (UnsupportedException ex)
            {
                m.Thunks.Clear();
                m.CsMethods.Clear();
                m.Fail(DeclState.Unsupported, ex.Message);
            }
        }
        foreach (var cls in registry.Classes.Where(c => c.IsBound)) BuildLifetime(cls);
        FinishIndexers();
        foreach (var owner in registry.Classes.Cast<TypeModel>().Concat(registry.StaticClasses.Values))
            ResolveCollisions(owner);
        foreach (var cls in registry.Classes.Where(c => c.IsBound && (c.IsObject || c.IsStruct))) PromoteProperties(cls);
        foreach (var cls in registry.Classes.Where(c => c.IsBound)) MarkHiding(cls);
        foreach (var t in Thunks)
            if (!_thunkNames.Contains(t.Name)) throw new InvalidOperationException(t.Name);
    }

    IEnumerable<MemberModel> MembersOf(TypeModel t) => t switch
    {
        ClassModel c => c.Members,
        StaticClassModel s => s.Members,
        _ => [],
    };

    // ------------------------------------------------------------------ members

    string Ownership(MemberModel m) =>
        config.Ownership.TryMatch(m.CppQualified, m.Signature, out var o) ? o : "";

    void BuildMember(MemberModel m)
    {
        _types.TemplateArgs = TypeResolver.TemplateArgsOf(m.Owner as ClassModel);
        _site = m;
        switch (m.Kind)
        {
            case MemberKind.Field:
                BuildField(m);
                return;
            case MemberKind.StaticField:
            case MemberKind.Constant:
                BuildConstant(m);
                return;
        }

        var fn = m.Fn!;
        if (m.Kind == MemberKind.Constructor && m.Owner is ClassModel { IsStaticOnly: true })
            throw new UnsupportedException("constructor of a class with only static members");
        NameUnnamedParameters(fn);
        var docNullable = DocumentedNullable(fn);
        // Trailing pointers documented as "may be nullptr" act as "= nullptr" defaults.
        for (var i = fn.Parameters.Count - 1; i >= 0; i--)
        {
            var p = fn.Parameters[i];
            if (p.InitExpression != null) continue;
            if (!docNullable.Contains(p.Name) || p.Type is not CppPointerType) break;
            p.InitExpression = new CppRawExpression(CppExpressionKind.CXXNullPtrLiteral) { Text = "nullptr" };
        }
        if ((fn.Flags & CppFunctionFlags.Deleted) != 0) throw new UnsupportedException("deleted function");
        if (fn.TemplateParameters.Count > 0) throw new UnsupportedException("function template");
        if ((fn.Flags & CppFunctionFlags.Variadic) != 0) throw new UnsupportedException("variadic function");
        OperatorInfo? op = null;
        if (fn.Name.StartsWith("operator", StringComparison.Ordinal))
        {
            op = ClassifyOperator(m, fn);
            if (op == null) return;
            if (op.Kind == "indexset")
            {
                BuildIndexSetter(m, fn, op);
                return;
            }
        }
        if (fn.Parameters.Any(p => p.Type is CppUnexposedType u && u.Name.Contains("...")))
            throw new UnsupportedException("parameter pack");

        var owner = m.Owner as ClassModel;
        if (m.Kind == MemberKind.Constructor)
        {
            if (owner == null) throw new UnsupportedException("constructor outside a class");
            if (owner.IsRefCounted && owner.Kind == ClassKind.Interned) throw new UnsupportedException("constructor of an interned type (made by factories)");
            if (owner.IsAbstract) throw new UnsupportedException("constructor of an abstract class");
            if (!owner.HasPublicDestructor && owner.Kind != ClassKind.Blittable) throw new UnsupportedException("class has no public destructor");
            if (owner.NoHeap) throw new UnsupportedException("class deletes operator new (stack-only type)");
            if (owner.Kind == ClassKind.Mirror) throw new UnsupportedException("mirror struct constructor (use the C# struct)");
            if (fn.Parameters.Count == 1 && fn.Parameters[0].Type is CppReferenceType or CppUnexposedType && IsSelfType(fn.Parameters[0].Type, owner))
                throw new UnsupportedException("copy or move constructor (use Clone)");
        }
        if (owner is { Kind: ClassKind.Mirror } && m.Kind == MemberKind.Method && !m.IsConstMethod)
            throw new UnsupportedException("non-const method of a mirror struct");
        if (owner != null && m.Kind == MemberKind.Method && owner.Kind == ClassKind.Blittable && m.Fn!.IsPureVirtual)
            throw new UnsupportedException("pure virtual");

        var ps = new List<ParamPlan>();
        var types = new List<TRef>();
        for (var i = 0; i < fn.Parameters.Count; i++)
        {
            var p = fn.Parameters[i];
            var (t, _) = _types.Resolve(p.Type);
            types.Add(t);
            if (t is TFnPtr || t is TPtr { Elem: TFnPtr } || t is TTemplate { Kind: "function" } || t is TLRef { Elem: TTemplate { Kind: "function" } })
                ps.Add(CallbackParam(t, p, i));
            else if (t is TPtr { Elem: TTemplate { Kind: "sk_sp", Arg0: TClass { Class: { IsRefCounted: true } spElem } } } && i + 1 < fn.Parameters.Count
                     && _types.Resolve(fn.Parameters[i + 1].Type).Type is TPrim { IsBool: false } spCount)
            {
                ps.Add(Marshal.SpArrayPair(spElem, p.Name, i, spCount));
                types.Add(spCount);
                var hidden = new ParamPlan { Name = "__count" + (i + 1), Index = i + 1, Hidden = true };
                ps.Add(hidden);
                i++;
            }
            else if (t is TPrim { IsBool: false, IsChar: false } countFirst && i + 1 < fn.Parameters.Count
                     && _types.Resolve(fn.Parameters[i + 1].Type).Type is TPtr { Elem: TPtr { Elem: TPrim { IsChar: true }, ConstElem: true } } strArray
                     && (i + 2 >= fn.Parameters.Count || _types.Resolve(fn.Parameters[i + 2].Type).Type is not TPtr))
            {
                // (count, const char* const*): a span of strings, unless the count also sizes the next arrays.
                ps.Add(Marshal.CStringArrayPair(fn.Parameters[i + 1].Name, i, countFirst, countFirst: true));
                types.Add(strArray);
                ps.Add(new ParamPlan { Name = "__count" + (i + 1), Index = i + 1, Hidden = true });
                i++;
            }
            else if (t is TPtr { Elem: TPtr { Elem: TPrim { IsChar: true }, ConstElem: true } } && i + 1 < fn.Parameters.Count
                     && _types.Resolve(fn.Parameters[i + 1].Type).Type is TPrim { IsBool: false, IsChar: false } strCount)
            {
                ps.Add(Marshal.CStringArrayPair(p.Name, i, strCount));
                types.Add(strCount);
                ps.Add(new ParamPlan { Name = "__count" + (i + 1), Index = i + 1, Hidden = true });
                i++;
            }
            else
                ps.Add(Marshal.Param(t, p.Name, i, DefaultOf(p), null));
            if (IntEnum($"{m.CppQualified}:{p.Name}", p.Type) is { } intEnum) AsEnum(ps[^1], intEnum);
        }
        ApplySpanPairs(m, fn, ps, types);
        // "Class::method:param" in "nullable": an empty span passes null for a fixed-size array.
        for (var i = 0; i < ps.Count; i++)
        {
            if (ps[i].FixedArraySize is not { } size || !(docNullable.Contains(fn.Parameters[i].Name) || config.Nullable.Contains($"{m.CppQualified}:{fn.Parameters[i].Name}"))) continue;
            var pname = ps[i].Name;
            ps[i].CsPre[0] = $"if ({pname}.Length != 0 && {pname}.Length < {size}) throw new global::System.ArgumentException(\"Expected no elements or at least {size}.\", nameof({pname}));";
        }
        PairCallbackContexts(ps, types);
        if (m.Kind == MemberKind.Constructor && owner!.Fields.Any(f => f.Type is TTemplate { Kind: "span" })
            && types.Any(t => t is TTemplate { Kind: "span" } or TPtr))
            throw new UnsupportedException("constructor keeps spans or pointers to caller memory");

        ReturnPlan ret;
        if (m.Kind == MemberKind.Constructor)
            ret = ConstructorReturn(owner!);
        else
        {
            var (rt, _) = _types.Resolve(fn.ReturnType);
            ret = Marshal.Return(rt, Ownership(m), m.Owner, m.IsStatic);
        }
        ApplyNullability(m, ret);
        if (ps.Any(p => p.CppPost.Count > 0) && ret.CppType is TLRef)
            throw new UnsupportedException("out parameter with a reference return");

        // Default arguments: the first index from which every parameter has a default.
        var n = fn.Parameters.Count;
        var k = n;
        while (k > 0 && DefaultOf(fn.Parameters[k - 1]) != null) k--;
        var name = op?.Helper ?? CsName(m);

        void EmitOverloads(List<ParamPlan> plans, string suffix)
        {
            var allSimple = Enumerable.Range(k, n - k).All(i => plans[i].RawOmitArgs != null);
            if (allSimple)
            {
                var thunk = MakeThunk(m, plans, ret, n, overloadAware: true, suffix);
                var optionalOk = Enumerable.Range(k, n - k).All(i => plans[i].Hidden || plans[i].CsDefault != null);
                if (optionalOk)
                    AddCsMethods(m, name, thunk, plans, ret, n, useDefaults: true);
                else
                    for (var a = n; a >= k; a--)
                        AddCsMethods(m, name, thunk, plans, ret, a, useDefaults: false);
            }
            else
            {
                for (var a = n; a >= k; a--)
                {
                    var thunk = MakeThunk(m, plans.Take(a).ToList(), ret, a, overloadAware: true, suffix);
                    AddCsMethods(m, name, thunk, plans.Take(a).ToList(), ret, a, useDefaults: false);
                }
            }
        }

        EmitOverloads(ps, "");
        // A transient argument (transientArgs) also gets one overload per constructor, built in the thunk for the call.
        for (var i = 0; i < ps.Count && i < types.Count; i++)
        {
            if (TransientClass(types[i]) is not { } transient) continue;
            var variant = 0;
            foreach (var composite in ExpandTransient(transient, ps[i].Name, ps[i].Index))
            {
                var plans = ps.ToList();
                plans[i] = composite;
                EmitOverloads(plans, $"_t{i}_{variant++}");
            }
        }
        if (op is { Kind: not "named" }) RegisterOperator(m, op);
    }

    ClassModel? TransientClass(TRef t) => t switch
    {
        TLRef { ConstElem: true, Elem: TClass c } when config.TransientArgs.Contains(c.Class.CppName) => c.Class,
        _ => null,
    };

    int _transientIndex = 1000;

    /// <summary>One composite parameter per public constructor of a transient type; nested transient types expand too.</summary>
    IEnumerable<ParamPlan> ExpandTransient(ClassModel cls, string name, int index)
    {
        foreach (var ctor in cls.Cpp.Constructors)
        {
            if (!IsPublicFn(ctor) || (ctor.Flags & CppFunctionFlags.Deleted) != 0 || ctor.Parameters.Count == 0) continue;
            if (ctor.Parameters.Count == 1 && _types.Resolve(ctor.Parameters[0].Type).Type switch { TLRef { Elem: TClass a } => a.Class, TRRef { Elem: TClass b } => b.Class, _ => null } == cls) continue;
            List<List<ParamPlan>> alternatives;
            try
            {
                alternatives = ctor.Parameters.Select(cp =>
                {
                    var (t, _) = _types.Resolve(cp.Type);
                    if (TransientClass(t) is { } inner)
                        return ExpandTransient(inner, cp.Name, _transientIndex++).ToList();
                    var plan = Marshal.Param(t, cp.Name, _transientIndex++, DefaultOf(cp), null);
                    if (IntEnum($"{cls.CppName}::{cls.Cpp.Name}:{cp.Name}", cp.Type) is { } e) AsEnum(plan, e);
                    return new List<ParamPlan> { plan };
                }).ToList();
            }
            catch (UnsupportedException)
            {
                continue;
            }
            if (alternatives.Any(a => a.Count == 0)) continue;
            IEnumerable<List<ParamPlan>> combos = [[]];
            foreach (var alt in alternatives)
                combos = combos.SelectMany(c => alt.Select(a => c.Append(a).ToList())).ToList();
            foreach (var children in combos)
            {
                var composite = new ParamPlan { Name = name, Index = index };
                var pub = new List<(string Modifier, string Type, string Name, string? Default)>();
                foreach (var ch in children)
                {
                    composite.CParams.AddRange(ch.CParams);
                    composite.CppPre.AddRange(ch.CppPre);
                    composite.CppPost.AddRange(ch.CppPost);
                    composite.RawParams.AddRange(ch.RawParams);
                    composite.RawArgs.AddRange(ch.RawArgs);
                    composite.CsPre.AddRange(ch.CsPre);
                    composite.CsFixed.AddRange(ch.CsFixed);
                    composite.CsPost.AddRange(ch.CsPost);
                    composite.CsAfter.AddRange(ch.CsAfter);
                    if (!ch.Hidden) pub.AddRange(ch.PubParams ?? [(ch.PubModifier, ch.PubType, ch.Name, ch.CsDefault)]);
                }
                composite.CppArg = $"{cls.CppName}({string.Join(", ", children.Select(ch => ch.CppArg))})";
                composite.PubParams = pub;
                yield return composite;
            }
        }
    }

    static bool IsPublicFn(CppFunction f) => f.Visibility is CppVisibility.Public or CppVisibility.Default;

    void ApplyNullability(MemberModel m, ReturnPlan ret)
    {
        if (config.NonNull.Contains(m.CppQualified, m.Signature) && ret.PubType.EndsWith("?", StringComparison.Ordinal))
        {
            ret.PubType = ret.PubType.TrimEnd('?');
            if (ret.CsReturn != null && !ret.CsReturn.EndsWith("!", StringComparison.Ordinal)) ret.CsReturn += "!";
        }
        else if (config.Nullable.Contains(m.CppQualified, m.Signature) && ret.Wrapper != null && !ret.PubType.EndsWith("?", StringComparison.Ordinal))
        {
            ret.PubType += "?";
            if (ret.CsReturn != null) ret.CsReturn = ret.CsReturn.TrimEnd('!');
        }
    }

    public Dictionary<string, CallbackSig> CallbackSigs { get; } = new(StringComparer.Ordinal);

    CallbackSig Sig(TRef ret, List<TRef> nativeArgs, int ctxIndex, bool oneShot)
    {
        foreach (var a in nativeArgs.Select((t, i) => (t, i)).Where(x => x.i != ctxIndex).Append((ret, -1)))
            if (!(a.Item1 is TVoid && a.Item2 == -1) && !Callbacks.IsSupported(a.Item1))
                throw new UnsupportedException("callback argument type " + a.Item1.Cpp);
        if (Callbacks.NeedsConversion(ret)) throw new UnsupportedException("callback returning " + ret.Cpp);
        var key = $"{ret.Cpp}({string.Join(",", nativeArgs.Select(a => a.Cpp))})#{ctxIndex}#{oneShot}";
        if (CallbackSigs.TryGetValue(key, out var existing)) return existing;
        var sig = new CallbackSig { Id = Naming.Hash8(key), Ret = ret, NativeArgs = nativeArgs, CtxIndex = ctxIndex, OneShot = oneShot };
        CallbackSigs[key] = sig;
        return sig;
    }

    ParamPlan CallbackParam(TRef t, CppParameter p, int index)
    {
        var name = Naming.Param(p.Name, index);
        var c = "p" + index;
        var plan = new ParamPlan { Name = name, Index = index };
        if (t is TLRef { Elem: TTemplate lf }) t = lf;
        if (t is TTemplate { Kind: "function" } tf)
        {
            if (tf.Arg0 is not TFnPtr f) throw new UnsupportedException("std::function without a signature");
            var native = new List<TRef> { new TPtr(new TVoid(), false) };
            native.AddRange(f.Params);
            var sig = Sig(f.Ret, native, 0, oneShot: false);
            plan.CParams.Add(($"nskia::function_adapter<{tf.Cpp}>::callback", c));
            plan.CParams.Add(("void*", c + "_ctx"));
            plan.CParams.Add(("nskia::fn_t<void, void*>*", c + "_rel"));
            plan.CppArg = $"nskia::make_function<{tf.Cpp}>({c}, {c}_ctx, {c}_rel)";
            plan.RawParams.Add(("void*", name));
            plan.RawParams.Add(("nint", Naming.Param(p.Name, index).TrimStart('@') + "Context"));
            plan.RawParams.Add(("void*", Naming.Param(p.Name, index).TrimStart('@') + "Release"));
            plan.Callback = sig;
            var rawName = name.TrimStart('@');
            plan.PubParams =
            [
                ("", sig.UnmanagedType, name, null),
                ("", "nint", rawName + "Context", null),
                ("", "delegate* unmanaged<nint, void>", rawName + "Release", null),
            ];
            plan.RawArgs.AddRange([$"(void*){name}", rawName + "Context", $"(void*){rawName}Release"]);
            var tp = "T" + Naming.Pascal(rawName) + "State";
            plan.ConvenienceTypeParam = tp;
            plan.ConveniencePubParams = [("", tp, rawName + "State", null), ("", sig.DelegateType(tp) + "?", name, null)];
            plan.ConvenienceCsPre.Add($"var __cb{index} = {name} is null ? 0 : {Marshal.Rt}.{sig.ClassName}.Create({rawName}State, {name});");
            plan.ConvenienceRawArgs = [$"__cb{index} == 0 ? null : {Marshal.Rt}.{sig.ClassName}.DispatchPointer", $"__cb{index}", $"{Marshal.Rt}.{sig.ClassName}.ReleasePointer"];
            plan.RawOmitArgs = ["null", "0", "null"];
            plan.Alloc = "delegate";
            return plan;
        }

        var fnType = t is TPtr { Elem: TFnPtr pf } ? pf : (TFnPtr)t;
        static bool Spellable(TRef r) => r switch
        {
            TUnsupported => false,
            TPtr x => Spellable(x.Elem),
            TLRef x => Spellable(x.Elem),
            TRRef x => Spellable(x.Elem),
            TTemplate x => x.Args.All(Spellable),
            TFnPtr x => Spellable(x.Ret) && x.Params.All(Spellable),
            _ => true,
        };
        if (!Spellable(fnType)) throw new UnsupportedException("callback with an unsupported type in its signature");
        if (!Callbacks.IsSupported(fnType.Ret) && fnType.Ret is not TVoid || Callbacks.NeedsConversion(fnType.Ret) && !Callbacks.IsReturnConvertible(fnType.Ret)
            || fnType.Params.Any(a => !Callbacks.IsSupported(a)))
        {
            // The signature has no C# unmanaged equivalent (for example an sk_sp return): pass the raw pointer.
            plan.CParams.Add(($"{fnType.Cpp}*", c));
            plan.CppArg = c;
            plan.RawParams.Add(("void*", name));
            plan.PubParams = [("", "nint", name, null)];
            plan.RawArgs.Add($"(void*){name}");
            plan.RawOmitArgs = ["null"];
            return plan;
        }
        var oneShot = (p.Name + " " + p.Type.GetDisplayName()).Contains("release", StringComparison.OrdinalIgnoreCase);
        // The context is a void*; a const void* is data (SkCodecs::Decoder::isFormat).
        var ctx = fnType.NamedContext ?? fnType.Params.Select((a, i) => (a, i)).Where(x => x.a is TPtr { Elem: TVoid, ConstElem: false }).Select(x => x.i).DefaultIfEmpty(-1).First();
        if (fnType.Params.Any(Callbacks.NeedsConversion) && (ctx != 0 || fnType.Ret is not TVoid) || Callbacks.NeedsConversion(fnType.Ret) || _staticFieldCallback && ctx < 0)
        {
            // No leading context, or a converted result: a C++ trampoline per binding site keeps the C# dispatcher in a
            // static slot, and the convenience overload keeps the delegate in a static field.
            var site = (_site?.Signature ?? "") + ":" + p.Name;
            var id = Naming.Hash8(site);
            var slot = Convert.ToInt32(id[..7], 16);
            var sTramp = $"nskia::static_trampoline<{fnType.Cpp}, {slot}>";
            var sSig = new StaticCallbackSig { Id = id, Site = site, Ret = fnType.Ret, Args = fnType.Params.ToList() };
            StaticCallbacks[id] = sSig;
            var rawTypes = fnType.Params.Select(Callbacks.RawType).Append(fnType.Ret is TVoid ? "void" : Callbacks.RawType(fnType.Ret));
            plan.CParams.Add(($"{sTramp}::callback", c));
            plan.CppArg = $"({sTramp}::fn = {c}, {c} ? &{sTramp}::invoke : nullptr)";
            plan.RawParams.Add(("void*", name));
            plan.PubParams = [("", $"delegate* unmanaged<{string.Join(", ", rawTypes)}>", name, null)];
            plan.RawArgs.Add($"(void*){name}");
            plan.RawOmitArgs = ["null"];
            plan.IsStaticCallback = true;
            var sPub = fnType.Params.Select(Callbacks.PubType).ToList();
            var sDel = fnType.Ret is TVoid
                ? (sPub.Count == 0 ? "global::System.Action" : $"global::System.Action<{string.Join(", ", sPub)}>")
                : $"global::System.Func<{string.Join(", ", sPub.Append(Callbacks.PubType(fnType.Ret)))}>";
            plan.ConveniencePubParams = [("", sDel + "?", name, null)];
            plan.ConvenienceCsPre.Add($"{Marshal.Rt}.{sSig.ClassName}.Handler = {name};");
            plan.ConvenienceRawArgs = [$"{name} is null ? null : {Marshal.Rt}.{sSig.ClassName}.DispatchPointer"];
            plan.Alloc = "delegate";
            return plan;
        }
        if (fnType.Params.Any(Callbacks.NeedsConversion))
        {
            // Owned arguments (unique_ptr, sk_sp) go through a one-shot C++ trampoline that converts them to pointers.
            var tramp = $"nskia::c_trampoline<{fnType.Cpp}>";
            var tSig = Sig(fnType.Ret, fnType.Params.ToList(), 0, oneShot: true);
            plan.CParams.Add(($"{tramp}::callback", c));
            plan.CppArg = $"{c} ? &{tramp}::invoke : nullptr";
            plan.Trampoline = tramp;
            plan.RawParams.Add(("void*", name));
            plan.PubParams = [("", tSig.UnmanagedType, name, null)];
            plan.RawArgs.Add($"(void*){name}");
            plan.RawOmitArgs = ["null"];
            plan.Callback = tSig;
            var tName = name.TrimStart('@');
            var ttp = "T" + Naming.Pascal(tName) + "State";
            plan.ConvenienceTypeParam = ttp;
            plan.ConveniencePubParams = [("", ttp, tName + "State", null), ("", tSig.DelegateType(ttp), name, null)];
            plan.ConvenienceCsPre.Add($"var __cb{index} = {Marshal.Rt}.{tSig.ClassName}.Create({tName}State, {name});");
            plan.ConvenienceRawArgs = [$"{Marshal.Rt}.{tSig.ClassName}.DispatchPointer"];
            plan.Alloc = "delegate";
            return plan;
        }
        var cbSig = ctx >= 0 ? Sig(fnType.Ret, fnType.Params.ToList(), ctx, oneShot) : null;
        var unmanaged = $"delegate* unmanaged<{string.Join(", ", fnType.Params.Select(Callbacks.RawType).Append(Callbacks.RawType(fnType.Ret)))}>";
        plan.CParams.Add(($"{fnType.Cpp}*", c));
        plan.CppArg = c;
        plan.RawParams.Add(("void*", name));
        plan.PubParams = [("", unmanaged, name, null)];
        plan.RawArgs.Add($"(void*){name}");
        plan.RawOmitArgs = ["null"];
        plan.Callback = cbSig;
        if (cbSig != null)
        {
            var rawName = name.TrimStart('@');
            var tp = "T" + Naming.Pascal(rawName) + "State";
            plan.ConvenienceTypeParam = tp;
            plan.ConveniencePubParams = [("", tp, rawName + "State", null), ("", cbSig.DelegateType(tp), name, null)];
            plan.ConvenienceCsPre.Add($"var __cb{index} = {Marshal.Rt}.{cbSig.ClassName}.Create({rawName}State, {name});");
            plan.ConvenienceRawArgs = [$"{Marshal.Rt}.{cbSig.ClassName}.DispatchPointer"];
            if (!oneShot) plan.ConvenienceCsPost.Add($"{Marshal.Rt}.{cbSig.ClassName}.Free(__cb{index});");
            plan.Alloc = "delegate";
        }
        return plan;
    }

    /// <summary>Pairs a C callback that has a void* context with the function's void* context parameter.</summary>
    static void PairCallbackContexts(List<ParamPlan> ps, List<TRef> types)
    {
        for (var i = 0; i < ps.Count; i++)
        {
            var cb = ps[i];
            if (cb.IsStaticCallback || cb.Callback == null || cb.Callback.NativeArgs.Count > 0 && cb.ConvenienceRawArgs is { Count: 3 }) continue;
            if (cb.ConveniencePubParams == null) continue;
            int? ctx = null;
            foreach (var j in new[] { i + 1, i - 1 })
                if (j >= 0 && j < ps.Count && types[j] is TPtr { Elem: TVoid, ConstElem: false } && ps[j].Callback == null && !ps[j].IsCallbackContext)
                {
                    ctx = j;
                    break;
                }
            if (ctx == null)
            {
                cb.ConveniencePubParams = null;
                cb.ConvenienceTypeParam = null;
                continue;
            }
            var ctxPlan = ps[ctx.Value];
            if (cb.Trampoline != null) ctxPlan.CppArg = $"{cb.Trampoline}::make_ctx({cb.CParams[0].Name}, {ctxPlan.CppArg})";
            ctxPlan.IsCallbackContext = true;
            ctxPlan.ConvenienceRawArgs = [$"(void*)__cb{cb.Index}"];
            ctxPlan.ConveniencePubParams = [];
        }
        // A C callback without a paired context keeps only the raw overload.
        foreach (var p in ps)
            if (p.Callback != null && p.ConvenienceRawArgs is { Count: 1 } && !ps.Any(x => x.IsCallbackContext && x.ConvenienceRawArgs![0] == $"(void*)__cb{p.Index}"))
            {
                p.ConveniencePubParams = null;
                p.ConvenienceTypeParam = null;
            }
    }

    /// <summary>The default argument of a parameter. CppAst reports the bound of an array parameter (T x[4]) as its init expression.</summary>
    public static CppExpression? DefaultOf(CppParameter p)
    {
        var t = p.Type;
        while (t is CppQualifiedType q) t = q.ElementType;
        return t is CppArrayType ? null : p.InitExpression;
    }

    // ------------------------------------------------------------------ operators

    /// <summary>An operator bound to C#: ==/!= on a value class, [] as an indexer, arithmetic on blittable structs.</summary>
    sealed record OperatorInfo(string Kind, string Token, string Helper, ClassModel Target, bool Unary);

    /// <summary>C# operator declarations and indexers, emitted inside their target type.</summary>
    public Dictionary<TypeModel, List<string>> OperatorDecls { get; } = new();

    readonly Dictionary<ClassModel, (string Type, string IndexType, string Getter, string? Setter)> _indexers = new();

    static readonly Dictionary<string, string> OperatorNames = new()
    {
        ["=="] = "eq", ["!="] = "ne", ["[]"] = "index", ["+"] = "add", ["-"] = "sub", ["*"] = "mul", ["/"] = "div",
        ["+="] = "add_assign", ["-="] = "sub_assign", ["*="] = "mul_assign", ["/="] = "div_assign",
        ["="] = "assign", ["()"] = "call", ["->"] = "arrow", ["++"] = "inc",
        ["|"] = "or", ["&"] = "and", ["^"] = "xor", ["~"] = "not", ["|="] = "or_assign", ["&="] = "and_assign", ["<"] = "lt",
    };

    /// <summary>Operators bound as named methods: assignment, call, dereference and increment.</summary>
    static readonly Dictionary<string, string> NamedOperators = new()
    {
        ["="] = "Assign", ["()"] = "Invoke", ["->"] = "Get", ["++"] = "Next",
    };

    static ClassModel? OperandClass(TRef t) => t switch
    {
        TClass c => c.Class,
        TLRef { Elem: TClass c } => c.Class,
        _ => null,
    };

    OperatorInfo? ClassifyOperator(MemberModel m, CppFunction fn)
    {
        var token = fn.Name.Substring("operator".Length).Trim();
        if (!OperatorNames.ContainsKey(token)) throw new UnsupportedException("operator overload");
        var member = m.Kind == MemberKind.Method;
        var operands = new List<TRef>();
        if (member) operands.Add(new TClass((ClassModel)m.Owner));
        operands.AddRange(fn.Parameters.Select(p => _types.Resolve(p.Type).Type));
        var classes = operands.Select(OperandClass).ToList();
        bool IsStruct(ClassModel? c) => c is { Kind: ClassKind.Blittable };
        var helper = $"__op_{OperatorNames[token]}";

        if (token is "|" or "&" or "^" or "~" or "|=" or "&=" && operands.All(o => o is TEnum or TLRef { Elem: TEnum } or TUnsupported or TClass { Class.IsSpecialization: true }))
        {
            m.Fail(DeclState.Manual, "C# [Flags] enums have bitwise operators");
            return null;
        }
        if (token == "<")
        {
            m.Fail(DeclState.Manual, "an ordering for C++ containers");
            return null;
        }
        if (token == "+=" && classes[0]?.CppName == "SkString")
        {
            m.Fail(DeclState.Manual, "SkString.Append");
            return null;
        }
        if (token == "=" && member && classes[0] is { Kind: ClassKind.Blittable })
        {
            m.Fail(DeclState.Manual, "C# assignment copies the struct");
            return null;
        }
        if (token == "=" && member && classes[0] is { Kind: ClassKind.ValueClass, IsCopyAssignable: true } && classes.Count == 2 && classes[1] == classes[0])
        {
            m.Fail(DeclState.Manual, "CopyFrom");
            return null;
        }
        // Unary * on an iterator or smart handle is its value; binary * stays arithmetic.
        if (token == "*" && member && fn.Parameters.Count == 0) return new OperatorInfo("named", token, "Get", (ClassModel)m.Owner, true);
        if (NamedOperators.TryGetValue(token, out var named))
        {
            if (!member || token == "++" && fn.Parameters.Count != 0) throw new UnsupportedException("operator overload");
            return new OperatorInfo("named", token, named, (ClassModel)m.Owner, fn.Parameters.Count == 0);
        }

        if (token is "+=" or "-=" or "*=" or "/=")
        {
            if (classes.Any(IsStruct))
            {
                m.Fail(DeclState.Manual, "C# derives compound assignment from the binary operator");
                return null;
            }
            throw new UnsupportedException("operator overload");
        }
        if (token is "==" or "!=")
        {
            if (operands.Count != 2 || classes[0] == null || classes[0] != classes[1]) throw new UnsupportedException("operator overload");
            var target = classes[0]!;
            if (target.CppName == "SkString") throw new UnsupportedException("SkString parameters are C# strings; use string equality");
            if (target.Kind is ClassKind.Blittable or ClassKind.Mirror)
            {
                m.Fail(DeclState.Manual, "byte-wise ==, != and Equals of the C# struct");
                return null;
            }
            if (token == "!=")
            {
                m.Fail(DeclState.Manual, "C# != is the negation of ==");
                return null;
            }
            return new OperatorInfo("eq", "==", helper, target, false);
        }
        if (token == "[]")
        {
            if (!member || fn.Parameters.Count != 1 || operands[1] is not TPrim { IsBool: false }) throw new UnsupportedException("operator overload");
            var (ret, _) = _types.Resolve(fn.ReturnType);
            var owner = (ClassModel)m.Owner;
            if (m.IsConstMethod && ret is TPrim or TEnum) return new OperatorInfo("index", "[]", "__op_index", owner, false);
            if (!m.IsConstMethod && ret is TLRef { ConstElem: false, Elem: TPrim or TEnum }) return new OperatorInfo("indexset", "[]", "__op_index_set", owner, false);
            throw new UnsupportedException("operator overload");
        }
        // Arithmetic: at least one operand is a blittable struct, which hosts the C# operator.
        if (!(operands.Count == 2 || operands.Count == 1 && token == "-")) throw new UnsupportedException("operator overload");
        var host = classes.FirstOrDefault(IsStruct) ?? throw new UnsupportedException("operator overload");
        return new OperatorInfo("arith", token, operands.Count == 1 ? "__op_neg" : helper, host, operands.Count == 1);
    }

    void BuildIndexSetter(MemberModel m, CppFunction fn, OperatorInfo op)
    {
        var owner = (ClassModel)m.Owner;
        var (indexType, _) = _types.Resolve(fn.Parameters[0].Type);
        var (ret, _) = _types.Resolve(fn.ReturnType);
        var elem = ((TLRef)ret).Elem;
        var index = Marshal.Param(indexType, "index", 0, null, null);
        var value = Marshal.Param(elem, "value", 1, null, null);
        var plan = new ReturnPlan { CppBody = _ => $"(*self)[{index.CppArg}] = {value.CppArg};" };
        var thunk = MakeThunk(m, [index, value], plan, 1, overloadAware: true, suffix: "_set");
        var cs = Emit(m, op.Helper, thunk, [index, value], [], plan, false, false);
        cs.Visibility = "internal";
        var existing = _indexers.GetValueOrDefault(owner);
        _indexers[owner] = (existing.Type ?? value.PubType, existing.IndexType ?? index.PubType, existing.Getter, op.Helper);
    }

    void RegisterOperator(MemberModel m, OperatorInfo op)
    {
        var cs = m.CsMethods.FirstOrDefault(c => c.Name == op.Helper && c.IsPrimary);
        if (cs == null) return;
        foreach (var c in m.CsMethods) c.Visibility = "internal";
        var target = op.Target;
        var t = target.CsFullName;
        string Call(string args) => cs.IsStatic
            ? (m.Owner == target ? "" : m.Owner.CsFullName + ".") + $"{cs.Name}({args})"
            : throw new InvalidOperationException();
        var decls = OperatorDecls.TryGetValue(target, out var list) ? list : OperatorDecls[target] = new List<string>();
        switch (op.Kind)
        {
            case "index":
            {
                var existing = _indexers.GetValueOrDefault(target);
                _indexers[target] = (cs.ReturnType, cs.Params[0].Type, cs.Name, existing.Setter);
                return;
            }
            case "eq":
                if (decls.Any(d => d.Contains("operator ==", StringComparison.Ordinal))) return;
                var eq = cs.IsStatic ? Call("left, right") : "left.__op_eq(right)";
                decls.Add($"/// <summary>Value equality (C++ <c>operator==</c>).</summary>\npublic static bool operator ==({t}? left, {t}? right) => ReferenceEquals(left, right) || (left is not null && right is not null && {eq});");
                decls.Add($"/// <summary>Value inequality (C++ <c>operator==</c>).</summary>\npublic static bool operator !=({t}? left, {t}? right) => !(left == right);");
                decls.Add($"/// <summary>Value equality (C++ <c>operator==</c>).</summary>\npublic override bool Equals(object? obj) => obj is {t} other && this == other;");
                decls.Add("/// <summary>A constant: the native object is mutable, so its value cannot key a hash table.</summary>\npublic override int GetHashCode() => 0;");
                return;
            case "arith":
            {
                var ps = cs.Params.Select(p => p.Type).ToList();
                string decl;
                if (op.Unary)
                    decl = cs.IsStatic
                        ? $"public static {cs.ReturnType} operator -({ps[0]} value) => {Call("value")};"
                        : $"public static {cs.ReturnType} operator -({t} value) => value.{cs.Name}();";
                else if (cs.IsStatic)
                    decl = $"public static {cs.ReturnType} operator {op.Token}({ps[0]} left, {ps[1]} right) => {Call("left, right")};";
                else
                    decl = $"public static {cs.ReturnType} operator {op.Token}({t} left, {ps[0]} right) => left.{cs.Name}(right);";
                var key = decl.Substring(0, decl.IndexOf("=>", StringComparison.Ordinal));
                if (decls.Any(d => d.StartsWith(key, StringComparison.Ordinal) || d.Contains("\n" + key, StringComparison.Ordinal))) return;
                decls.Add($"/// <summary>C++ <c>{Xml(m.Signature)}</c>.</summary>\n{decl}");
                return;
            }
        }
    }

    static string Xml(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    void FinishIndexers()
    {
        foreach (var (cls, (type, indexType, getter, setter)) in _indexers)
        {
            if (getter == null) continue;
            var decls = OperatorDecls.TryGetValue(cls, out var list) ? list : OperatorDecls[cls] = new List<string>();
            var set = setter != null ? $" set => {setter}(index, value);" : "";
            decls.Add($"/// <summary>C++ <c>operator[]</c>.</summary>\npublic {type} this[{indexType} index] {{ get => {getter}(index);{set} }}");
        }
    }

    static bool IsSelfType(CppType t, ClassModel owner)
    {
        if (t is CppReferenceType r)
        {
            var e = r.ElementType is CppQualifiedType q ? q.ElementType : r.ElementType;
            return e is CppClass c && c.FullName == owner.CppName;
        }
        return t is CppUnexposedType u && u.Name.Replace(" ", "").TrimEnd('&') == owner.CppName.Replace(" ", "");
    }

    ReturnPlan ConstructorReturn(ClassModel owner)
    {
        var plan = new ReturnPlan();
        if (owner.IsRefCounted)
        {
            // Ref-counted types are never constructed with C# new: the constructor becomes a static Create factory.
            plan.CRet = $"{owner.CppName}*";
            plan.CppBody = call => $"return {call};";
            plan.RawRet = "nint";
            plan.PubType = owner.CsFullName;
            plan.CsCall = call => $"var __r = {call};";
            plan.CsReturn = $"{owner.CsFullName}.Adopt(__r)!";
            plan.Alloc = "wrapper";
            plan.Wrapper = owner;
            plan.OwningWrapper = true;
            return plan;
        }
        if (owner.Kind == ClassKind.Blittable)
        {
            plan.COutParams.Add(($"{owner.CppName}*", "__ret"));
            plan.CppBody = call => $"*__ret = {call};";
            plan.RawOutParams.Add(($"{owner.CsFullName}*", "__ret"));
            plan.PubType = owner.CsFullName;
            plan.CsPre.Add($"{owner.CsFullName} __ret;");
            plan.RawOutArgs.Add("&__ret");
            plan.CsCall = call => call + ";";
            plan.CsReturn = "__ret";
            return plan;
        }
        plan.CRet = $"{owner.CppName}*";
        plan.CppBody = call => $"return {call};";
        plan.RawRet = "nint";
        plan.PubType = owner.CsFullName;
        plan.CsCall = call => $"var __r = {call};";
        plan.CsReturn = "__r";
        plan.Alloc = "wrapper";
        plan.Wrapper = owner;
        plan.OwningWrapper = true;
        return plan;
    }

    static readonly HashSet<string> CountNames = ["count", "n", "len", "length", "size", "numPoints", "numPts"];

    void ApplySpanPairs(MemberModel m, CppFunction fn, List<ParamPlan> ps, List<TRef> types)
    {
        string? configured = config.SpanPairs.TryMatch(m.CppQualified, m.Signature, out var pair) ? pair : null;
        if (configured != null && configured.Contains('='))
        {
            SharedCounts(fn, ps, types, configured);
            return;
        }
        for (var i = 0; i + 1 < ps.Count; i++)
        {
            if (types[i] is not TPtr ptr || types[i + 1] is not TPrim countType || countType.IsBool) continue;
            if (ptr.Elem is TPrim { IsChar: true } && ptr.ConstElem)
            {
                var lenName = fn.Parameters[i + 1].Name;
                if (lenName is "length" or "len" or "size" or "byteLength" or "textLength" or "strLen" or "numBytes" || lenName.EndsWith("Length", StringComparison.Ordinal) || lenName.EndsWith("Len", StringComparison.Ordinal))
                {
                    var str = Marshal.StringPair(fn.Parameters[i].Name, i);
                    str.CParams.RemoveAt(1);
                    str.RawParams.RemoveAt(1);
                    str.RawArgs.RemoveAt(1);
                    str.CppArg = $"p{i}";
                    ps[i] = str;
                    var len = ps[i + 1];
                    len.Hidden = true;
                    len.RawArgs.Clear();
                    len.RawArgs.Add($"({countType.CsRaw})__s{i}.Length");
                    len.RawOmitArgs = null;
                    i++;
                }
                continue;
            }
            var countName = fn.Parameters[i + 1].Name;
            var isVoid = ptr.Elem is TVoid;
            bool byRule;
            if (isVoid)
                byRule = countName is "length" or "size" or "len" or "byteLength" or "byteSize" || countName.EndsWith("Size", StringComparison.Ordinal) || countName.EndsWith("Length", StringComparison.Ordinal);
            else
                byRule = Marshal.IsElementBlittable(ptr.Elem) && (CountNames.Contains(countName) || countName.EndsWith("Count", StringComparison.Ordinal) && CountNamesPointer(countName, fn.Parameters[i].Name) || countName.StartsWith("num", StringComparison.Ordinal));
            if (countName.StartsWith("elem", StringComparison.Ordinal) || countName.StartsWith("element", StringComparison.Ordinal)) byRule = false;
            var byConfig = configured != null && configured == $"{fn.Parameters[i].Name},{countName}";
            if (!byRule && !byConfig) continue;
            if (!isVoid && !Marshal.IsElementBlittable(ptr.Elem)) continue;
            Marshal.MakeSpanPair(ps[i], ptr, ps[i + 1], countType);
            // (const void* text, size_t byteLength, SkTextEncoding encoding): a string overload passes UTF-16.
            if (isVoid && ptr.ConstElem && i + 2 < ps.Count && types[i + 2] is TEnum { Enum.CppName: "SkTextEncoding" })
            {
                ps[i].TextEncoding = ps[i + 2];
                ps[i + 2].IsTextEncoding = true;
            }
            // A preceding pointer with the same element type shares the count (mapPoints(dst, src, count)).
            if (i > 0 && types[i - 1] is TPtr prev && prev.Elem == ptr.Elem && !ps[i - 1].Hidden)
            {
                var prevPlan = ps[i - 1];
                var dummy = new ParamPlan { Name = "__unused", Index = -1 };
                Marshal.MakeSpanPair(prevPlan, prev, dummy, countType);
                prevPlan.CsPre.Add($"if ({prevPlan.Name}.Length < {ps[i].Name}.Length) throw new global::System.ArgumentException(\"Destination is shorter than the source.\", nameof({prevPlan.Name}));");
            }
            i++;
        }
    }

    /// <summary>"levelsCount" counts "runLevels"; "indexCount" does not count "colors". A bare "count" counts anything.</summary>
    static bool CountNamesPointer(string countName, string pointerName)
    {
        var prefix = countName.Substring(0, countName.Length - "Count".Length);
        if (prefix.Length == 0) return true;
        var singular = pointerName.EndsWith("ices", StringComparison.Ordinal) ? pointerName[..^4] : pointerName.TrimEnd('s');
        return pointerName.Contains(prefix, StringComparison.OrdinalIgnoreCase) || prefix.Contains(singular, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// "count=ptrA,ptrB;count2=ptrC": each count parameter is the length of the spans named after it. The first span
    /// sets the count; the others are empty (passed as null) or have the same length.
    /// </summary>
    void SharedCounts(CppFunction fn, List<ParamPlan> ps, List<TRef> types, string configured)
    {
        int IndexOf(string name)
        {
            var i = fn.Parameters.ToList().FindIndex(p => p.Name == name);
            return i >= 0 ? i : throw new InvalidOperationException($"spanPairs: {fn.Name} has no parameter {name}");
        }
        foreach (var group in configured.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var (countName, pointers) = (group[..group.IndexOf('=')].Trim(), group[(group.IndexOf('=') + 1)..].Split(',', StringSplitOptions.TrimEntries));
            if (fn.Parameters.All(p => p.Name != countName)) continue;
            var c = IndexOf(countName);
            if (types[c] is not TPrim countType) throw new InvalidOperationException($"spanPairs: {fn.Name}.{countName} is not a number");
            var first = -1;
            foreach (var name in pointers)
            {
                var p = IndexOf(name);
                if (types[p] is not TPtr ptr || !Marshal.IsElementBlittable(ptr.Elem)) throw new UnsupportedException($"spanPairs: {name} is not a pointer to blittable elements");
                if (first < 0)
                {
                    Marshal.MakeSpanPair(ps[p], ptr, ps[c], countType);
                    first = p;
                    continue;
                }
                Marshal.MakeSpanPair(ps[p], ptr, new ParamPlan { Name = "__unused", Index = -1 }, countType);
                ps[p].CsPre.Add($"if ({ps[p].Name}.Length != 0 && {ps[p].Name}.Length != {ps[first].Name}.Length) throw new global::System.ArgumentException(\"Expected an empty span or {ps[first].Name}.Length elements.\", nameof({ps[p].Name}));");
            }
        }
    }

    // ------------------------------------------------------------------ thunks

    string ThunkBase(MemberModel m)
    {
        var scope = m.Owner switch
        {
            ClassModel c => c.CIdent,
            StaticClassModel { IsNamespace: true } s => Naming.CIdent(s.CppName),
            _ => "",
        };
        var name = m.Kind == MemberKind.Constructor ? "new" : m.Fn?.Name ?? m.Field!.Name;
        if (name.StartsWith("operator", StringComparison.Ordinal) && OperatorNames.TryGetValue(name.Substring(8).Trim(), out var opName))
            name = "op_" + opName;
        return scope.Length > 0 ? $"nskia_{scope}_{name}" : $"nskia_{Naming.CIdent(m.CppQualified.Replace(m.Fn?.Name ?? m.Field!.Name, name))}";
    }

    bool IsOverloaded(MemberModel m)
    {
        var baseName = ThunkBase(m);
        return MembersOf(m.Owner).Count(o => o != m && o.Fn != null && ThunkBase(o) == baseName) > 0;
    }

    ThunkModel MakeThunk(MemberModel m, List<ParamPlan> ps, ReturnPlan ret, int arity, bool overloadAware, string suffix = "")
    {
        var baseName = ThunkBase(m) + suffix;
        var fullArity = m.Fn?.Parameters.Count ?? 0;
        var name = baseName;
        if (IsOverloaded(m) || arity != fullArity || _thunkNames.Contains(name))
            name = baseName + "_" + Naming.Hash8(m.Signature + "#" + arity);
        if (!_thunkNames.Add(name))
            name = baseName + "_" + Naming.Hash8(m.Signature + "#" + arity + "#" + m.Owner.CppName + "#" + suffix);
        if (!_thunkNames.Contains(name)) _thunkNames.Add(name);

        var t = new ThunkModel { Name = name, Module = m.Module, Header = m.Header };
        var owner = m.Owner as ClassModel;
        var hasSelf = !m.IsStatic && m.Kind is MemberKind.Method or MemberKind.Field;
        if (hasSelf && owner != null)
        {
            var isConst = m.IsConstMethod;
            switch (owner.Kind)
            {
                case ClassKind.Mirror:
                    t.CParams.Add(($"const nskia_{owner.CIdent}*", "self"));
                    t.RawParams.Add(($"global::Avalonia.NSkia.Interop.{owner.CsName}Twin*", "self"));
                    break;
                case ClassKind.Blittable:
                    t.CParams.Add(((isConst ? "const " : "") + owner.CppName + "*", "self"));
                    t.RawParams.Add(($"{owner.CsFullName}*", "self"));
                    break;
                default:
                    t.CParams.Add(((isConst ? "const " : "") + owner.CppName + "*", "self"));
                    t.RawParams.Add(("nint", "self"));
                    break;
            }
        }
        foreach (var p in ps)
        {
            t.CParams.AddRange(p.CParams);
            t.RawParams.AddRange(p.RawParams);
        }
        t.CParams.AddRange(ret.COutParams);
        t.RawParams.AddRange(ret.RawOutParams);
        t.CReturn = ret.CRet;
        t.RawReturn = ret.RawRet;

        foreach (var p in ps) t.Body.AddRange(p.CppPre);
        var args = string.Join(", ", ps.Where(p => p.CppArg.Length > 0).Select(p => p.CppArg));
        string call;
        if (m.Kind == MemberKind.Constructor)
            call = owner!.Kind == ClassKind.Blittable ? $"{owner.CppName}({args})"
                : owner.IsRefCounted ? $"sk_make_sp<{owner.CppName}>({args}).release()"
                : $"new {owner.CppName}({args})";
        else if (m.Kind == MemberKind.FreeFunction)
            // Friend operators defined in a class are found only by argument-dependent lookup.
            call = m.Fn!.Name.StartsWith("operator", StringComparison.Ordinal) ? $"{m.Fn.Name}({args})" : $"{m.CppCallee}({args})";
        else if (m.Kind is MemberKind.Constant or MemberKind.StaticField)
            call = m.CppCallee;
        else if (m.Kind == MemberKind.StaticMethod)
            call = $"{owner!.CppName}::{m.CppCallee}({args})";
        else if (owner!.Kind == ClassKind.Mirror)
            call = $"nskia::from_twin(*self).{m.CppCallee}({args})";
        else
            call = $"self->{m.CppCallee}({args})";

        var posts = ps.SelectMany(p => p.CppPost).ToList();
        if (posts.Count > 0)
        {
            if (ret.CRet == "void" && ret.COutParams.Count == 0)
            {
                t.Body.Add(call + ";");
                t.Body.AddRange(posts);
            }
            else
            {
                t.Body.Add($"auto __rv = {call};");
                t.Body.AddRange(posts);
                t.Body.Add(ret.CppBody("std::move(__rv)"));
            }
        }
        else t.Body.Add(ret.CppBody(call));
        if (ret.OwningWrapper && ret.Wrapper is { IsRefCounted: false } tracked)
            Track(t, tracked);

        t.Fast = config.FastFunctions.Contains(m.CppQualified, m.Signature);
        m.Thunks.Add(t);
        Thunks.Add(t);
        return t;
    }

    /// <summary>Counts an owned object handed to C# (NSKIA_TRACK_LIVE builds only).</summary>
    static void Track(ThunkModel t, ClassModel cls)
    {
        var last = t.Body[^1];
        if (!last.StartsWith("return ", StringComparison.Ordinal)) return;
        var expr = last.Substring("return ".Length).TrimEnd(';');
        t.Body[^1] = $"auto* __o = {expr};";
        t.Body.Add($"if (__o) NSKIA_TRACK(\"{cls.CppName}\", 1);");
        t.Body.Add("return __o;");
    }

    // ------------------------------------------------------------------ C# methods

    string CsName(MemberModel m)
    {
        if (config.Rename.TryMatch(m.CppQualified, m.Signature, out var renamed)) return renamed;
        if (m.Kind == MemberKind.Constructor) return m.Owner.CsName;
        var raw = m.Fn?.Name ?? m.Field!.Name;
        if (m.Kind is MemberKind.Field)
        {
            var fieldName = Naming.Field(raw);
            return fieldName == m.Owner.CsName || m.Owner.Nested.Any(n => n.CsName == fieldName) ? fieldName + "Value" : fieldName;
        }
        if (m.Kind is MemberKind.Constant or MemberKind.StaticField)
            return raw.Length > 1 && raw[0] == 'k' && char.IsUpper(raw[1]) ? Naming.Pascal(raw.Substring(1)) : Naming.Pascal(raw);
        // A free function drops its library prefix inside its class: SkColors.ColorSetARGB, Skcms.Parse.
        if (m.Kind == MemberKind.FreeFunction && !raw.StartsWith("operator", StringComparison.Ordinal))
        {
            if (raw.StartsWith("skcms_", StringComparison.Ordinal) && raw.Length > 6) return Naming.Pascal(raw.Substring(6));
            if (raw.Length > 2 && raw.StartsWith("Sk", StringComparison.Ordinal) && char.IsUpper(raw[2])) return Naming.Pascal(raw.Substring(2));
        }
        return Naming.Pascal(raw);
    }

    void AddCsMethods(MemberModel m, string name, ThunkModel thunk, List<ParamPlan> allPs, ReturnPlan ret, int arity, bool useDefaults)
    {
        var included = allPs.Take(arity).ToList();
        var omitted = allPs.Skip(arity).ToList();
        if (omitted.Any(p => p.RawOmitArgs == null) && thunk.RawParams.Count > 0 && omitted.Count > 0 &&
            thunk.CParams.Count != included.Sum(p => p.CParams.Count) + ret.COutParams.Count + (thunk.RawParams.Count > 0 && thunk.RawParams[0].Name == "self" ? 1 : 0))
            throw new UnsupportedException("default argument that is not a literal");

        var primary = Emit(m, name, thunk, included, omitted, ret, useDefaults, cstringRaw: false);
        if (included.Any(p => p.IsCString))
            Emit(m, name, thunk, included, omitted, ret, useDefaults: false, cstringRaw: true).IsPrimary = false;
        if (included.Any(p => p.IsUtf8Pair))
            Emit(m, name, thunk, included, omitted, ret, useDefaults: false, cstringRaw: false, utf8Spans: true).IsPrimary = false;
        if (included.Any(p => p.TextEncoding != null && included.Contains(p.TextEncoding)))
            Emit(m, name, thunk, included, omitted, ret, useDefaults, cstringRaw: false, utf16Text: true).IsPrimary = false;
        if (m.Kind != MemberKind.Constructor && included.Any(p => p.ConveniencePubParams != null && (p.Callback != null || p.IsStaticCallback)))
        {
            var conv = Emit(m, name, thunk, included, omitted, ret, useDefaults: false, cstringRaw: false, convenience: true);
            conv.IsPrimary = false;
            conv.Alloc = "delegate";
        }

        if (m.Kind is MemberKind.Constructor && !(m.Owner is ClassModel { IsRefCounted: true })) return;
        if (ret.OwningWrapper && !ret.IsValueCopy && ret.Wrapper != null)
            EmitInto(m, name, thunk, included, omitted, ret, useDefaults);
        if (ret.IsValueCopy && ret.Wrapper is { IsCopyAssignable: true } && m.Fn != null)
            EmitCopyInto(m, name, included, ret, arity, useDefaults);
        if (ret.PubType.EndsWith("[]", StringComparison.Ordinal) && ret.CRet == "nskia_vector*" && ret.CsReturn!.Contains(".NativeVector.Take<", StringComparison.Ordinal))
            EmitSpanDestination(m, name, thunk, included, omitted, ret, utf8: false, isVector: true);
        if (ret.CRet == "nskia_string*")
        {
            EmitSpanDestination(m, name, thunk, included, omitted, ret, utf8: false, isVector: false);
            EmitSpanDestination(m, name, thunk, included, omitted, ret, utf8: true, isVector: false);
        }
        _ = primary;
    }

    CsMethod NewMethod(MemberModel m, string name, ReturnPlan ret)
    {
        var refCtor = m.Kind == MemberKind.Constructor && m.Owner is ClassModel { IsRefCounted: true };
        var cs = new CsMethod
        {
            Name = refCtor ? "Create" : name, Member = m, ReturnType = ret.PubType, Ret = ret,
            IsStatic = m.IsStatic && m.Kind != MemberKind.Constructor || refCtor,
            Kind = m.Kind == MemberKind.Constructor && !refCtor ? CsMethodKind.Constructor : CsMethodKind.Method,
        };
        cs.Alloc = ret.Alloc;
        cs.ReadonlyStructMember = m.Owner is ClassModel { Kind: ClassKind.Blittable or ClassKind.Mirror } && m.IsConstMethod;
        return cs;
    }

    /// <summary>
    /// A blittable struct's method is called on a copy of the struct (const methods) or on a pinned pointer to it. A ref
    /// or span it returns into that struct is moved onto the struct itself, so that it stays valid and GC-tracked.
    /// </summary>
    static string IntoSelf(MemberModel m, ThunkModel thunk, CsMethod cs, ReturnPlan ret)
    {
        if (m.Owner is not ClassModel { Kind: ClassKind.Blittable } owner || cs.IsStatic || thunk.RawParams.Count == 0 || thunk.RawParams[0].Name != "self"
            || ret.RawRet is not { } raw || !raw.EndsWith('*'))
            return ret.CsReturn!;
        var elem = raw[..^1];
        var self = m.IsConstMethod ? "&__self" : "__self";
        var thisRef = m.IsConstMethod ? "ref global::System.Runtime.CompilerServices.Unsafe.AsRef(in this)" : "ref this";
        var rebased = $"ref {Marshal.Rt}.StructRef.Rebase<{owner.CsFullName}, {elem}>({thisRef}, {self}, __r)";
        if (ret.CsReturn == "ref *__r")
        {
            cs.UnscopedRef = true;
            return rebased;
        }
        var span = ret.CsReturn!.StartsWith("new global::System.ReadOnlySpan<", StringComparison.Ordinal) ? "CreateReadOnlySpan"
            : ret.CsReturn.StartsWith("new global::System.Span<", StringComparison.Ordinal) ? "CreateSpan" : null;
        if (span == null || !ret.CsReturn.EndsWith("(__r, checked((int)__len))", StringComparison.Ordinal)) return ret.CsReturn;
        cs.UnscopedRef = true;
        return $"global::System.Runtime.InteropServices.MemoryMarshal.{span}({rebased}, checked((int)__len))";
    }

    List<string> SelfArgs(MemberModel m, ThunkModel thunk, CsMethod cs, List<string> pre, List<string> fixeds, List<string> post)
    {
        var args = new List<string>();
        if (thunk.RawParams.Count == 0 || thunk.RawParams[0].Name != "self") return args;
        var owner = (ClassModel)m.Owner;
        switch (owner.Kind)
        {
            case ClassKind.Mirror:
                pre.Add("var __self = ToTwin();");
                args.Add("&__self");
                post.Add("KeepAlive();");
                break;
            case ClassKind.Blittable when m.IsConstMethod:
                pre.Add("var __self = this;");
                args.Add("&__self");
                break;
            case ClassKind.Blittable:
                fixeds.Add($"fixed ({owner.CsFullName}* __self = &this)");
                args.Add("__self");
                break;
            default:
                args.Add("Handle");
                post.Add("global::System.GC.KeepAlive(this);");
                break;
        }
        return args;
    }

    CsMethod Emit(MemberModel m, string name, ThunkModel thunk, List<ParamPlan> included, List<ParamPlan> omitted, ReturnPlan ret, bool useDefaults, bool cstringRaw, bool convenience = false, bool utf8Spans = false, bool utf16Text = false)
    {
        var cs = NewMethod(m, name, ret);
        var pre = new List<string>();
        var fixeds = new List<string>();
        var post = new List<string>();
        var after = new List<string>();
        var rawArgs = SelfArgs(m, thunk, cs, pre, fixeds, post);
        if (included.Any(p => p.IsCopiedWrapperSpan)) cs.Priority = -1;

        foreach (var p in included)
        {
            if (cstringRaw && p.IsCString)
            {
                cs.Params.Add(("", "byte*", p.Name, null));
                rawArgs.Add(p.Name);
                continue;
            }
            if (utf16Text && p.TextEncoding != null)
            {
                cs.Params.Add(("", "string", p.Name, null));
                pre.Add($"global::System.ArgumentNullException.ThrowIfNull({p.Name});");
                fixeds.Add($"fixed (char* __p{p.Index} = {p.Name})");
                rawArgs.Add($"(byte*)__p{p.Index}");
                continue;
            }
            if (utf16Text && p.IsTextEncoding)
            {
                rawArgs.Add("global::Avalonia.NSkia.SkTextEncoding.UTF16");
                continue;
            }
            if (utf16Text && p.Hidden && included.FirstOrDefault(x => x.TextEncoding != null) is { } text && p.RawArgs.Count == 1 && p.RawArgs[0].Contains($"{text.Name}.Length", StringComparison.Ordinal))
            {
                rawArgs.Add(p.RawArgs[0].Replace($"{text.Name}.Length", $"({text.Name}.Length * 2)"));
                continue;
            }
            if (utf8Spans && p.IsUtf8Pair)
            {
                // UTF-8 bytes from the caller, without a terminating NUL.
                cs.Params.Add(("", "global::System.ReadOnlySpan<byte>", p.Name, null));
                fixeds.Add($"fixed (byte* __p{p.Index} = {p.Name})");
                rawArgs.Add($"__p{p.Index}");
                if (p.RawParams.Count > 1) rawArgs.Add($"(nuint){p.Name}.Length");
                continue;
            }
            if (utf8Spans && p.Hidden && p.RawArgs.Count == 1 && p.RawArgs[0].Contains("__s", StringComparison.Ordinal))
            {
                var source = included.First(x => x.IsUtf8Pair && p.RawArgs[0].Contains($"__s{x.Index}.Length", StringComparison.Ordinal));
                rawArgs.Add(p.RawArgs[0].Replace($"__s{source.Index}.Length", $"{source.Name}.Length"));
                continue;
            }
            if (convenience && p.ConveniencePubParams != null)
            {
                cs.Params.AddRange(p.ConveniencePubParams);
                if (p.ConvenienceTypeParam != null) cs.TypeParams.Add(p.ConvenienceTypeParam);
                pre.AddRange(p.ConvenienceCsPre);
                rawArgs.AddRange(p.ConvenienceRawArgs!);
                post.AddRange(p.ConvenienceCsPost);
                continue;
            }
            if (p.PubParams != null)
            {
                cs.Params.AddRange(useDefaults ? p.PubParams : p.PubParams.Select(x => x with { Default = null }));
                pre.AddRange(p.CsPre);
                fixeds.AddRange(p.CsFixed);
                rawArgs.AddRange(p.RawArgs);
                post.AddRange(p.CsPost);
                after.AddRange(p.CsAfter);
                continue;
            }
            if (!p.Hidden)
                cs.Params.Add((p.PubModifier, p.PubType, p.Name, useDefaults ? p.CsDefault : null));
            pre.AddRange(p.CsPre);
            fixeds.AddRange(p.CsFixed);
            rawArgs.AddRange(p.RawArgs);
            post.AddRange(p.CsPost);
            after.AddRange(p.CsAfter);
            if (p.IsWrapper && cs.Alloc == "none") { }
        }
        var rawCount = thunk.RawParams.Count - ret.RawOutParams.Count;
        foreach (var p in omitted)
        {
            if (rawArgs.Count >= rawCount) break;
            rawArgs.AddRange(p.RawOmitArgs!);
        }
        rawArgs.AddRange(ret.RawOutArgs);
        if (useDefaults)
        {
            // Optional parameters must be trailing; drop defaults that precede a required parameter.
            var seenRequired = false;
            for (var i = cs.Params.Count - 1; i >= 0; i--)
            {
                if (cs.Params[i].Default == null || cs.Params[i].Modifier is "ref" or "out") seenRequired = true;
                else if (seenRequired) cs.Params[i] = cs.Params[i] with { Default = null };
            }
            for (var i = 0; i < cs.Params.Count; i++)
                if (cs.Params[i].Modifier is "ref" or "out")
                    cs.Params[i] = cs.Params[i] with { Default = null };
        }

        var call = $"global::Avalonia.NSkia.Interop.Native.{thunk.Module.NativeClass}.{thunk.RawName}({string.Join(", ", rawArgs)})";
        var body = new List<string>();
        if (config.DrainReleaseQueue.Contains(m.CppQualified, m.Signature))
            body.Add($"{Marshal.Rt}.ReleaseQueue.Drain();");
        body.AddRange(pre);
        body.AddRange(ret.CsPre.Where(l => !l.StartsWith("fixed", StringComparison.Ordinal)));
        var allFixed = fixeds.Concat(ret.CsPre.Where(l => l.StartsWith("fixed", StringComparison.Ordinal))).ToList();
        var inner = new List<string>();
        if (m.Kind == MemberKind.Constructor && ((ClassModel)m.Owner).Kind != ClassKind.Blittable && !((ClassModel)m.Owner).IsRefCounted)
        {
            inner.Add($"var __r = {call};");
            inner.AddRange(post);
            inner.AddRange(after);
            inner.Add("InitOwned(__r);");
        }
        else
        {
            inner.Add(ret.CsCall(call));
            inner.AddRange(post);
            inner.AddRange(after);
            if (ret.CsReturn != null) inner.Add($"return {IntoSelf(m, thunk, cs, ret)};");
        }
        if (allFixed.Count > 0)
        {
            body.AddRange(allFixed);
            body.Add("{");
            body.AddRange(inner.Select(l => "    " + l));
            body.Add("}");
        }
        else body.AddRange(inner);
        cs.Body.AddRange(body);
        if (included.Any(p => p.Consumes)) cs.Alloc = cs.Alloc == "none" ? "none" : cs.Alloc;
        if (cs.Alloc == "wrapper" && m.Kind != MemberKind.Constructor) cs.AllocAlternative = name + "Into";
        if (m.Kind == MemberKind.Constructor && ret.Wrapper == null) cs.Ret = new ReturnPlan { Wrapper = m.Owner as ClassModel, Alloc = "wrapper" };
        m.CsMethods.Add(cs);
        return cs;
    }

    void EmitInto(MemberModel m, string name, ThunkModel thunk, List<ParamPlan> included, List<ParamPlan> omitted, ReturnPlan ret, bool useDefaults)
    {
        var intoRet = new ReturnPlan
        {
            PubType = "bool",
            CsCall = c => $"var __r = {c};",
            CsReturn = "destination.Reset(__r)",
            Alloc = "none",
        };
        intoRet.RawOutArgs.AddRange(ret.RawOutArgs);
        intoRet.RawOutParams.AddRange(ret.RawOutParams);
        intoRet.CsPre.AddRange(ret.CsPre);
        var cs = Emit(m, name + "Into", thunk, included, omitted, intoRet, useDefaults, cstringRaw: false);
        cs.Params.Insert(0, ("", ret.Wrapper!.CsFullName, "destination", null));
        cs.ReturnType = "bool";
        cs.Body.Insert(0, "global::System.ArgumentNullException.ThrowIfNull(destination);");
        cs.IsPrimary = false;
    }

    void EmitCopyInto(MemberModel m, string name, List<ParamPlan> included, ReturnPlan ret, int arity, bool useDefaults)
    {
        var cls = ret.Wrapper!;
        var intoRet = new ReturnPlan
        {
            CRet = "void",
            CppBody = call => $"*__dst = {call};",
            PubType = "void",
            CsCall = c => c + ";",
        };
        var dstPlan = new ParamPlan { Name = "destination", Index = 999 };
        var thunk = MakeThunk(m, included, intoRet, arity, overloadAware: true, suffix: "_into");
        thunk.CParams.Insert(thunk.CParams.Count > 0 && thunk.CParams[0].Name == "self" ? 1 : 0, ($"{cls.CppName}*", "__dst"));
        thunk.RawParams.Insert(thunk.RawParams.Count > 0 && thunk.RawParams[0].Name == "self" ? 1 : 0, ("nint", "__dst"));
        var cs = Emit(m, name + "Into", thunk, included, [], intoRet, useDefaults, cstringRaw: false);
        cs.Params.Insert(0, ("", cls.CsFullName, "destination", null));
        // Insert the destination handle after the self argument.
        for (var i = 0; i < cs.Body.Count; i++)
        {
            var line = cs.Body[i];
            var marker = $".{thunk.RawName}(";
            var idx = line.IndexOf(marker, StringComparison.Ordinal);
            if (idx < 0) continue;
            var start = idx + marker.Length;
            var hasSelf = thunk.RawParams[0].Name == "self";
            if (hasSelf)
            {
                var comma = FindArgEnd(line, start);
                line = line.Substring(0, comma) + ", destination.Handle" + line.Substring(comma);
            }
            else line = line.Substring(0, start) + "destination.Handle" + (thunk.RawParams.Count > 1 ? ", " : "") + line.Substring(start);
            cs.Body[i] = line;
        }
        cs.Body.Insert(0, "global::System.ArgumentNullException.ThrowIfNull(destination);");
        cs.Body.Add("global::System.GC.KeepAlive(destination);");
        cs.IsPrimary = false;
        _ = dstPlan;
    }

    static int FindArgEnd(string line, int start)
    {
        var depth = 0;
        for (var i = start; i < line.Length; i++)
        {
            var ch = line[i];
            if (ch == '(') depth++;
            else if (ch == ')') { if (depth == 0) return i; depth--; }
            else if (ch == ',' && depth == 0) return i;
        }
        return line.Length;
    }

    void EmitSpanDestination(MemberModel m, string name, ThunkModel thunk, List<ParamPlan> included, List<ParamPlan> omitted, ReturnPlan ret, bool utf8, bool isVector)
    {
        string elem;
        string copy;
        if (isVector)
        {
            elem = ret.PubType.Substring(0, ret.PubType.Length - 2);
            copy = $"{Marshal.Rt}.NativeVector.CopyTo<{elem}>(__r, destination)";
        }
        else
        {
            elem = utf8 ? "byte" : "char";
            copy = utf8 ? $"{Marshal.Rt}.NativeString.CopyUtf8To(__r, utf8Destination)" : $"{Marshal.Rt}.NativeString.CopyTo(__r, destination)";
        }
        var r = new ReturnPlan { PubType = "int", CsCall = c => $"var __r = {c};", CsReturn = copy };
        var cs = Emit(m, name, thunk, included, omitted, r, useDefaults: false, cstringRaw: false);
        cs.Params.Add(("", $"global::System.Span<{elem}>", utf8 ? "utf8Destination" : "destination", null));
        cs.IsPrimary = false;
    }

    // ------------------------------------------------------------------ fields and constants

    void BuildField(MemberModel m)
    {
        var owner = (ClassModel)m.Owner;
        var f = m.Field!;
        var (type, isConst) = _types.Resolve(f.Type);
        if (f.IsBitField) throw new UnsupportedException("bit-field member");
        if (type is TArray fa)
        {
            // A fixed-size array field: a span over the field in the native object, or wrappers it lends.
            if (fa.Elem is TClass { Class: { Kind: ClassKind.ValueClass, IsBound: true } ec })
            {
                var wRet = new ReturnPlan
                {
                    CRet = $"{ec.CppName}*", RawRet = "nint", PubType = ec.CsFullName + "[]",
                    CppBody = call => $"return const_cast<{ec.CppName}*>({call});",
                    CsCall = c => $"var __r = {c};",
                    CsReturn = $"{Marshal.Rt}.WrapperArray.Borrow(__r, {fa.Size}, (nuint)global::System.Runtime.CompilerServices.Unsafe.SizeOf<byte>() * {ec.SizeOf}, this, static (h, p) => {ec.CsFullName}.Borrow(h, p)!)",
                    Alloc = "array",
                };
                var wName = CsName(m);
                var wGetter = MakeFieldThunk(m, wRet, "_get_" + f.Name, call: $"self->{f.Name}", isGetter: true, null);
                var wcs = Emit(m, wName, wGetter, [], [], wRet, false, false);
                wcs.Kind = CsMethodKind.Getter;
                wcs.PropertyName = wName;
                wcs.Name = "get_" + wName;
                return;
            }
            if (!Marshal.IsElementBlittable(fa.Elem)) throw new UnsupportedException("array field of " + fa.Elem.Cpp);
            var cs = Marshal.CsElem(fa.Elem);
            var span = fa.ConstElem || isConst ? "global::System.ReadOnlySpan" : "global::System.Span";
            var arrRet = new ReturnPlan
            {
                CRet = $"{Marshal.CElem(fa.Elem)}*", RawRet = $"{cs}*", PubType = $"{span}<{cs}>",
                CppBody = call => $"return const_cast<{Marshal.CElem(fa.Elem)}*>({call});",
                CsCall = c => $"var __r = {c};", CsReturn = $"new {span}<{cs}>(__r, {fa.Size})", IsCheapForProperty = true,
            };
            var arrName = CsName(m);
            var arrGetter = MakeFieldThunk(m, arrRet, "_get_" + f.Name, call: $"self->{f.Name}", isGetter: true, null);
            var acs = Emit(m, arrName, arrGetter, [], [], arrRet, false, false);
            acs.Kind = CsMethodKind.Getter;
            acs.PropertyName = arrName;
            acs.Name = "get_" + arrName;
            return;
        }
        if (owner.Kind is ClassKind.Mirror) throw new UnsupportedException("field of a mirror struct (use the C# struct)");
        if (!owner.IsObject) throw new UnsupportedException("field of a non-object type");
        if (type is TTemplate { Kind: "function" } && !isConst)
        {
            // A std::function field gets a setter method (a property cannot be generic).
            var fnPlan = CallbackParam(type, new CppParameter(f.Type, "callback"), 0);
            var fnThunk = MakeFieldThunk(m, new ReturnPlan(), "_set_" + f.Name, call: null, isGetter: false, fnPlan);
            var setName = "Set" + Naming.Field(f.Name);
            Emit(m, setName, fnThunk, [fnPlan], [], new ReturnPlan(), false, false);
            if (fnPlan.ConveniencePubParams != null)
            {
                var conv = Emit(m, setName, fnThunk, [fnPlan], [], new ReturnPlan(), false, false, convenience: true);
                conv.IsPrimary = false;
                conv.Alloc = "delegate";
            }
            return;
        }
        if (type is TPtr { Elem: TFnPtr } && !isConst)
        {
            // A C function pointer field: a raw setter, and a getter that returns the pointer as nint.
            var getRet = new ReturnPlan
            {
                CRet = "void*", RawRet = "nint", PubType = "nint",
                CppBody = call => $"return reinterpret_cast<void*>({call});",
                CsCall = c => $"var __r = {c};", CsReturn = "__r",
            };
            var getThunk = MakeFieldThunk(m, getRet, "_get_" + f.Name, call: $"self->{f.Name}", isGetter: true, null);
            Emit(m, "Get" + Naming.Field(f.Name), getThunk, [], [], getRet, false, false);
            _staticFieldCallback = true;
            ParamPlan fnPlan;
            try { fnPlan = CallbackParam(type, new CppParameter(f.Type, "callback"), 0); }
            finally { _staticFieldCallback = false; }
            var fnType0 = ((TPtr)type).Elem;
            if (fnPlan.Trampoline != null)
            {
                // A callback field whose arguments need conversion (fDeviceLostProc): one setter installs the C++
                // trampoline and its context in the paired context field (fDeviceLostContext).
                // The context field has the type of the callback's first parameter, and only this callback uses it.
                var fnDecl = Unqualified(f.Type) is CppTypedef td0 ? Unqualified(td0.ElementType) : Unqualified(f.Type);
                var fnCpp = (fnDecl is CppPointerType pt ? pt.ElementType : fnDecl) as CppFunctionType;
                var ctxType = fnCpp?.Parameters.FirstOrDefault()?.Type.GetDisplayName();
                var ctxFields = owner.Cpp.Fields.Where(x => x.Type.GetDisplayName() == ctxType).ToList();
                var sharing = owner.Cpp.Fields.Count(x => x != f && Unqualified(x.Type) is CppTypedef xt && Unqualified(xt.ElementType) is CppPointerType { ElementType: CppFunctionType xf }
                                                          && xf.Parameters.FirstOrDefault()?.Type.GetDisplayName() == ctxType);
                if (ctxFields.Count != 1 || sharing > 0)
                {
                    // No context of its own: a raw function pointer setter, as for any C callback field.
                    var raw = new ParamPlan { Name = "callback", Index = 0 };
                    raw.CParams.Add(($"{fnType0.Cpp}*", "p0"));
                    raw.CppArg = "p0";
                    raw.RawParams.Add(("void*", "callback"));
                    raw.PubParams = [("", "nint", "callback", null)];
                    raw.RawArgs.Add("(void*)callback");
                    var rawThunk = MakeFieldThunk(m, new ReturnPlan(), "_set_" + f.Name, call: null, isGetter: false, raw);
                    Emit(m, "Set" + Naming.Field(f.Name), rawThunk, [raw], [], new ReturnPlan(), false, false);
                    return;
                }
                var ctxName = ctxFields[0].Name;
                var tramp = fnPlan.Trampoline;
                var sig = fnPlan.Callback!;
                fnPlan.CParams.Add(("void*", "ctx"));
                fnPlan.CppArg = $"p0 ? &{tramp}::invoke : nullptr; self->{ctxName} = {tramp}::make_ctx(p0, ctx)";
                fnPlan.RawParams.Add(("nint", "context"));
                fnPlan.PubParams = [fnPlan.PubParams![0], ("", "nint", "context", null)];
                fnPlan.RawArgs.Add("context");
                fnPlan.ConvenienceRawArgs = [$"{Marshal.Rt}.{sig.ClassName}.DispatchPointer", "__cb0"];
                fnPlan.RawOmitArgs = null;
                var tThunk = MakeFieldThunk(m, new ReturnPlan(), "_set_" + f.Name, call: null, isGetter: false, fnPlan);
                var setName = "Set" + Naming.Field(f.Name);
                Emit(m, setName, tThunk, [fnPlan], [], new ReturnPlan(), false, false);
                var conv = Emit(m, setName, tThunk, [fnPlan], [], new ReturnPlan(), false, false, convenience: true);
                conv.IsPrimary = false;
                conv.Alloc = "delegate";
                return;
            }
            var setThunk = MakeFieldThunk(m, new ReturnPlan(), "_set_" + f.Name, call: null, isGetter: false, fnPlan);
            Emit(m, "Set" + Naming.Field(f.Name), setThunk, [fnPlan], [], new ReturnPlan(), false, false);
            if (fnPlan.IsStaticCallback)
            {
                var sconv = Emit(m, "Set" + Naming.Field(f.Name), setThunk, [fnPlan], [], new ReturnPlan(), false, false, convenience: true);
                sconv.IsPrimary = false;
                sconv.Alloc = "delegate";
            }
            return;
        }
        if (type is TTemplate { Kind: "glfunction", Arg0: TFnPtr glFn })
        {
            // A GL entry point in GrGLInterface::Functions: a setter that takes a C function pointer of its type.
            if (isConst) throw new UnsupportedException("const GL function field");
            var raws = glFn.Params.Select(a => Callbacks.IsSupported(a) && !Callbacks.NeedsConversion(a) ? Callbacks.RawType(a) : null).ToList();
            var rawRet = glFn.Ret is TVoid ? "void" : Callbacks.IsSupported(glFn.Ret) && !Callbacks.NeedsConversion(glFn.Ret) ? Callbacks.RawType(glFn.Ret) : null;
            var pubType = raws.Any(r => r == null) || rawRet == null ? "nint" : $"delegate* unmanaged<{string.Join(", ", raws.Append(rawRet))}>";
            var glPlan = new ParamPlan { Name = "function", Index = 0 };
            glPlan.CParams.Add(("void*", "p0"));
            glPlan.CppArg = $"std::remove_reference_t<decltype(self->{f.Name})>(reinterpret_cast<std::remove_reference_t<decltype(self->{f.Name})>::Fn*>(p0))";
            glPlan.RawParams.Add(("void*", "function"));
            glPlan.PubParams = [("", pubType, "function", null)];
            glPlan.RawArgs.Add("(void*)function");
            var glThunk = MakeFieldThunk(m, new ReturnPlan(), "_set_" + f.Name, call: null, isGetter: false, glPlan);
            Emit(m, "Set" + Naming.Field(f.Name), glThunk, [glPlan], [], new ReturnPlan(), false, false);
            return;
        }
        if (type is TTemplate { Kind: "unique_ptr" or "function" }) throw new UnsupportedException($"{((TTemplate)type).Kind} field");
        if (type is TTemplate { Kind: "vector", Arg0: TClass { Class: { Kind: ClassKind.ValueClass, IsBound: true } vc } })
        {
            // A vector of value classes: wrappers lent by the vector in the native object, and a setter that copies.
            var vRet = new ReturnPlan
            {
                CRet = $"{vc.CppName}*", RawRet = "nint", PubType = vc.CsFullName + "[]",
                CppBody = call => $"const auto& __v = {call}; *__len = __v.size(); *__stride = sizeof({vc.CppName}); return const_cast<{vc.CppName}*>(__v.data());",
                CsCall = c => $"var __r = {c};",
                CsReturn = $"{Marshal.Rt}.WrapperArray.Borrow(__r, __len, __stride, this, static (h, p) => {vc.CsFullName}.Borrow(h, p)!)",
                Alloc = "array",
            };
            vRet.COutParams.Add(("size_t*", "__len"));
            vRet.COutParams.Add(("size_t*", "__stride"));
            vRet.RawOutParams.Add(("nuint*", "__len"));
            vRet.RawOutParams.Add(("nuint*", "__stride"));
            vRet.CsPre.Add("nuint __len, __stride;");
            vRet.RawOutArgs.Add("&__len");
            vRet.RawOutArgs.Add("&__stride");
            var vName = CsName(m);
            var vGetter = MakeFieldThunk(m, vRet, "_get_" + f.Name, call: $"self->{f.Name}", isGetter: true, null);
            var vcs = Emit(m, vName, vGetter, [], [], vRet, false, false);
            vcs.Kind = CsMethodKind.Getter;
            vcs.PropertyName = vName;
            vcs.Name = "get_" + vName;
            if (isConst) return;
            var vPlan = Marshal.Param(type, "value", 0, null, null);
            var vSetter = MakeFieldThunk(m, new ReturnPlan(), "_set_" + f.Name, call: null, isGetter: false, vPlan);
            var vscs = Emit(m, vName, vSetter, [vPlan], [], new ReturnPlan(), false, false);
            vscs.Kind = CsMethodKind.Setter;
            vscs.PropertyName = vName;
            vscs.Name = "set_" + vName;
            return;
        }
        // A reference cannot be reseated, and a writable char* is a buffer Skia owns: such fields only get a getter.
        var getterOnly = type is TLRef || type is TPtr { Elem: TPrim { IsChar: true }, ConstElem: false };
        var cStringField = type is TPtr { Elem: TPrim { IsChar: true }, ConstElem: true };
        var stringViewField = type is TTemplate { Kind: "string_view" };

        var name = CsName(m);
        var ret = Marshal.Return(type, "borrowed", owner, false);
        var fieldEnum = IntEnum($"{m.CppQualified}", f.Type);
        if (fieldEnum != null && ret.PubType is "int" or "uint" or "ushort" or "byte")
        {
            var raw = ret.CsReturn;
            ret.PubType = fieldEnum.CsFullName;
            ret.CsReturn = $"({fieldEnum.CsFullName})({raw})";
        }
        if (ret.Fluent) throw new UnsupportedException("self-typed field");
        var getterMember = m;
        var getter = MakeFieldThunk(m, ret, "_get_" + f.Name, call: $"self->{f.Name}", isGetter: true, null);
        var gcs = Emit(m, name, getter, [], [], ret, false, false);
        gcs.Kind = CsMethodKind.Getter;
        gcs.PropertyName = name;
        gcs.Name = "get_" + name;
        if (isConst || getterOnly || ret.PubType.StartsWith("ref ", StringComparison.Ordinal)) return;
        ParamPlan plan;
        try
        {
            plan = Marshal.Param(type, "value", 0, null, null);
        }
        catch (UnsupportedException)
        {
            // A field whose type can be read but not passed in (TArray<SkString>) is read-only.
            return;
        }
        if (fieldEnum != null) AsEnum(plan, fieldEnum);
        if (stringViewField)
        {
            // A std::string_view field points to a native copy of the string, owned by the wrapper until the field changes.
            plan.CsPre.Clear();
            plan.CsFixed.Clear();
            plan.RawArgs.Clear();
            plan.CsPre.Add($"var __s0 = new {Marshal.Rt}.NativeUtf8String(value);");
            plan.RawArgs.Add("__s0.Pointer");
            plan.RawArgs.Add("__s0.Length");
            plan.CsPost.Add($"__retained_{Naming.Field(f.Name)} = __s0;");
            m.RetainsValue = true;
        }
        else if (cStringField)
        {
            // The field keeps a native copy of the string, owned by the wrapper until the field changes.
            plan.CsPre.Clear();
            plan.CsFixed.Clear();
            plan.RawArgs.Clear();
            plan.CsPre.Add($"var __s0 = new {Marshal.Rt}.NativeUtf8String(value);");
            plan.RawArgs.Add("__s0.Pointer");
            plan.CsPost.Add($"__retained_{Naming.Field(f.Name)} = __s0;");
            m.RetainsValue = true;
        }
        else if (plan.IsCString) throw new UnsupportedException("const char* field");
        var setter = MakeFieldThunk(m, new ReturnPlan(), "_set_" + f.Name, call: null, isGetter: false, plan);
        var scs = Emit(m, name, setter, [plan], [], new ReturnPlan(), false, false);
        scs.Kind = CsMethodKind.Setter;
        scs.PropertyName = name;
        scs.Name = "set_" + name;
        // The native field holds a raw pointer: the wrapper keeps the object alive until the field changes.
        if (plan.IsWrapper && type is TPtr && !Ownership(m).StartsWith("owned", StringComparison.Ordinal))
        {
            m.RetainsValue = true;
            scs.Body.Insert(0, $"__retained_{Naming.Field(f.Name)} = value;");
        }
        _ = getterMember;
    }

    static CppType Unqualified(CppType t) => t is CppQualifiedType q ? Unqualified(q.ElementType) : t;

    ThunkModel MakeFieldThunk(MemberModel m, ReturnPlan ret, string suffix, string? call, bool isGetter, ParamPlan? value)
    {
        var owner = (ClassModel)m.Owner;
        var name = $"nskia_{owner.CIdent}{suffix}";
        if (!_thunkNames.Add(name)) throw new UnsupportedException("thunk name collision " + name);
        var t = new ThunkModel { Name = name, Module = m.Module, Header = m.Header };
        t.CParams.Add(((isGetter ? "const " : "") + owner.CppName + "*", "self"));
        t.RawParams.Add(("nint", "self"));
        if (value != null)
        {
            t.CParams.AddRange(value.CParams);
            t.RawParams.AddRange(value.RawParams);
            t.Body.AddRange(value.CppPre);
            t.Body.Add($"self->{m.Field!.Name} = {value.CppArg};");
        }
        t.CParams.AddRange(ret.COutParams);
        t.RawParams.AddRange(ret.RawOutParams);
        t.CReturn = ret.CRet;
        t.RawReturn = ret.RawRet;
        if (call != null) t.Body.Add(ret.CppBody(call));
        m.Thunks.Add(t);
        Thunks.Add(t);
        return t;
    }

    void BuildConstant(MemberModel m)
    {
        var f = m.Field!;
        var (type, _) = _types.Resolve(f.Type);
        if (m.Kind == MemberKind.Constant && type is TArray { ConstElem: true } ca && Marshal.IsElementBlittable(ca.Elem))
        {
            // A constant array (AllTextDecorations): a span over its static storage.
            var cs = Marshal.CsElem(ca.Elem);
            var ret = new ReturnPlan
            {
                CRet = $"const {Marshal.CElem(ca.Elem)}*", RawRet = $"{cs}*", PubType = $"global::System.ReadOnlySpan<{cs}>",
                CppBody = call => $"return {call};",
                CsCall = c => $"var __r = {c};", CsReturn = $"new global::System.ReadOnlySpan<{cs}>(__r, {ca.Size})", IsCheapForProperty = true,
            };
            var thunk = MakeThunk(m, [], ret, 0, overloadAware: false, suffix: "");
            thunk.Body.Clear();
            thunk.Body.Add(ret.CppBody(m.CppCallee));
            var acs = Emit(m, CsName(m), thunk, [], [], ret, false, false);
            acs.Kind = CsMethodKind.StaticGetter;
            acs.IsStatic = true;
            return;
        }
        // constexpr auto kMaxPlanes = SkYUVAInfo::kMaxPlanes: an integer whose deduced type the parser does not report.
        if (type is TUnsupported && string.IsNullOrWhiteSpace(type.Cpp) && f.InitValue?.Value is long)
            type = new TPrim(CppPrimitiveKind.Int, null);
        var name = CsName(m);
        if (m.Owner is ClassModel { IsStruct: false } or StaticClassModel or ClassModel && f.InitValue?.Value is { } v && (type is TPrim || type is TEnum))
        {
            var cs = new CsMethod { Name = name, Member = m, Kind = CsMethodKind.Const, IsStatic = true };
            string literal;
            switch (type)
            {
                case TPrim p when p.IsBool:
                    cs.ReturnType = "bool";
                    literal = Convert.ToInt64(v) != 0 ? "true" : "false";
                    break;
                case TPrim p when p.IsSkColor:
                    cs.ReturnType = "global::Avalonia.NSkia.SkColor";
                    literal = $"new global::Avalonia.NSkia.SkColor(0x{Convert.ToUInt32(Convert.ToInt64(v) & 0xFFFFFFFF):X8})";
                    cs.Kind = CsMethodKind.StaticGetter;
                    break;
                case TPrim p when p.Kind is CppPrimitiveKind.Float or CppPrimitiveKind.Double:
                    cs.ReturnType = p.CsRaw;
                    var d = Convert.ToDouble(v, System.Globalization.CultureInfo.InvariantCulture);
                    if (double.IsNaN(d) || double.IsInfinity(d)) goto default;
                    literal = d.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + (p.Kind == CppPrimitiveKind.Float ? "f" : "d");
                    break;
                case TPrim p:
                    cs.ReturnType = p.CsRaw;
                    literal = $"unchecked(({p.CsRaw})({Convert.ToInt64(v)}))";
                    if (p.CsRaw is "nint" or "nuint") cs.Kind = CsMethodKind.StaticGetter;
                    break;
                case TEnum e:
                    cs.ReturnType = e.Enum.CsFullName;
                    literal = $"({e.Enum.CsFullName})({Convert.ToInt64(v)})";
                    break;
                default:
                    throw new UnsupportedException("constant without a literal value");
            }
            cs.Body.Add(literal);
            m.CsMethods.Add(cs);
            return;
        }
        if (m.Kind == MemberKind.Constant && m.Owner is StaticClassModel or ClassModel && type is TPrim or TEnum or TClass { Class.Kind: ClassKind.Blittable })
        {
            var ret = Marshal.Return(type, "", m.Owner, true);
            var thunk = MakeThunk(m, [], ret, 0, overloadAware: false, suffix: "");
            thunk.Body.Clear();
            thunk.Body.Add(ret.CppBody(m.CppCallee));
            var cs = Emit(m, name, thunk, [], [], ret, false, false);
            cs.Kind = CsMethodKind.StaticGetter;
            cs.IsStatic = true;
            return;
        }
        if (m.Kind == MemberKind.StaticField && m.Owner is ClassModel owner && type is TPrim or TEnum or TClass { Class.Kind: ClassKind.Blittable })
        {
            var ret = Marshal.Return(type, "", owner, true);
            var thunk = MakeFieldThunkStatic(m, ret, owner);
            var cs = Emit(m, name, thunk, [], [], ret, false, false);
            cs.Kind = CsMethodKind.StaticGetter;
            cs.IsStatic = true;
            return;
        }
        throw new UnsupportedException("constant of type " + type.Cpp);
    }

    ThunkModel MakeFieldThunkStatic(MemberModel m, ReturnPlan ret, ClassModel owner)
    {
        var name = $"nskia_{owner.CIdent}_get_{m.Field!.Name}";
        if (!_thunkNames.Add(name)) throw new UnsupportedException("thunk name collision " + name);
        var t = new ThunkModel { Name = name, Module = m.Module, Header = m.Header, CReturn = ret.CRet, RawReturn = ret.RawRet };
        t.CParams.AddRange(ret.COutParams);
        t.RawParams.AddRange(ret.RawOutParams);
        t.Body.Add(ret.CppBody($"{owner.CppName}::{m.Field.Name}"));
        m.Thunks.Add(t);
        Thunks.Add(t);
        return t;
    }

    // ------------------------------------------------------------------ lifetime thunks

    public List<ThunkModel> LifetimeThunks { get; } = new();

    void BuildLifetime(ClassModel cls)
    {
        ThunkModel Add(string name, string ret, string rawRet, List<(string, string)> cps, List<(string, string)> rps, string body)
        {
            var t = new ThunkModel { Name = name, Module = cls.Module, Header = cls.Header, CReturn = ret, RawReturn = rawRet };
            t.CParams.AddRange(cps);
            t.RawParams.AddRange(rps);
            t.Body.Add(body);
            if (!_thunkNames.Add(name)) throw new InvalidOperationException("duplicate " + name);
            Thunks.Add(t);
            LifetimeThunks.Add(t);
            return t;
        }

        foreach (var b in cls.SecondaryBases.Where(b => b.IsBound))
            Add($"nskia_cast_{cls.CIdent}_{b.CIdent}", $"{b.CppName}*", "nint", [($"{cls.CppName}*", "self")], [("nint", "self")],
                $"return static_cast<{b.CppName}*>(self);");
        if (cls.IsRefCounted && cls.IsNVRefCnt)
        {
            Add($"nskia_{cls.CIdent}_unref", "void", "void", [($"const {cls.CppName}*", "self")], [("nint", "self")], "self->unref();");
            Add($"nskia_{cls.CIdent}_ref", "void", "void", [($"const {cls.CppName}*", "self")], [("nint", "self")], "self->ref();");
            Add($"nskia_{cls.CIdent}_unique", "uint8_t", "byte", [($"const {cls.CppName}*", "self")], [("nint", "self")], "return self->unique() ? 1 : 0;");
        }
        if (cls.Kind is ClassKind.Owned or ClassKind.ValueClass && cls.HasPublicDestructor)
            Add($"nskia_{cls.CIdent}_delete", "void", "void", [($"{cls.CppName}*", "self")], [("nint", "self")], $"if (self) NSKIA_TRACK(\"{cls.CppName}\", -1); delete self;");
        if (cls.Kind == ClassKind.ValueClass && cls.IsCopyable && cls.HasPublicDestructor && !cls.IsAbstract)
            Add($"nskia_{cls.CIdent}_copy", $"{cls.CppName}*", "nint", [($"const {cls.CppName}*", "self")], [("nint", "self")], $"NSKIA_TRACK(\"{cls.CppName}\", 1); return new {cls.CppName}(*self);");
        if (cls.Kind == ClassKind.ValueClass && cls.IsCopyAssignable)
            Add($"nskia_{cls.CIdent}_assign", "void", "void", [($"{cls.CppName}*", "self"), ($"const {cls.CppName}*", "src")], [("nint", "self"), ("nint", "src")], "*self = *src;");
    }

    // ------------------------------------------------------------------ collisions, properties, hiding

    /// <summary>The enum that "intEnums" assigns to an integer parameter or field, by "Class::method:param", field or typedef.</summary>
    EnumModel? IntEnum(string key, CppType type)
    {
        string? target = null;
        if (!config.IntEnums.TryMatch(key, null, out target))
        {
            for (var t = type; t != null && target == null;)
            {
                if (t is CppTypedef td && config.IntEnums.TryMatch(td.FullName, null, out var byTypedef)) target = byTypedef;
                t = t switch { CppTypedef d => d.ElementType, CppQualifiedType q => q.ElementType, _ => null };
            }
        }
        if (target == null) return null;
        return registry.Enums.FirstOrDefault(e => e.CppName == target) ?? throw new InvalidOperationException($"intEnums: no enum {target}");
    }

    static void AsEnum(ParamPlan plan, EnumModel e)
    {
        if (plan.PubType is not ("int" or "uint" or "ushort" or "byte") || plan.RawArgs.Count != 1) return;
        var raw = plan.PubType;
        plan.PubType = e.CsFullName;
        plan.RawArgs[0] = $"({raw}){plan.RawArgs[0]}";
        if (plan.CsDefault != null) plan.CsDefault = $"({e.CsFullName})({plan.CsDefault})";
    }

    static readonly System.Text.RegularExpressions.Regex NullableParamDoc =
        new(@"@param\s+(\w+)\b[^@]*?\b(?:may|can) be (?:nullptr|null|NULL)\b", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>Parameters whose doc comment says "may be nullptr".</summary>
    static HashSet<string> DocumentedNullable(CppFunction fn)
    {
        var text = fn.Comment?.ToString();
        return text == null ? [] : NullableParamDoc.Matches(text).Select(x => x.Groups[1].Value).ToHashSet();
    }

    /// <summary>An unnamed parameter is named after its type: <c>const SkRect&amp;</c> is <c>rect</c>, <c>SkPathDirection</c> is <c>direction</c>.</summary>
    static void NameUnnamedParameters(CppFunction fn)
    {
        var used = fn.Parameters.Where(p => !string.IsNullOrEmpty(p.Name)).Select(p => p.Name).ToHashSet();
        foreach (var p in fn.Parameters.Where(p => string.IsNullOrEmpty(p.Name)))
        {
            var t = p.Type;
            while (true)
            {
                if (t is CppQualifiedType q) t = q.ElementType;
                else if (t is CppReferenceType r) t = r.ElementType;
                else if (t is CppPointerType ptr) t = ptr.ElementType;
                else break;
            }
            var typeName = t switch
            {
                CppClass c => c.Name,
                CppEnum e => e.Name,
                CppTypedef d => d.Name,
                _ => "",
            };
            var stem = typeName.StartsWith("Sk", StringComparison.Ordinal) || typeName.StartsWith("Gr", StringComparison.Ordinal) ? typeName[2..] : typeName;
            // SkPathFillType is "fillType" and SkBlendMode is "mode": a leading category word is dropped.
            var words = System.Text.RegularExpressions.Regex.Matches(stem, "[A-Z]+(?![a-z])|[A-Z][a-z0-9]*|[a-z0-9]+").Select(x => x.Value).ToList();
            var name = words.Count switch
            {
                0 => "",
                _ when stem is "Path" or "Paint" or "Rect" or "IRect" or "RRect" or "Matrix" or "Font" or "Image" or "Point" => char.ToLowerInvariant(stem[0]) + stem[1..],
                _ when words.Count > 1 && words[0] is "Path" or "Text" or "Font" or "Color" or "Clip" or "Blend" or "Tile" or "Filter" => char.ToLowerInvariant(words[1][0]) + string.Concat(words.Skip(1))[1..],
                _ => char.ToLowerInvariant(words[0][0]) + string.Concat(words)[1..],
            };
            if (name.Length == 0 || used.Contains(name) || fn.Parameters.Count(o => string.IsNullOrEmpty(o.Name) && o != p && SameType(o.Type, p.Type)) > 0)
                continue;
            p.Name = name;
            used.Add(name);
        }

        static bool SameType(CppType a, CppType b) => a.GetDisplayName() == b.GetDisplayName();
    }

    List<string> Decls(TypeModel owner) => OperatorDecls.TryGetValue(owner, out var list) ? list : OperatorDecls[owner] = new List<string>();

    /// <summary>A user-written default constructor, or a field initializer that is not zero.</summary>
    static bool DefaultIsNotZero(ClassModel cls, MemberModel ctor)
    {
        if (ctor.Fn != null && !ctor.Fn.Flags.HasFlag(CppFunctionFlags.Defaulted)) return true;
        static bool Zero(string text) => text.Trim().TrimEnd('f', 'F', 'u', 'U', 'l', 'L') is "0" or "0." or "0.0" or "false" or "nullptr" or "NULL" or "{}" or ""
            || text.Trim().StartsWith("k", StringComparison.Ordinal) && false;
        return cls.Fields.Any(f => f.Cpp.InitExpression != null && !Zero(f.Cpp.InitExpression.ToString() ?? ""));
    }

    void ResolveCollisions(TypeModel owner)
    {
        var nestedNames = owner.Nested.Select(n => n.CsName).ToHashSet();
        if (owner is ClassModel { Kind: ClassKind.Blittable } bc)
            foreach (var f in bc.Fields.Where(f => f.IsPublic)) nestedNames.Add(f.CsName);
        var seen = new Dictionary<string, CsMethod>();
        // Overloads that differ only by in/ref collide in C#; keep the const (in) one, then the one with more defaults.
        foreach (var m in MembersOf(owner).Where(m => m.State == DeclState.Bound)
                     .OrderBy(m => m.CsMethods.FirstOrDefault()?.Params.Count(p => p.Modifier is "ref" or "out") ?? 0)
                     .ThenByDescending(m => m.Fn?.Parameters.Count(p => p.InitExpression != null) ?? 0).ToList())
        {
            foreach (var cs in m.CsMethods.ToList())
            {
                if (cs.Kind is CsMethodKind.Getter or CsMethodKind.Setter) continue;
                if (cs.Kind != CsMethodKind.Constructor && (cs.Name == owner.CsName || nestedNames.Contains(cs.Name)))
                {
                    // A mutator with arguments (SkRegion::op) is Apply<Name>; other methods are Get<Name>.
                    var mutator = m.Fn != null && !m.IsConstMethod && cs.Params.Count > 0 && cs.Kind == CsMethodKind.Method && !cs.IsStatic;
                    cs.Name = cs.Kind == CsMethodKind.Const || cs.Kind == CsMethodKind.StaticGetter ? cs.Name + "Value" : (mutator ? "Apply" : "Get") + cs.Name;
                }
                // GetType, GetHashCode and ToString would hide the object members.
                if (cs.Kind == CsMethodKind.Method && cs.Params.Count == 0 && !cs.IsStatic && cs.Name is "GetType" or "GetHashCode" or "ToString")
                    cs.Name = cs.Name.Substring(cs.Name.StartsWith("Get", StringComparison.Ordinal) ? 3 : 0) + "Value";
                if (cs.Kind == CsMethodKind.Constructor && owner is ClassModel { IsStruct: true } sc && cs.Params.Count == 0)
                {
                    cs.Kind = CsMethodKind.Method;
                    cs.IsStatic = true;
                    cs.Name = "Create";
                    if (sc.Kind == ClassKind.Blittable && DefaultIsNotZero(sc, m))
                        Decls(sc).Add($"/// <summary>The C++ default constructor (<c>{Xml(m.Signature)}</c>); <c>default</c> is all zeros.</summary>\npublic {sc.CsName}() => this = Create();");
                }
                var key = cs.Kind is CsMethodKind.Const or CsMethodKind.StaticGetter ? cs.Name : cs.Key;
                if (seen.TryGetValue(key, out var existing) || seen.ContainsKey("prop:" + cs.Name) && cs.Kind is CsMethodKind.Method)
                {
                    m.CsMethods.Remove(cs);
                    if (cs.IsPrimary && m.CsMethods.All(x => !x.IsPrimary))
                        m.Fail(DeclState.Unsupported, $"C# signature collides with {existing?.Member.Signature ?? key}");
                    continue;
                }
                seen[key] = cs;
                if (cs.Kind is CsMethodKind.Const or CsMethodKind.StaticGetter) seen["prop:" + cs.Name] = cs;
            }
            if (m.CsMethods.Count == 0 && m.State == DeclState.Bound)
                m.Fail(DeclState.Unsupported, "no C# member left after collision checks");
        }
        // Field properties against method names.
        foreach (var m in MembersOf(owner).Where(m => m.State == DeclState.Bound && m.Kind == MemberKind.Field))
        {
            var g = m.CsMethods.FirstOrDefault(c => c.Kind == CsMethodKind.Getter);
            if (g == null) continue;
            var clash = nestedNames.Contains(g.PropertyName!) || g.PropertyName == owner.CsName || seen.Keys.Any(k => k.StartsWith(g.PropertyName + "(", StringComparison.Ordinal));
            if (clash)
                foreach (var c in m.CsMethods) c.PropertyName = c.PropertyName + "Field";
        }
    }

    /// <summary>A setter that takes a wider integer than its getter returns (getAlpha uint8_t, setAlpha U8CPU).</summary>
    static bool Widens(string from, string to) => (from, to) switch
    {
        ("byte", "uint" or "int" or "ushort") => true,
        ("ushort", "uint" or "int") => true,
        _ => false,
    };

    void PromoteProperties(ClassModel cls)
    {
        var members = cls.Members.Where(m => m.State == DeclState.Bound && m.Kind == MemberKind.Method).ToList();
        var methods = members.SelectMany(m => m.CsMethods).Where(c => c.Kind == CsMethodKind.Method && !c.IsStatic).ToList();
        var staticNames = cls.Members.Where(m => m.State == DeclState.Bound).SelectMany(m => m.CsMethods).Where(c => c.IsStatic || c.Kind is CsMethodKind.Const or CsMethodKind.StaticGetter).Select(c => c.Name).ToHashSet();
        var nestedNames = cls.Nested.Select(n => n.CsName).ToHashSet();
        if (cls.Kind == ClassKind.Blittable)
            foreach (var f in cls.Fields.Where(f => f.IsPublic)) nestedNames.Add(f.CsName);
        var usedNames = methods.Select(c => c.Name).Concat(cls.Members.SelectMany(m => m.CsMethods).Where(c => c.PropertyName != null).Select(c => c.PropertyName!)).ToHashSet();

        bool IsGetterShape(CsMethod c) => c.IsPrimary && !c.Name.StartsWith("__op_", StringComparison.Ordinal) && !c.ReturnType.StartsWith("ref ", StringComparison.Ordinal) && !c.UnscopedRef && c.Params.Count == 0 && c.ReturnType != "void" && c.Ret is { IsCheapForProperty: true }
                                          && (c.Member.IsConstMethod || config.ForceProperty.Contains(c.Member.CppQualified));

        foreach (var getter in methods.Where(IsGetterShape).ToList())
        {
            var cpp = getter.Member.Fn!.Name;
            if (config.ForceMethod.Contains(getter.Member.CppQualified)) continue;
            string? prop = null;
            string? setterName = null;
            if (cpp.StartsWith("get", StringComparison.Ordinal) && cpp.Length > 3 && char.IsUpper(cpp[3]))
            {
                prop = Naming.Pascal(cpp.Substring(3));
                setterName = "Set" + prop;
            }
            else if (cpp.StartsWith("is", StringComparison.Ordinal) && cpp.Length > 2 && char.IsUpper(cpp[2]))
            {
                var stem = Naming.Pascal(cpp.Substring(2));
                setterName = "Set" + stem;
                prop = methods.Any(s => s.Name == setterName && s.Params.Count == 1 && s.Params[0].Type == "bool") ? stem : "Is" + stem;
            }
            else if (cpp.StartsWith("has", StringComparison.Ordinal) && cpp.Length > 3 && char.IsUpper(cpp[3]))
                prop = "Has" + Naming.Pascal(cpp.Substring(3));
            else if (char.IsLower(cpp[0]) && !config.PropertyVerbDenylist.Contains(Naming.FirstWord(cpp)))
            {
                prop = Naming.Pascal(cpp);
                setterName = "Set" + prop;
            }
            if (prop == null) continue;
            if (getter.ReturnType == "bool" && !cpp.StartsWith("is", StringComparison.Ordinal) && !cpp.StartsWith("has", StringComparison.Ordinal) && !cpp.StartsWith("get", StringComparison.Ordinal) && !config.ForceProperty.Contains(getter.Member.CppQualified))
            {
                // A bare bool noun is fine (empty() is not): require a get/is/has prefix for bools.
                continue;
            }
            if (getter.Ret!.BorrowedWrapper && !getter.Body.Any(l => l.Contains("this)", StringComparison.Ordinal))) continue;

            var setter = setterName == null ? null : methods.FirstOrDefault(s => s.Name == setterName && s.Params.Count == 1 && s.ReturnType == "void"
                                                                                && (s.Params[0].Type == getter.ReturnType || getter.Ret.Wrapper != null && s.Params[0].Type.TrimEnd('?') == getter.ReturnType.TrimEnd('?')
                                                                                    || Widens(getter.ReturnType, s.Params[0].Type))
                                                                                && s.Params[0].Modifier is "" or "in");
            var collides = nestedNames.Contains(prop) || prop == cls.CsName || staticNames.Contains(prop)
                           || methods.Any(o => o != getter && o != setter && o.Name == prop)
                           || cls.Members.SelectMany(m => m.CsMethods).Any(c => c.PropertyName == prop && c != getter && c != setter);
            if (collides) continue;
            if (methods.Count(o => o.Name == getter.Name) > 1 && !config.ForceProperty.Contains(getter.Member.CppQualified)) continue;

            getter.Kind = CsMethodKind.Getter;
            getter.PropertyName = prop;
            getter.Member.PromotedTo = prop;
            if (getter.Ret.BorrowedWrapper && getter.Params.Count == 0) getter.Cacheable = true;
            if (setter != null)
            {
                setter.Kind = CsMethodKind.Setter;
                setter.PropertyName = prop;
                // The overload with extra (defaulted) parameters stays a method only if it was emitted separately.
                setter.Member.PromotedTo = prop;

            }
            usedNames.Add(prop);
        }

        // Borrowed returns without parameters that stayed methods are still cached.
        foreach (var c in methods.Where(c => c.Kind == CsMethodKind.Method && c.Params.Count == 0 && c.Ret is { BorrowedWrapper: true } && c.Body.Any(l => l.Contains(", this)", StringComparison.Ordinal))))
            c.Cacheable = true;
    }

    void MarkHiding(ClassModel cls)
    {
        if (cls.Base == null) return;
        var baseKeys = new HashSet<string>();
        var baseProps = new HashSet<string>();
        foreach (var b in cls.BaseChain())
            foreach (var cs in b.Members.SelectMany(m => m.CsMethods))
            {
                if (cs.PropertyName != null) baseProps.Add(cs.PropertyName);
                else
                {
                    baseKeys.Add(cs.Name);
                    baseKeys.Add(cs.Key);
                }
            }
        foreach (var cs in cls.Members.SelectMany(m => m.CsMethods))
        {
            if (cs.PropertyName != null)
                cs.IsNew = baseProps.Contains(cs.PropertyName) || baseKeys.Any(k => k.StartsWith(cs.PropertyName + "(", StringComparison.Ordinal));
            else
                cs.IsNew = baseKeys.Contains(cs.Key) || baseProps.Contains(cs.Name) || cs.Kind is CsMethodKind.Const or CsMethodKind.StaticGetter && baseKeys.Contains(cs.Name);
        }
    }
}
