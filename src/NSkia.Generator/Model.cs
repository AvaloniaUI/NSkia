using CppAst;

namespace NSkia.Generator;

enum DeclState { Bound, Manual, Denied, Unsupported }

enum ClassKind
{
    RefCounted,
    Interned,
    Owned,
    ValueClass,
    Mirror,
    Blittable,
}

/// <summary>A C# type the generator emits, or a C++ namespace that becomes a static class.</summary>
abstract class TypeModel
{
    public required string CppName { get; init; }
    public required ModuleConfig Module { get; set; }
    public required string Header { get; init; }
    public TypeModel? Outer { get; set; }
    public string CsNamespace { get; set; } = "";
    public string CsName { get; set; } = "";
    public List<TypeModel> Nested { get; } = new();
    public DeclState State { get; set; } = DeclState.Bound;
    public string? Reason { get; set; }

    public string CsQualified => Outer != null ? Outer.CsQualified + "." + CsName : CsNamespace + "." + CsName;
    public string CsFullName => "global::" + CsQualified;

    /// <summary>A C identifier for thunk names: skia::textlayout::Paragraph → skia_textlayout_Paragraph.</summary>
    public string CIdent => Naming.CIdent(CppName);

    public bool IsBound => State == DeclState.Bound || State == DeclState.Manual;
}

sealed class EnumModel : TypeModel
{
    public required CppEnum Cpp { get; init; }
    public required TPrim Underlying { get; init; }
    public List<(string Cpp, string Cs, long Value)> Members { get; } = new();
    public bool IsFlags { get; set; }
    public bool IsScoped => Cpp.IsScoped;
}

sealed class StaticClassModel : TypeModel
{
    /// <summary>True for a C++ namespace (SkImages); false for a header-function class (SkPathOps).</summary>
    public bool IsNamespace { get; init; }
    public List<MemberModel> Members { get; } = new();
}

sealed class FieldModel
{
    public required CppField Cpp { get; init; }
    public required string CsName { get; set; }
    public required TRef Type { get; init; }
    public required bool IsConst { get; init; }
    public bool IsPublic => Cpp.Visibility is CppVisibility.Public or CppVisibility.Default;
    public long? OffsetOverride { get; set; }
    public long Offset => OffsetOverride ?? Cpp.Offset;
}

sealed class ClassModel : TypeModel
{
    public required CppClass Cpp { get; init; }

    /// <summary>For a bound template specialization (SkRGBA4f&lt;kUnpremul_SkAlphaType&gt;), the class whose fields are used.</summary>
    public CppClass? FieldSource { get; set; }

    public ClassKind Kind { get; set; }
    public bool IsAbstract { get; set; }
    public bool IsPolymorphic { get; set; }
    public bool IsCopyable { get; set; }
    public bool IsCopyAssignable { get; set; }

    /// <summary>Has a public move constructor (a move-only type can still be returned by value).</summary>
    public bool IsMovable { get; set; }
    public bool IsTriviallyCopyable { get; set; }
    public bool HasPublicDestructor { get; set; } = true;
    public bool HasPublicDefaultCtor { get; set; }

    /// <summary>The class deletes operator new: it can only live on the stack, so no wrapper can own one.</summary>
    public bool NoHeap { get; set; }
    public bool IsNVRefCnt { get; set; }
    public bool IsCpuOnly { get; set; }
    public bool IsSpecialization { get; set; }

    /// <summary>A C union: every member starts at offset 0. Anonymous struct members are nested sequential structs.</summary>
    public bool IsUnion => Cpp.ClassKind == CppClassKind.Union;
    public ClassModel? Base { get; set; }
    public List<ClassModel> SecondaryBases { get; } = new();
    public List<MemberModel> Members { get; } = new();
    public List<FieldModel> Fields { get; } = new();
    public int SizeOf { get; set; }
    public int AlignOf { get; set; }

    public bool IsObject => Kind is ClassKind.RefCounted or ClassKind.Interned or ClassKind.Owned or ClassKind.ValueClass;
    public bool IsRefCounted => Kind is ClassKind.RefCounted or ClassKind.Interned;
    public bool IsStruct => Kind is ClassKind.Blittable or ClassKind.Mirror;

    /// <summary>A C++ class with only static members (SkImageFilters): a C# static class.</summary>
    public bool IsStaticOnly { get; set; }

    /// <summary>The C++ class whose unref/delete releases this object.</summary>
    public string ReleaseThunk => IsRefCounted
        ? IsNVRefCnt ? $"nskia_{CIdent}_unref" : "nskia_SkRefCnt_unref"
        : $"nskia_{CIdent}_delete";

    public IEnumerable<ClassModel> BaseChain()
    {
        for (var b = Base; b != null; b = b.Base) yield return b;
    }

    public bool DerivesFrom(ClassModel other) => this == other || BaseChain().Contains(other);
}

/// <summary>Everything the generator knows, keyed by C++ qualified name.</summary>
sealed class ModelRegistry
{
    readonly Dictionary<string, ClassModel> _classes = new(StringComparer.Ordinal);
    readonly Dictionary<string, EnumModel> _enums = new(StringComparer.Ordinal);
    readonly Dictionary<string, CppClass> _specializations = new(StringComparer.Ordinal);
    readonly HashSet<string> _definedAnywhere = new(StringComparer.Ordinal);

    public Dictionary<string, StaticClassModel> StaticClasses { get; } = new(StringComparer.Ordinal);
    public List<MemberModel> AllMembers { get; } = new();

    public IEnumerable<ClassModel> Classes => _classes.Values.Distinct();
    public IEnumerable<EnumModel> Enums => _enums.Values;

    public ClassModel? FindClass(string name) => _classes.GetValueOrDefault(name);
    public EnumModel? FindEnum(string name) => _enums.GetValueOrDefault(name);
    public CppClass? FindTemplateSpecialization(string name) => _specializations.GetValueOrDefault(name);
    public bool IsNeverDefined(string name) => !_definedAnywhere.Contains(name);

    /// <summary>Header paths that belong to no module but whose enums are bound as integers (the Vulkan headers).</summary>
    public Func<CppAst.CppEnum, bool> IsForeignEnum { get; set; } = _ => false;

    /// <summary>Structs from the same headers (VkPhysicalDeviceFeatures2): only pointers to them are bound, as nint.</summary>
    public Func<CppAst.CppClass, bool> IsForeignClass { get; set; } = _ => false;

    public void AddClass(string name, ClassModel model) => _classes[name] = model;
    public void AddEnum(EnumModel model) => _enums[model.CppName] = model;
    public void MarkDefined(string name) => _definedAnywhere.Add(name);
    public void AddSpecialization(string name, CppClass c) => _specializations.TryAdd(name, c);
}

enum MemberKind
{
    Method,
    StaticMethod,
    Constructor,
    FreeFunction,
    Field,
    StaticField,
    Constant,
}

/// <summary>One public C++ declaration that can be bound: a method, a constructor, a free function or a field.</summary>
sealed class MemberModel
{
    public required TypeModel Owner { get; init; }
    public required MemberKind Kind { get; init; }
    public required ModuleConfig Module { get; init; }
    public required string Header { get; init; }
    public CppFunction? Fn { get; init; }

    /// <summary>A pointer field whose C# setter keeps the assigned wrapper alive in a private field.</summary>
    public bool RetainsValue { get; set; }
    public CppField? Field { get; init; }

    /// <summary>Qualified C++ name: SkCanvas::drawRect, SkSurfaces::Raster.</summary>
    public required string CppQualified { get; init; }

    /// <summary>The C++ spelling of the call target in a thunk: drawRect, SkSurfaces::Raster.</summary>
    public required string CppCallee { get; init; }

    /// <summary>Qualified name with parameter types, for config matching and the coverage report.</summary>
    public required string Signature { get; init; }

    public DeclState State { get; set; } = DeclState.Bound;
    public string? Reason { get; set; }

    public bool IsStatic => Kind is MemberKind.StaticMethod or MemberKind.FreeFunction or MemberKind.StaticField or MemberKind.Constant;
    public bool IsConstMethod => Fn != null && (Fn.Flags & CppFunctionFlags.Const) != 0;

    public List<ThunkModel> Thunks { get; } = new();
    public List<CsMethod> CsMethods { get; } = new();
    public string? PromotedTo { get; set; }

    public void Fail(DeclState state, string reason)
    {
        if (State == DeclState.Bound)
        {
            State = state;
            Reason = reason;
        }
    }
}
