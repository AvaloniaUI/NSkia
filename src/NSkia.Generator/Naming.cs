using System.Security.Cryptography;
using System.Text;

namespace NSkia.Generator;

static class Naming
{
    static readonly HashSet<string> CsKeywords =
    [
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked", "class", "const",
        "continue", "decimal", "default", "delegate", "do", "double", "else", "enum", "event", "explicit", "extern",
        "false", "finally", "fixed", "float", "for", "foreach", "goto", "if", "implicit", "in", "int", "interface",
        "internal", "is", "lock", "long", "namespace", "new", "null", "object", "operator", "out", "override",
        "params", "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short",
        "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true", "try", "typeof",
        "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual", "void", "volatile", "while",
        "scoped", "value",
    ];

    /// <summary>PascalCase for methods and free functions: drawRect → DrawRect, getBlendMode_or → GetBlendModeOr.</summary>
    public static string Pascal(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;
        var parts = name.Split('_', StringSplitOptions.RemoveEmptyEntries);
        var sb = new StringBuilder();
        foreach (var part in parts)
        {
            sb.Append(char.ToUpperInvariant(part[0]));
            sb.Append(part, 1, part.Length - 1);
        }
        var result = sb.ToString();
        if (result.Length == 0) result = "_";
        if (char.IsDigit(result[0])) result = "_" + result;
        return result;
    }

    /// <summary>Field name: drop the "f" prefix (fLeft → Left), then PascalCase.</summary>
    public static string Field(string name)
    {
        if (name.Length > 1 && name[0] == 'f' && char.IsUpper(name[1]))
            name = name.Substring(1);
        return Pascal(name);
    }

    /// <summary>A parameter or local name that is a valid C# identifier.</summary>
    public static string Param(string name, int index)
    {
        if (string.IsNullOrEmpty(name)) return "p" + index;
        return CsKeywords.Contains(name) ? "@" + name : name;
    }

    /// <summary>
    /// Enum member names: drop the leading "k", drop a redundant "_EnumName" suffix or a "_Suffix" that the enum
    /// name starts with, drop a "_Suffix" shared by every member. The C++ casing is kept otherwise.
    /// </summary>
    public static List<string> EnumMembers(string enumName, IReadOnlyList<string> members)
    {
        var names = members.Select(m =>
        {
            var n = m;
            if (n.Length > 1 && n[0] == 'k' && (char.IsUpper(n[1]) || char.IsDigit(n[1]) || n[1] == '_'))
                n = n.Substring(1).TrimStart('_');
            foreach (var suffix in new[] { "_" + enumName, "_Sk" + enumName.TrimStart('S', 'k') })
                if (n.EndsWith(suffix, StringComparison.Ordinal) && n.Length > suffix.Length)
                    n = n.Substring(0, n.Length - suffix.Length);
            // kZeroPixels_AllocFlag in AllocFlags, kPreserveLCDText_SaveLayerFlag in SaveLayerFlagsSet.
            var last = n.LastIndexOf('_');
            if (last > 0 && last < n.Length - 1 && enumName.StartsWith(n.Substring(last + 1), StringComparison.Ordinal))
                n = n.Substring(0, last);
            return n;
        }).ToList();

        if (names.Count > 1)
        {
            var idx = names[0].LastIndexOf('_');
            if (idx > 0)
            {
                var common = names[0].Substring(idx);
                if (names.All(n => n.EndsWith(common, StringComparison.Ordinal) && n.Length > common.Length))
                    names = names.Select(n => n.Substring(0, n.Length - common.Length)).ToList();
            }
        }

        for (var i = 0; i < names.Count; i++)
        {
            if (names[i].Length == 0) names[i] = members[i];
            if (char.IsDigit(names[i][0])) names[i] = "_" + names[i];
            if (CsKeywords.Contains(names[i])) names[i] = "@" + names[i];
        }

        // Stripping must not create duplicates; fall back to the raw member names if it does.
        if (names.Distinct().Count() != names.Count)
        {
            var seen = new Dictionary<string, int>();
            for (var i = 0; i < names.Count; i++)
            {
                if (seen.TryGetValue(names[i], out var count))
                {
                    seen[names[i]] = count + 1;
                    names[i] = Pascal(members[i]);
                }
                else seen[names[i]] = 1;
            }
        }
        return names;
    }

    /// <summary>First 8 hex digits of SHA-256: the stable overload suffix of a thunk name.</summary>
    public static string Hash8(string canonical)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexStringLower(bytes, 0, 4);
    }

    /// <summary>C++ qualified name to a C identifier fragment: skia::textlayout::Paragraph → skia_textlayout_Paragraph.</summary>
    public static string CIdent(string qualified)
    {
        var sb = new StringBuilder(qualified.Length);
        foreach (var ch in qualified.Replace("::", "_"))
            sb.Append(char.IsLetterOrDigit(ch) || ch == '_' ? ch : '_');
        return sb.ToString();
    }

    /// <summary>Splits a camelCase identifier into words: drawRect → [draw, Rect].</summary>
    public static string FirstWord(string name)
    {
        var i = 1;
        while (i < name.Length && !char.IsUpper(name[i]) && name[i] != '_') i++;
        return name.Substring(0, i).ToLowerInvariant();
    }
}
