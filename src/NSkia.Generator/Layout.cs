using CppAst;

namespace NSkia.Generator;

/// <summary>The sequential layout of a blittable class for a given pointer size, computed from its field types.</summary>
sealed class Layout
{
    public required long Size { get; init; }
    public required long Align { get; init; }
    public required Dictionary<FieldModel, long> Offsets { get; init; }

    public static Layout? Of(ClassModel cls, int pointerSize, ModelRegistry registry)
    {
        if (cls.IsUnion)
            return CppLayout(cls.Cpp, pointerSize, registry) is { } u
                ? new Layout { Size = u.Size, Align = u.Align, Offsets = Fields(cls, registry).ToDictionary(f => f, _ => 0L) }
                : null;
        var fields = Fields(cls, registry);
        long offset = 0, align = 1;
        var offsets = new Dictionary<FieldModel, long>();
        if (cls.Base != null)
        {
            var b = Of(cls.Base, pointerSize, registry);
            if (b == null) return null;
            if (Fields(cls.Base, registry).Count > 0) offset = b.Size;
            align = b.Align;
        }
        if (cls.SecondaryBases.Count > 0) return null;
        foreach (var f in fields)
        {
            if (f.Cpp.IsBitField) return null;
            // Unbound field types are byte blobs in C#, which is only correct without pointers.
            var t = SizeAlign(f.Type, pointerSize, registry) ?? PointerFree(f.Cpp.Type);
            if (t == null) return null;
            var (size, a) = t.Value;
            offset = Round(offset, a);
            offsets[f] = offset;
            offset += size;
            align = Math.Max(align, a);
        }
        // An empty C++ class has size 1.
        var total = offset == 0 && fields.Count == 0 ? 1 : Round(offset, align);
        return new Layout { Size = total, Align = align, Offsets = offsets };
    }

    /// <summary>The fields of a class; a specialization takes them from its template, as in CsEmitter.</summary>
    public static List<FieldModel> Fields(ClassModel cls, ModelRegistry registry) => cls.IsSpecialization
        ? cls.FieldSource!.Fields.Where(f => f.StorageQualifier != CppStorageQualifier.Static)
            .Select(f => new FieldModel { Cpp = f, CsName = Naming.Field(f.Name), Type = new TypeResolver(registry) { TemplateArgs = TypeResolver.TemplateArgsOf(cls) }.Resolve(f.Type).Type, IsConst = false }).ToList()
        : cls.Fields;

    static (long Size, long Align)? PointerFree(CppType t) => t switch
    {
        CppQualifiedType q => PointerFree(q.ElementType),
        CppTypedef td => PointerFree(td.ElementType),
        CppEnum e => PointerFree(e.IntegerType),
        CppPrimitiveType p when p.Kind is not (CppPrimitiveKind.Long or CppPrimitiveKind.UnsignedLong) => (p.SizeOf, p.SizeOf),
        CppArrayType { Size: > 0 } a => PointerFree(a.ElementType) is { } e ? (e.Size * a.Size, e.Align) : null,
        CppClass c => PointerFreeClass(c),
        _ => null,
    };

    static (long Size, long Align)? PointerFreeClass(CppClass c)
    {
        if (c.BaseTypes.Count > 0 || c.Fields.Any(f => f.IsBitField)) return null;
        long offset = 0, align = 1;
        foreach (var f in c.Fields.Where(f => f.StorageQualifier != CppStorageQualifier.Static))
        {
            if (PointerFree(f.Type) is not { } t) return null;
            offset = Round(offset, t.Align) + t.Size;
            align = Math.Max(align, t.Align);
        }
        var size = offset == 0 ? 1 : Round(offset, align);
        return size == c.SizeOf ? (size, align) : null;
    }

    static long Round(long value, long align) => (value + align - 1) / align * align;

    /// <summary>The C layout of a struct or union from its declaration (members of anonymous structs and unions included).</summary>
    static (long Size, long Align)? CppLayout(CppClass c, int pointerSize, ModelRegistry registry)
    {
        if (c.BaseTypes.Count > 0) return null;
        long offset = 0, size = 0, align = 1;
        foreach (var f in c.Fields.Where(f => f.StorageQualifier != CppStorageQualifier.Static))
        {
            if (f.IsBitField || CppSizeAlign(f.Type, pointerSize, registry) is not { } t) return null;
            if (c.ClassKind == CppClassKind.Union) size = Math.Max(size, t.Size);
            else offset = Round(offset, t.Align) + t.Size;
            align = Math.Max(align, t.Align);
        }
        if (c.ClassKind != CppClassKind.Union) size = offset;
        return (size == 0 ? 1 : Round(size, align), align);
    }

    static (long Size, long Align)? CppSizeAlign(CppType t, int pointerSize, ModelRegistry registry) => t switch
    {
        CppQualifiedType q => CppSizeAlign(q.ElementType, pointerSize, registry),
        CppPointerType or CppReferenceType => (pointerSize, pointerSize),
        CppArrayType { Size: > 0 } a => CppSizeAlign(a.ElementType, pointerSize, registry) is { } e ? (e.Size * a.Size, e.Align) : null,
        CppClass { IsAnonymous: true } ac => CppLayout(ac, pointerSize, registry),
        _ => SizeAlign(new TypeResolver(registry).Resolve(t).Type, pointerSize, registry) ?? PointerFree(t),
    };

    static (long Size, long Align)? SizeAlign(TRef t, int pointerSize, ModelRegistry registry) => t switch
    {
        TPrim p => Prim(p, pointerSize),
        TEnum e => Prim(e.Enum.Underlying, pointerSize),
        TPtr or TLRef or TRRef or TFnPtr => (pointerSize, pointerSize),
        TClass { Class: var c } => Of(c, pointerSize, registry) is { } l ? (l.Size, l.Align) : null,
        TArray a => SizeAlign(a.Elem, pointerSize, registry) is { } e ? (e.Size * a.Size, e.Align) : null,
        TStdArray a => SizeAlign(a.Elem, pointerSize, registry) is { } e ? (e.Size * a.Size, e.Align) : null,
        TTemplate { Kind: "sk_sp" or "unique_ptr" } => (pointerSize, pointerSize),
        _ => null,
    };

    static (long, long)? Prim(TPrim p, int pointerSize)
    {
        if (p.Typedef is "size_t" or "ptrdiff_t" or "intptr_t" or "uintptr_t") return (pointerSize, pointerSize);
        if (p.Typedef is "long" or "unsigned long") return null;
        long n = p.CAbi switch
        {
            "uint8_t" or "int8_t" or "char" => 1,
            "int16_t" or "uint16_t" => 2,
            "int32_t" or "uint32_t" or "float" => 4,
            _ => 8,
        };
        return (n, n);
    }
}
