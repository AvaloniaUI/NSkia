using System.Text.Json;
using System.Text.RegularExpressions;

namespace NSkia.Generator;

/// <summary>A module from modules.jsonc: header globs and the default C# namespace.</summary>
sealed class ModuleConfig
{
    public required string Name { get; init; }
    public required string Namespace { get; init; }
    public required List<string> Headers { get; init; }
    public Dictionary<string, string> NamespaceMap { get; init; } = new();

    /// <summary>Preprocessor definitions for parsing this module's headers (a platform's SK_BUILD_FOR_*).</summary>
    public List<string> Defines { get; init; } = new();

    /// <summary>Include directories, relative to the repository, searched before Skia's (SDK declarations for parsing).</summary>
    public List<string> Includes { get; init; } = new();

    /// <summary>The C# name of the raw native class for this module (core → Core).</summary>
    public string NativeClass => Naming.Pascal(Name);
}

/// <summary>
/// A list of name patterns from a config file. Each pattern must match at least one
/// declaration; <see cref="Unused"/> lists the ones that did not, so stale config is visible.
/// </summary>
sealed class PatternSet<T>
{
    readonly List<(string Pattern, Regex Regex, T Value)> _entries = new();
    readonly HashSet<string> _used = new();
    public string Source { get; }

    public PatternSet(string source) => Source = source;

    public void Add(string pattern, T value) => _entries.Add((pattern, Compile(pattern), value));

    public IEnumerable<string> Patterns => _entries.Select(e => e.Pattern);

    /// <summary>
    /// Patterns are C++ qualified names. "*" in the name matches any run of characters. A pattern without "("
    /// matches every overload; a pattern with "(" is compared against "name(param types)", where "*" is a pointer.
    /// </summary>
    static Regex Compile(string pattern)
    {
        // "*" is a wildcard in the name; inside "(...)" it is a pointer, matched literally.
        var paren = pattern.IndexOf('(');
        var name = paren < 0 ? pattern : pattern.Substring(0, paren);
        var parameters = paren < 0 ? "" : pattern.Substring(paren);
        var escaped = Regex.Escape(name).Replace("\\*", ".*") + Regex.Escape(parameters);
        return new Regex("^" + escaped + "$", RegexOptions.CultureInvariant);
    }

    public bool TryMatch(string name, string? signature, out T value)
    {
        foreach (var (pattern, regex, v) in _entries)
        {
            var subject = pattern.Contains('(') ? signature ?? name : name;
            if (regex.IsMatch(subject))
            {
                _used.Add(pattern);
                value = v;
                return true;
            }
        }
        value = default!;
        return false;
    }

    public bool Contains(string name, string? signature = null) => TryMatch(name, signature, out _);

    /// <summary>The values of every pattern that matches <paramref name="name"/>, in config order.</summary>
    public List<T> MatchAll(string name)
    {
        var values = new List<T>();
        foreach (var (pattern, regex, v) in _entries)
            if (regex.IsMatch(name))
            {
                _used.Add(pattern);
                values.Add(v);
            }
        return values;
    }

    public IEnumerable<string> Unused => _entries.Select(e => e.Pattern).Where(p => !_used.Contains(p));
}

sealed class BindingConfig
{
    public required List<ModuleConfig> Modules { get; init; }
    public required Dictionary<string, string> NamespaceMap { get; init; }

    /// <summary>Header pattern → preprocessor condition that thunks from matching headers are compiled under.</summary>
    public required PatternSet<string> HeaderGuards { get; init; }

    public required PatternSet<string> Deny { get; init; }
    public required PatternSet<string> Manual { get; init; }

    public required PatternSet<string> Rename { get; init; }
    public required PatternSet<bool> Nullable { get; init; }
    public required PatternSet<bool> NonNull { get; init; }
    public required PatternSet<string> Ownership { get; init; }
    public required PatternSet<bool> FastFunctions { get; init; }
    public required PatternSet<bool> CpuOnlyTypes { get; init; }
    public required PatternSet<string> SpanPairs { get; init; }
    public required PatternSet<bool> MirrorStructs { get; init; }
    public required PatternSet<bool> InternedTypes { get; init; }
    public required PatternSet<bool> ForceMethod { get; init; }
    public required PatternSet<bool> ForceProperty { get; init; }
    public required PatternSet<bool> FlagsEnums { get; init; }
    public required PatternSet<string> IntEnums { get; init; }
    public required PatternSet<bool> Blittable { get; init; }
    public required PatternSet<bool> TransientArgs { get; init; }
    public required PatternSet<string> StaticClassNames { get; init; }
    public required PatternSet<string> BindSpecializations { get; init; }
    public required PatternSet<bool> CastEdges { get; init; }
    public required PatternSet<bool> DrainReleaseQueue { get; init; }

    /// <summary>Classes that C# can implement (Directors.cs).</summary>
    public required PatternSet<bool> Directors { get; init; }
    public required HashSet<string> PropertyVerbDenylist { get; init; }

    static readonly JsonDocumentOptions JsonOptions = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public static BindingConfig Load(string bindingsDir)
    {
        using var modulesDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(bindingsDir, "modules.jsonc")), JsonOptions);
        using var denyDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(bindingsDir, "deny.jsonc")), JsonOptions);
        using var overridesDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(bindingsDir, "overrides.jsonc")), JsonOptions);

        var root = modulesDoc.RootElement;
        CheckKeys(root, "modules.jsonc", "namespaceMap", "modules", "headerGuards");
        var modules = new List<ModuleConfig>();
        foreach (var m in root.GetProperty("modules").EnumerateObject())
        {
            CheckKeys(m.Value, $"modules.jsonc:{m.Name}", "namespace", "headers", "namespaceMap", "defines", "includes");
            modules.Add(new ModuleConfig
            {
                Name = m.Name,
                Namespace = m.Value.GetProperty("namespace").GetString()!,
                Headers = m.Value.GetProperty("headers").EnumerateArray().Select(h => h.GetString()!).ToList(),
                NamespaceMap = m.Value.TryGetProperty("namespaceMap", out var nm) ? StringMap(nm) : new(),
                Defines = m.Value.TryGetProperty("defines", out var md) ? md.EnumerateArray().Select(d => d.GetString()!).ToList() : new(),
                Includes = m.Value.TryGetProperty("includes", out var mi) ? mi.EnumerateArray().Select(d => d.GetString()!).ToList() : new(),
            });
        }

        var deny = denyDoc.RootElement;
        CheckKeys(deny, "deny.jsonc", "deny", "manual");
        var o = overridesDoc.RootElement;
        CheckKeys(o, "overrides.jsonc", "rename", "nullable", "nonNull", "ownership", "fastFunctions", "cpuOnlyTypes",
            "spanPairs", "mirrorStructs", "internedTypes", "forceMethod", "forceProperty", "flagsEnums", "intEnums", "blittable", "transientArgs",
            "staticClassNames", "bindSpecializations", "castEdges", "propertyVerbDenylist", "drainReleaseQueue", "directors");

        return new BindingConfig
        {
            Modules = modules,
            NamespaceMap = root.TryGetProperty("namespaceMap", out var gnm) ? StringMap(gnm) : new(),
            HeaderGuards = MapSet(root, "headerGuards", "modules.jsonc"),
            Deny = MapSet(deny, "deny", "deny.jsonc"),
            Manual = MapSet(deny, "manual", "deny.jsonc"),
            Rename = MapSet(o, "rename", "overrides.jsonc"),
            Nullable = ListSet(o, "nullable"),
            NonNull = ListSet(o, "nonNull"),
            Ownership = MapSet(o, "ownership", "overrides.jsonc"),
            FastFunctions = ListSet(o, "fastFunctions"),
            CpuOnlyTypes = ListSet(o, "cpuOnlyTypes"),
            SpanPairs = MapSet(o, "spanPairs", "overrides.jsonc"),
            MirrorStructs = ListSet(o, "mirrorStructs"),
            InternedTypes = ListSet(o, "internedTypes"),
            ForceMethod = ListSet(o, "forceMethod"),
            ForceProperty = ListSet(o, "forceProperty"),
            FlagsEnums = ListSet(o, "flagsEnums"),
            IntEnums = MapSet(o, "intEnums", "overrides.jsonc"),
            Blittable = ListSet(o, "blittable"),
            TransientArgs = ListSet(o, "transientArgs"),
            StaticClassNames = MapSet(o, "staticClassNames", "overrides.jsonc"),
            BindSpecializations = MapSet(o, "bindSpecializations", "overrides.jsonc"),
            CastEdges = ListSet(o, "castEdges"),
            DrainReleaseQueue = ListSet(o, "drainReleaseQueue"),
            Directors = ListSet(o, "directors"),
            PropertyVerbDenylist = o.TryGetProperty("propertyVerbDenylist", out var verbs)
                ? verbs.EnumerateArray().Select(v => v.GetString()!).ToHashSet()
                : new HashSet<string>(),
        };
    }

    /// <summary>Every config entry that matched nothing. The generator fails when this is not empty.</summary>
    public IEnumerable<string> UnusedEntries()
    {
        IEnumerable<(string, IEnumerable<string>)> sets =
        [
            ("headerGuards", HeaderGuards.Unused), ("deny", Deny.Unused), ("manual", Manual.Unused), ("rename", Rename.Unused), ("nullable", Nullable.Unused),
            ("nonNull", NonNull.Unused), ("ownership", Ownership.Unused), ("fastFunctions", FastFunctions.Unused),
            ("cpuOnlyTypes", CpuOnlyTypes.Unused), ("spanPairs", SpanPairs.Unused), ("mirrorStructs", MirrorStructs.Unused),
            ("internedTypes", InternedTypes.Unused), ("forceMethod", ForceMethod.Unused), ("forceProperty", ForceProperty.Unused),
            ("flagsEnums", FlagsEnums.Unused), ("intEnums", IntEnums.Unused), ("blittable", Blittable.Unused), ("transientArgs", TransientArgs.Unused), ("staticClassNames", StaticClassNames.Unused),
            ("bindSpecializations", BindSpecializations.Unused), ("castEdges", CastEdges.Unused),
            ("drainReleaseQueue", DrainReleaseQueue.Unused), ("directors", Directors.Unused),
        ];
        foreach (var (name, unused) in sets)
            foreach (var u in unused)
                yield return $"{name}: {u}";
    }

    static void CheckKeys(JsonElement e, string where, params string[] allowed)
    {
        foreach (var p in e.EnumerateObject())
            if (!allowed.Contains(p.Name))
                throw new InvalidDataException($"{where}: unknown key '{p.Name}'");
    }

    static Dictionary<string, string> StringMap(JsonElement e) =>
        e.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetString()!);

    static PatternSet<string> MapSet(JsonElement root, string key, string file)
    {
        var set = new PatternSet<string>($"{file}:{key}");
        if (root.TryGetProperty(key, out var e))
            foreach (var p in e.EnumerateObject())
                set.Add(p.Name, p.Value.GetString()!);
        return set;
    }

    static PatternSet<bool> ListSet(JsonElement root, string key)
    {
        var set = new PatternSet<bool>($"overrides.jsonc:{key}");
        if (root.TryGetProperty(key, out var e))
            foreach (var v in e.EnumerateArray())
                set.Add(v.GetString()!, true);
        return set;
    }
}
