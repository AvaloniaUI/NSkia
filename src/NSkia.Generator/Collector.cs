using CppAst;

namespace NSkia.Generator;

/// <summary>
/// Walks the parsed modules and builds the <see cref="ModelRegistry"/>: classes, enums and members,
/// each owned by the module whose header defines it.
/// </summary>
sealed class Collector(GeneratorPaths paths, BindingConfig config, ModelRegistry registry)
{
    readonly List<(CppFunction Fn, ModuleConfig Module, string Header, CppElement Parent)> _freeFunctions = new();
    readonly List<(CppField Field, ModuleConfig Module, string Header, CppElement Parent)> _constants = new();
    readonly List<(CppEnum Enum, ModuleConfig Module, string Header, CppElement Parent)> _anonymousEnums = new();
    readonly HashSet<string> _seenFunctions = new(StringComparer.Ordinal);

    /// <summary>Declarations that are not bound at all (templates, unions, ...), for the coverage report.</summary>
    public List<(string Module, string Header, string Name, DeclState State, string Reason)> SkippedTypes { get; } = new();

    public string? RelativeHeader(CppElement e)
    {
        var file = e.Span.Start.File;
        if (string.IsNullOrEmpty(file)) return null;
        var full = Path.GetFullPath(file);
        var root = Path.GetFullPath(paths.SkiaDir) + Path.DirectorySeparatorChar;
        return full.StartsWith(root, StringComparison.Ordinal) ? full.Substring(root.Length).Replace('\\', '/') : null;
    }

    bool IsSdkDeclaration(CppElement e)
    {
        var file = e.Span.Start.File;
        return !string.IsNullOrEmpty(file) && Path.GetFullPath(file).StartsWith(Path.GetFullPath(Path.Combine(paths.Root, "bindings", "sdk")) + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    public ModuleConfig? ModuleFor(string? header)
    {
        if (header == null) return null;
        foreach (var m in config.Modules)
            foreach (var g in m.Headers)
                if (HeaderParser.MatchesGlob(header, g))
                    return m;
        return null;
    }

    public void Collect(IReadOnlyList<(ModuleConfig Module, CppCompilation Compilation)> compilations)
    {
        // Vulkan's headers and the SDK declarations (bindings/sdk) define types that C# sees as integers and handles.
        registry.IsForeignEnum = e => RelativeHeader(e) is { } h && h.StartsWith("include/third_party/vulkan/", StringComparison.Ordinal) || IsSdkDeclaration(e);
        registry.IsForeignClass = c => RelativeHeader(c) is { } h && h.StartsWith("include/third_party/vulkan/", StringComparison.Ordinal) || IsSdkDeclaration(c);
        foreach (var (_, c) in compilations) MarkDefinitions(c);
        foreach (var (m, c) in compilations) Walk(c, m, c);
        foreach (var (m, c) in compilations) CollectSpecializations(c, m);
        foreach (var cls in registry.Classes.ToList()) ComputeKind(cls);
        foreach (var cls in registry.Classes.ToList()) ResolveBases(cls);
        foreach (var t in registry.Classes.Cast<TypeModel>().Concat(registry.Enums).OrderBy(t => t.CppName, StringComparer.Ordinal).ToList())
            AssignScope(t);
        foreach (var cls in registry.Classes.OrderBy(c => c.CppName, StringComparer.Ordinal).ToList()) CollectMembers(cls);
        foreach (var (fn, m, h, parent) in _freeFunctions) AddFreeFunction(fn, m, h, parent);
        foreach (var (f, m, h, parent) in _constants) AddConstant(f, m, h, parent);
        foreach (var (e, m, h, parent) in _anonymousEnums) AddAnonymousEnum(e, m, h, parent);
    }

    void MarkDefinitions(ICppDeclarationContainer container)
    {
        foreach (var c in container.Classes)
        {
            if (c.IsDefinition) registry.MarkDefined(c.FullName);
            if (c.TemplateKind == CppTemplateKind.TemplateSpecializedClass) registry.AddSpecialization(c.FullName, c);
            MarkDefinitions(c);
        }
        if (container is ICppGlobalDeclarationContainer g)
            foreach (var ns in g.Namespaces)
                MarkDefinitions(ns);
    }

    static bool IsPublic(CppVisibility v) => v is CppVisibility.Public or CppVisibility.Default;

    void Walk(ICppDeclarationContainer container, ModuleConfig module, CppElement parent)
    {
        foreach (var c in container.Classes)
        {
            var header = RelativeHeader(c);
            var owner = ModuleFor(header);
            if (owner == module && c.IsDefinition && IsPublic(c.Visibility) && !c.IsAnonymous && !string.IsNullOrEmpty(c.Name))
            {
                if (c.TemplateKind is CppTemplateKind.TemplateClass or CppTemplateKind.PartialTemplateClass)
                    SkipType(module, header!, c.FullName, DeclState.Unsupported, "class template");
                else if (c.TemplateKind == CppTemplateKind.TemplateSpecializedClass)
                    { }
                else if (c.ClassKind == CppClassKind.Union && !UnionMembersBlittable(c))
                    SkipType(module, header!, c.FullName, DeclState.Unsupported, "union with a member C# cannot overlay");
                else if (registry.FindClass(c.FullName) == null)
                {
                    var model = new ClassModel { Cpp = c, CppName = c.FullName, Module = module, Header = header!, SizeOf = c.SizeOf, AlignOf = c.AlignOf };
                    registry.AddClass(c.FullName, model);
                    if (config.Deny.TryMatch(c.FullName, null, out var reason))
                    {
                        model.State = DeclState.Denied;
                        model.Reason = reason;
                    }
                    else if (config.Manual.TryMatch(c.FullName, null, out var manual))
                    {
                        model.State = DeclState.Manual;
                        model.Reason = manual;
                    }
                }
            }
            if (c.TemplateKind is not (CppTemplateKind.TemplateClass or CppTemplateKind.PartialTemplateClass))
                Walk(c, module, c);
        }

        foreach (var e in container.Enums)
        {
            var header = RelativeHeader(e);
            if (ModuleFor(header) != module || !IsPublic(e.Visibility)) continue;
            if (e.IsAnonymous || string.IsNullOrEmpty(e.Name))
            {
                _anonymousEnums.Add((e, module, header!, parent));
                continue;
            }
            if (registry.FindEnum(e.FullName) != null) continue;
            // An opaque declaration (enum E : int;) has no items; the definition is registered where it is defined.
            if (e.Items.Count == 0) continue;
            var (underlying, _) = new TypeResolver(registry).Resolve(e.IntegerType);
            var model = new EnumModel
            {
                Cpp = e, CppName = e.FullName, Module = module, Header = header!,
                Underlying = underlying as TPrim ?? new TPrim(CppPrimitiveKind.Int, null),
            };
            var names = Naming.EnumMembers(e.Name, e.Items.Select(i => i.Name).ToList());
            for (var i = 0; i < e.Items.Count; i++)
                model.Members.Add((e.Items[i].Name, names[i], model.Underlying.Kind == CppPrimitiveKind.Bool && e.Items[i].Value != 0 ? 1 : e.Items[i].Value));
            model.IsFlags = e.Name.EndsWith("Flags", StringComparison.Ordinal) || config.FlagsEnums.Contains(e.FullName);
            if (config.Deny.TryMatch(e.FullName, null, out var reason))
            {
                model.State = DeclState.Denied;
                model.Reason = reason;
            }
            registry.AddEnum(model);
        }

        if (container is CppNamespace or CppCompilation)
        {
            var g = (ICppGlobalDeclarationContainer)container;
            foreach (var f in g.Functions)
            {
                var header = RelativeHeader(f);
                if (ModuleFor(header) != module) continue;
                // A friend that is not an operator is reachable only from its class; it is not public API.
                if (f.IsFriend && !f.Name.StartsWith("operator", StringComparison.Ordinal)) continue;
                var key = Qualified(parent, f.Name) + "(" + string.Join(",", f.Parameters.Select(p => p.Type.GetDisplayName())) + ")";
                if (_seenFunctions.Add(key)) _freeFunctions.Add((f, module, header!, parent));
            }
            foreach (var f in g.Fields)
            {
                var header = RelativeHeader(f);
                if (ModuleFor(header) != module) continue;
                var key = "field:" + Qualified(parent, f.Name);
                if (_seenFunctions.Add(key)) _constants.Add((f, module, header!, parent));
            }
            foreach (var ns in g.Namespaces)
            {
                if (string.IsNullOrEmpty(ns.Name) || ns.Name is "std" or "__gnu_cxx" or "__cxxabiv1" or "sknonstd") continue;
                Walk(ns, module, ns);
            }
        }
    }

    void CollectSpecializations(ICppDeclarationContainer container, ModuleConfig module)
    {
        foreach (var td in container.Typedefs)
        {
            var header = RelativeHeader(td);
            if (ModuleFor(header) != module) continue;
            if (!config.BindSpecializations.TryMatch(td.FullName, null, out var csName)) continue;
            if (registry.FindClass(td.FullName) != null) continue;
            var target = td.ElementType;
            while (target is CppTypedef inner) target = inner.ElementType;
            if (target is not CppClass spec) continue;
            var model = new ClassModel
            {
                Cpp = spec, CppName = td.FullName, Module = module, Header = header!, IsSpecialization = true,
                FieldSource = spec.Fields.Count > 0 ? spec : spec.SpecializedTemplate ?? spec,
                SizeOf = spec.SizeOf, AlignOf = spec.AlignOf,
            };
            model.CsName = csName;
            registry.AddClass(td.FullName, model);
            registry.AddClass(spec.FullName, model);
            // Inside the template, the class refers to itself by its template name.
            if (spec.SpecializedTemplate is { } template)
            {
                registry.AddClass(template.FullName, model);
                var parameters = string.Join(", ", template.TemplateParameters.Select(p => p switch
                {
                    CppTemplateParameterNonType nt => nt.Name,
                    CppTemplateParameterType tt => tt.Name,
                    _ => p.GetDisplayName(),
                }));
                registry.AddClass($"{template.FullName}<{parameters}>", model);
            }
        }
        foreach (var c in container.Classes) CollectSpecializations(c, module);
        if (container is ICppGlobalDeclarationContainer g)
            foreach (var ns in g.Namespaces)
                CollectSpecializations(ns, module);
    }

    void SkipType(ModuleConfig module, string header, string name, DeclState state, string reason) =>
        SkippedTypes.Add((module.Name, header, name, state, reason));

    public static string Qualified(CppElement parent, string name) => parent switch
    {
        CppClass c => c.FullName + "::" + name,
        CppNamespace => QualifiedNamespace(parent) + "::" + name,
        _ => name,
    };

    public static string QualifiedNamespace(CppElement? e)
    {
        var parts = new List<string>();
        for (var p = e; p is CppNamespace ns; p = ns.Parent as CppElement)
            parts.Insert(0, ns.Name);
        return string.Join("::", parts);
    }

    // ---------------------------------------------------------------- class kinds

    CppClass? FindDefinition(CppClass c)
    {
        var model = registry.FindClass(c.FullName);
        return model?.Cpp ?? (c.IsDefinition ? c : null);
    }

    bool IsRefCountedClass(CppClass c, out bool nv, int depth = 0)
    {
        nv = false;
        if (depth > 20) return false;
        if (c.FullName == "SkRefCntBase") return true;
        if (c.FullName.StartsWith("SkNVRefCnt<", StringComparison.Ordinal)) { nv = true; return true; }
        foreach (var b in c.BaseTypes)
        {
            if (b.Type is CppClass bc)
            {
                var def = FindDefinition(bc) ?? bc;
                if (IsRefCountedClass(def, out nv, depth + 1)) return true;
            }
        }
        return false;
    }

    bool IsPolymorphic(CppClass c, int depth = 0)
    {
        if (depth > 20) return false;
        if (c.Functions.Any(f => (f.Flags & CppFunctionFlags.Virtual) != 0) || c.Destructors.Any(f => (f.Flags & CppFunctionFlags.Virtual) != 0))
            return true;
        return c.BaseTypes.Any(b => b.Type is CppClass bc && FindDefinition(bc) is { } d && IsPolymorphic(d, depth + 1));
    }

    static bool IsSelfRef(CppType t, CppClass c, bool requireConst)
    {
        if (t is not CppReferenceType { IsRValue: false } r) return false;
        var e = r.ElementType;
        var isConst = false;
        if (e is CppQualifiedType q) { isConst = q.Qualifier == CppTypeQualifier.Const; e = q.ElementType; }
        return (!requireConst || isConst) && e is CppClass ec && ec.FullName == c.FullName;
    }

    static bool IsSelfRvalue(CppType t, CppClass c) =>
        t is CppReferenceType { IsRValue: true } r && (r.ElementType is CppClass ec && ec.FullName == c.FullName)
        || t is CppUnexposedType u && u.Name.Replace(" ", "") == c.FullName.Replace(" ", "") + "&&";

    static IEnumerable<CppField> InstanceFields(CppClass c) => c.Fields.Where(f => f.StorageQualifier != CppStorageQualifier.Static);

    /// <summary>Union members C# can overlay: plain fields (pointers as nint) and anonymous structs of them.</summary>
    bool UnionMembersBlittable(CppClass c) => InstanceFields(c).All(f => !f.IsBitField && (Unqualified(f.Type) is CppClass { IsAnonymous: true, ClassKind: CppClassKind.Struct } inner
        ? InstanceFields(inner).All(g => !g.IsBitField && Unqualified(g.Type) is not CppClass { IsAnonymous: true } && IsBlittableFieldType(g.Type, 0, allowPointers: true))
        : IsBlittableFieldType(f.Type, 0, allowPointers: true)));

    static CppType Unqualified(CppType t) => t is CppQualifiedType q ? Unqualified(q.ElementType) : t;

    bool IsCopyable(CppClass c, int depth = 0)
    {
        if (depth > 20) return true;
        var copyCtor = c.Constructors.FirstOrDefault(f => f.Parameters.Count == 1 && IsSelfRef(f.Parameters[0].Type, c, false));
        if (copyCtor != null)
            return (copyCtor.Flags & CppFunctionFlags.Deleted) == 0 && IsPublic(copyCtor.Visibility);
        var hasMove = c.Constructors.Any(f => f.Parameters.Count == 1 && IsSelfRvalue(f.Parameters[0].Type, c))
                      || c.Functions.Any(f => f.Name == "operator=" && f.Parameters.Count == 1 && IsSelfRvalue(f.Parameters[0].Type, c));
        if (hasMove) return false;
        foreach (var b in c.BaseTypes)
            if (b.Type is CppClass bc && FindDefinition(bc) is { } d && !IsCopyable(d, depth + 1))
                return false;
        foreach (var f in InstanceFields(c))
            if (!IsTypeCopyable(f.Type, depth))
                return false;
        return true;
    }

    bool IsTypeCopyable(CppType t, int depth)
    {
        while (true)
        {
            switch (t)
            {
                case CppQualifiedType q: t = q.ElementType; continue;
                case CppTypedef td: t = td.ElementType; continue;
                case CppArrayType a: t = a.ElementType; continue;
                case CppClass c:
                    if (c.FullName.StartsWith("std::unique_ptr<", StringComparison.Ordinal) || c.FullName.StartsWith("std::atomic", StringComparison.Ordinal)
                        || c.FullName.StartsWith("std::mutex", StringComparison.Ordinal) || c.FullName.StartsWith("SkMutex", StringComparison.Ordinal))
                        return false;
                    if (c.FullName.StartsWith("sk_sp<", StringComparison.Ordinal) && c.TemplateSpecializedArguments.FirstOrDefault()?.ArgAsType is { } spArg)
                    {
                        // Copying sk_sp<T> instantiates T::ref, which needs a complete T.
                        var inner = spArg is CppQualifiedType sq ? sq.ElementType : spArg;
                        return inner is not CppClass ic || !registry.IsNeverDefined(ic.FullName);
                    }
                    if (c.FullName.StartsWith("std::", StringComparison.Ordinal)) return true;
                    if (c.TemplateKind == CppTemplateKind.TemplateSpecializedClass)
                        return c.SpecializedTemplate == null || depth > 10 || IsCopyable(c.SpecializedTemplate, depth + 1);
                    var d = FindDefinition(c);
                    return d == null || IsCopyable(d, depth + 1);
                case CppReferenceType: return false;
                default: return true;
            }
        }
    }

    bool IsTriviallyCopyable(CppClass c, int depth = 0)
    {
        if (depth > 20) return false;
        if (IsPolymorphic(c)) return false;
        bool UserProvided(CppFunction f) => (f.Flags & (CppFunctionFlags.Defaulted | CppFunctionFlags.Deleted)) == 0;
        if (c.Constructors.Any(f => f.Parameters.Count == 1 && (IsSelfRef(f.Parameters[0].Type, c, false) || IsSelfRvalue(f.Parameters[0].Type, c)) && UserProvided(f)))
            return false;
        if (c.Functions.Any(f => f.Name == "operator=" && UserProvided(f))) return false;
        if (c.Destructors.Any(UserProvided)) return false;
        foreach (var b in c.BaseTypes)
            if (b.Type is not CppClass bc || FindDefinition(bc) is not { } d || !IsTriviallyCopyable(d, depth + 1))
                return false;
        foreach (var f in InstanceFields(c))
            if (!IsBlittableFieldType(f.Type, depth, allowPointers: true))
                return false;
        return true;
    }

    /// <summary>A field type of a bound specialization's template, with its template parameter replaced by the argument.</summary>
    static CppType Substitute(CppType t, ClassModel spec)
    {
        var inner = t is CppQualifiedType q ? q.ElementType : t;
        var name = inner switch { CppTemplateParameterType tp => tp.Name, CppUnexposedType u => u.Name.Trim(), _ => null };
        return name != null && TypeResolver.TemplateArgsOf(spec) is { } args && args.TryGetValue(name, out var arg) ? arg : t;
    }

    /// <summary>A field type that a C# struct can mirror: fundamental, enum, blittable struct, fixed array or union of those.</summary>
    bool IsBlittableFieldType(CppType t, int depth, bool allowPointers)
    {
        while (true)
        {
            switch (t)
            {
                case CppQualifiedType q: t = q.ElementType; continue;
                case CppTypedef td:
                    if (registry.FindClass(td.FullName) is { IsSpecialization: true } spec) { t = spec.Cpp; return spec.FieldSource != null && spec.FieldSource.Fields.All(f => IsBlittableFieldType(Substitute(f.Type, spec), depth + 1, allowPointers)); }
                    t = td.ElementType; continue;
                case CppArrayType a: t = a.ElementType; continue;
                case CppPrimitiveType p: return p.Kind != CppPrimitiveKind.Void && TPrim.IsSupportedKind(p.Kind);
                case CppEnum: return true;
                case CppPointerType: return allowPointers;
                case CppClass c:
                    if (c.ClassKind == CppClassKind.Union || c.IsAnonymous)
                        return InstanceFields(c).All(f => IsBlittableFieldType(f.Type, depth + 1, allowPointers));
                    if (registry.FindClass(c.FullName) is { IsSpecialization: true } sp)
                        return sp.FieldSource!.Fields.All(f => IsBlittableFieldType(Substitute(f.Type, sp), depth + 1, allowPointers));
                    if (c.TemplateKind == CppTemplateKind.TemplateSpecializedClass || c.FullName.StartsWith("std::", StringComparison.Ordinal)) return false;
                    var d = FindDefinition(c);
                    return d != null && depth < 20 && IsTriviallyCopyable(d, depth + 1) && InstanceFields(d).All(f => IsBlittableFieldType(f.Type, depth + 1, allowPointers));
                default: return false;
            }
        }
    }

    void ComputeKind(ClassModel model)
    {
        var c = model.Cpp;
        if (model.IsSpecialization)
        {
            var fields = model.FieldSource!.Fields.Where(f => f.StorageQualifier != CppStorageQualifier.Static).ToList();
            if (fields.All(f => !f.IsBitField && IsBlittableFieldType(Substitute(f.Type, model), 0, allowPointers: false)))
            {
                model.Kind = ClassKind.Blittable;
                model.IsTriviallyCopyable = true;
                model.IsCopyable = model.IsCopyAssignable = true;
                return;
            }
            // A specialization that holds objects (PropertyHandle<T, NodeT> holds sk_sp<NodeT>): a native object.
            var template = model.FieldSource!;
            model.IsCopyable = template.Constructors.Any(f => f.Parameters.Count == 1 && f.Parameters[0].Type is CppReferenceType && IsPublic(f.Visibility) && (f.Flags & CppFunctionFlags.Deleted) == 0);
            model.IsCopyAssignable = false;
            model.HasPublicDestructor = true;
            model.Kind = model.IsCopyable ? ClassKind.ValueClass : ClassKind.Owned;
            return;
        }
        model.IsPolymorphic = IsPolymorphic(c);
        model.IsAbstract = c.IsAbstract || c.Functions.Any(f => f.IsPureVirtual);
        model.IsCopyable = IsCopyable(c);
        model.IsMovable = c.Constructors.Any(f => f.Parameters.Count == 1 && IsSelfRvalue(f.Parameters[0].Type, c) && IsPublic(f.Visibility) && (f.Flags & CppFunctionFlags.Deleted) == 0);
        var assign = c.Functions.FirstOrDefault(f => f.Name == "operator=" && f.Parameters.Count == 1 && IsSelfRef(f.Parameters[0].Type, c, false));
        model.IsCopyAssignable = assign != null
            ? (assign.Flags & CppFunctionFlags.Deleted) == 0 && IsPublic(assign.Visibility)
            : model.IsCopyable && InstanceFields(c).All(f => f.Type is not CppQualifiedType { Qualifier: CppTypeQualifier.Const } && f.Type is not CppReferenceType);
        model.IsTriviallyCopyable = IsTriviallyCopyable(c);
        model.NoHeap = c.Functions.Any(f => f.Name == "operator new" && (f.Flags & CppFunctionFlags.Deleted) != 0);
        var dtor = c.Destructors.FirstOrDefault();
        model.HasPublicDestructor = dtor == null || (IsPublic(dtor.Visibility) && (dtor.Flags & CppFunctionFlags.Deleted) == 0);
        model.HasPublicDefaultCtor = !model.IsAbstract && (c.Constructors.Count == 0
            ? InstanceFields(c).All(f => f.Type is not CppReferenceType
                                         && (f.Type is not CppQualifiedType { Qualifier: CppTypeQualifier.Const } || f.InitExpression != null || f.InitValue != null))
            : c.Constructors.Any(f => IsPublic(f.Visibility) && (f.Flags & CppFunctionFlags.Deleted) == 0 && f.Parameters.All(p => p.InitExpression != null)));

        if (IsRefCountedClass(c, out var nv))
        {
            model.Kind = config.InternedTypes.Contains(c.FullName) ? ClassKind.Interned : ClassKind.RefCounted;
            model.IsNVRefCnt = nv;
        }
        else if (config.MirrorStructs.Contains(c.FullName))
            model.Kind = ClassKind.Mirror;
        else if (c.ClassKind == CppClassKind.Union)
        {
            model.Kind = ClassKind.Blittable;
            model.IsTriviallyCopyable = model.IsCopyable = model.IsCopyAssignable = true;
        }
        else if (config.Blittable.Contains(c.FullName))
        {
            model.Kind = ClassKind.Blittable;
            model.IsTriviallyCopyable = model.IsCopyable = model.IsCopyAssignable = true;
        }
        else if (!model.IsPolymorphic && model.IsTriviallyCopyable && c.BaseTypes.Count == 0
                 && InstanceFields(c).All(f => !f.IsBitField && IsBlittableFieldType(f.Type, 0, allowPointers: false)))
            model.Kind = ClassKind.Blittable;
        else if (model.IsPolymorphic || !model.IsCopyable || model.NoHeap)
            model.Kind = ClassKind.Owned;
        else
            model.Kind = ClassKind.ValueClass;

        model.IsCpuOnly = config.CpuOnlyTypes.Contains(c.FullName);
        if (model.Kind == ClassKind.Blittable && !model.IsSpecialization && !InstanceFields(c).Any() && c.BaseTypes.Count == 0
            && c.Functions.Any(f => f.StorageQualifier == CppStorageQualifier.Static && IsPublic(f.Visibility))
            && c.Functions.All(f => f.StorageQualifier == CppStorageQualifier.Static || !IsPublic(f.Visibility)))
            model.IsStaticOnly = true;
    }

    void ResolveBases(ClassModel model)
    {
        foreach (var b in model.Cpp.BaseTypes)
        {
            if (b.Type is not CppClass bc || b.Visibility != CppVisibility.Public || b.IsVirtual) continue;
            var bm = registry.FindClass(bc.FullName);
            if (bm == null || bm.CppName is "SkRefCntBase" or "SkRefCnt" || bm.IsStruct) continue;
            // An edge in castEdges has a non-zero base offset: it is reached through a cast thunk, not C# inheritance.
            if (model.Base == null && !config.CastEdges.Contains($"{model.CppName}:{bm.CppName}")) model.Base = bm;
            else model.SecondaryBases.Add(bm);
        }
    }

    // ---------------------------------------------------------------- scopes

    string? MapNamespace(string cppNamespace, ModuleConfig module)
    {
        if (module.NamespaceMap.TryGetValue(cppNamespace, out var ns)) return ns;
        return config.NamespaceMap.GetValueOrDefault(cppNamespace);
    }

    /// <summary>The static class for an unmapped C++ namespace (SkImages, SkShapers::Primitive), created on first use.</summary>
    StaticClassModel NamespaceClass(CppNamespace ns, ModuleConfig module, string header)
    {
        var qualified = QualifiedNamespace(ns);
        if (registry.StaticClasses.TryGetValue("ns:" + qualified, out var existing)) return existing;
        var model = new StaticClassModel { CppName = qualified, Module = module, Header = header, IsNamespace = true };
        model.CsName = config.StaticClassNames.TryMatch(qualified, null, out var renamed) ? renamed : ns.Name;
        registry.StaticClasses["ns:" + qualified] = model;
        var (csNs, outer) = Scope(ns.Parent as CppElement, module, header);
        model.CsNamespace = csNs;
        model.Outer = outer;
        outer?.Nested.Add(model);
        return model;
    }

    /// <summary>The static class that holds free functions and constants of a header (SkPathOps.h → SkPathOps).</summary>
    TypeModel HeaderClass(string csNamespace, ModuleConfig module, string header)
    {
        var stem = Path.GetFileNameWithoutExtension(header);
        var key = $"hdr:{csNamespace}:{stem}";
        if (registry.StaticClasses.TryGetValue(key, out var existing)) return existing;
        var renamedByConfig = config.StaticClassNames.TryMatch(Path.GetFileName(header), null, out var renamed);
        var name = renamedByConfig ? renamed : Naming.Pascal(stem);
        if (!renamedByConfig)
        {
            // A header named after the type it defines (SkImage.h) puts its free functions on that type.
            var sameName = registry.Classes.FirstOrDefault(c => c.Outer == null && c.CsNamespace == csNamespace && c.CsName == name);
            if (sameName != null && sameName.Module == module && sameName.Kind != ClassKind.Mirror) return sameName;
            if (sameName != null || registry.Enums.Any(e => e.Outer == null && e.CsNamespace == csNamespace && e.CsName == name))
                name += "Functions";
        }
        var model = new StaticClassModel { CppName = header, Module = module, Header = header, IsNamespace = false, CsName = name, CsNamespace = csNamespace };
        registry.StaticClasses[key] = model;
        return model;
    }

    (string Namespace, TypeModel? Outer) Scope(CppElement? parent, ModuleConfig module, string header)
    {
        switch (parent)
        {
            case CppClass pc:
            {
                var outer = registry.FindClass(pc.FullName);
                if (outer == null) return (module.Namespace, null);
                return (outer.CsNamespace, outer);
            }
            case CppNamespace ns:
            {
                var q = QualifiedNamespace(ns);
                var mapped = MapNamespace(q, module);
                if (mapped != null) return (mapped, null);
                var sc = NamespaceClass(ns, module, header);
                return (sc.CsNamespace, sc);
            }
            default:
                return (module.Namespace, null);
        }
    }

    void AssignScope(TypeModel t)
    {
        if (t.CsName.Length > 0 && t is ClassModel { IsSpecialization: true })
        {
            if (t.CsNamespace.Length == 0) t.CsNamespace = t.Module.Namespace;
            return;
        }
        var cpp = t is ClassModel cm ? (CppElement)cm.Cpp : ((EnumModel)t).Cpp;
        var parent = cpp.Parent as CppElement;
        if (t is ClassModel { Cpp.Parent: CppClass pc } && registry.FindClass(pc.FullName) is { } outerClass && outerClass.CsNamespace.Length == 0)
            AssignScope(outerClass);
        var (ns, outer) = Scope(parent, t.Module, t.Header);
        t.CsNamespace = ns;
        t.Outer = outer;
        outer?.Nested.Add(t);
        var simple = cpp is CppClass c ? c.Name : ((CppEnum)cpp).Name;
        t.CsName = config.Rename.TryMatch(t.CppName, null, out var renamed) ? renamed : simple;
        if (outer is ClassModel { State: not DeclState.Bound } && t.State == DeclState.Bound)
        {
            t.State = outer.State;
            t.Reason = "enclosing type is " + outer.State.ToString().ToLowerInvariant();
        }
    }

    // ---------------------------------------------------------------- members

    string Signature(string qualified, CppFunction f)
    {
        var resolver = new TypeResolver(registry);
        string Spell(CppType t)
        {
            var (r, isConst) = resolver.Resolve(t);
            return (isConst ? "const " : "") + r.Cpp;
        }
        var s = qualified + "(" + string.Join(", ", f.Parameters.Select(p => Spell(p.Type))) + ")";
        if ((f.Flags & CppFunctionFlags.Const) != 0) s += " const";
        return s;
    }

    void CollectMembers(ClassModel cls)
    {
        if (cls.IsSpecialization)
        {
            // A bound specialization gets the methods of its primary template.
            foreach (var f in cls.FieldSource!.Functions)
            {
                if (!IsPublic(f.Visibility) || f.Name.StartsWith("operator", StringComparison.Ordinal) && f.Name.Contains('=') && !f.Name.Contains("=="))
                    continue;
                var kind = f.StorageQualifier == CppStorageQualifier.Static ? MemberKind.StaticMethod : MemberKind.Method;
                AddMember(cls, kind, f, null, cls.CppName + "::" + f.Name, f.Name);
            }
            return;
        }
        var c = cls.Cpp;
        if (c.Constructors.Count == 0 && cls.HasPublicDefaultCtor && cls.Kind is ClassKind.ValueClass or ClassKind.Owned or ClassKind.Blittable or ClassKind.RefCounted)
        {
            // The implicit default constructor is not in the AST; bind it like a declared one.
            var implicitCtor = new CppFunction(c.Name) { IsConstructor = true, Visibility = CppVisibility.Public, Flags = CppFunctionFlags.Constructor | CppFunctionFlags.Defaulted };
            AddMember(cls, MemberKind.Constructor, implicitCtor, null, c.FullName + "::" + c.Name, c.FullName);
        }
        foreach (var f in c.Constructors)
        {
            if (!IsPublic(f.Visibility)) continue;
            AddMember(cls, MemberKind.Constructor, f, null, c.FullName + "::" + c.Name, c.FullName);
        }
        foreach (var f in c.Functions)
        {
            if (!IsPublic(f.Visibility)) continue;
            var kind = f.StorageQualifier == CppStorageQualifier.Static ? MemberKind.StaticMethod : MemberKind.Method;
            AddMember(cls, kind, f, null, c.FullName + "::" + f.Name, f.Name);
        }
        foreach (var f in c.Fields)
        {
            if (f.IsAnonymous || string.IsNullOrEmpty(f.Name)) continue;
            var (type, isConst) = new TypeResolver(registry).Resolve(f.Type);
            if (f.StorageQualifier != CppStorageQualifier.Static)
            {
                var fieldName = Naming.Field(f.Name);
                if (fieldName == cls.CsName || cls.Nested.Any(n => n.CsName == fieldName)) fieldName += "Value";
                cls.Fields.Add(new FieldModel { Cpp = f, CsName = fieldName, Type = type, IsConst = isConst });
            }
            if (!IsPublic(f.Visibility)) continue;
            var kind = f.StorageQualifier == CppStorageQualifier.Static ? MemberKind.StaticField : MemberKind.Field;
            if (kind == MemberKind.Field && cls.Kind == ClassKind.Blittable) continue;
            AddMember(cls, kind, null, f, c.FullName + "::" + f.Name, f.Name);
        }
    }

    void AddMember(TypeModel owner, MemberKind kind, CppFunction? fn, CppField? field, string qualified, string callee, ModuleConfig? module = null, string? header = null)
    {
        var sig = fn != null ? Signature(qualified, fn) : qualified;
        var m = new MemberModel
        {
            Owner = owner, Kind = kind, Fn = fn, Field = field, Module = module ?? owner.Module, Header = header ?? owner.Header,
            CppQualified = qualified, CppCallee = callee, Signature = sig,
        };
        if (!owner.IsBound) m.Fail(owner.State, "enclosing type is " + owner.State.ToString().ToLowerInvariant());
        else if (config.Deny.TryMatch(qualified, sig, out var reason)) m.Fail(DeclState.Denied, reason);
        else if (config.Manual.TryMatch(qualified, sig, out var manual)) m.Fail(DeclState.Manual, manual);
        switch (owner)
        {
            case ClassModel cm: cm.Members.Add(m); break;
            case StaticClassModel sm: sm.Members.Add(m); break;
        }
        registry.AllMembers.Add(m);
    }

    TypeModel StaticOwner(CppElement parent, ModuleConfig module, string header)
    {
        if (parent is CppNamespace ns && MapNamespace(QualifiedNamespace(ns), module) == null)
            return NamespaceClass(ns, module, header);
        var (csNs, _) = Scope(parent, module, header);
        return HeaderClass(csNs, module, header);
    }

    void AddFreeFunction(CppFunction f, ModuleConfig module, string header, CppElement parent)
    {
        var owner = StaticOwner(parent, module, header);
        var qualified = Qualified(parent, f.Name);
        AddMember(owner, MemberKind.FreeFunction, f, null, qualified, qualified, module, header);
    }

    void AddConstant(CppField f, ModuleConfig module, string header, CppElement parent)
    {
        var owner = StaticOwner(parent, module, header);
        AddMember(owner, MemberKind.Constant, null, f, Qualified(parent, f.Name), Qualified(parent, f.Name), module, header);
    }

    void AddAnonymousEnum(CppEnum e, ModuleConfig module, string header, CppElement parent)
    {
        TypeModel? owner = parent is CppClass pc ? registry.FindClass(pc.FullName) : StaticOwner(parent, module, header);
        if (owner == null) return;
        foreach (var item in e.Items)
        {
            var field = new CppField(e.IntegerType, item.Name) { InitValue = new CppValue(item.Value), StorageQualifier = CppStorageQualifier.Static };
            var qualified = parent is CppClass p2 ? p2.FullName + "::" + item.Name : Qualified(parent, item.Name);
            AddMember(owner, MemberKind.Constant, null, field, qualified, qualified, module, header);
        }
    }
}
