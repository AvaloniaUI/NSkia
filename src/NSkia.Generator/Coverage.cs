using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace NSkia.Generator;

/// <summary>Writes artifacts/coverage/coverage.{json,md} and checks bindings/coverage-baseline.json (spec section 5.5).</summary>
static class Coverage
{
    sealed record Entry(string Module, string Header, string Kind, string Name, DeclState State, string? Reason, string Alloc, string? Promoted);

    static List<Entry> Collect(ModelRegistry registry, Collector collector)
    {
        var entries = new List<Entry>();
        foreach (var c in registry.Classes.Distinct())
            entries.Add(new Entry(c.Module.Name, c.Header, "class:" + c.Kind, c.CppName, c.State, c.Reason, "", null));
        foreach (var e in registry.Enums)
            entries.Add(new Entry(e.Module.Name, e.Header, "enum", e.CppName, e.State, e.Reason, "", null));
        foreach (var m in registry.AllMembers)
        {
            var alloc = m.CsMethods.Where(c => c.IsPrimary).Select(c => c.Alloc).FirstOrDefault() ?? "";
            entries.Add(new Entry(m.Module.Name, m.Header, m.Kind.ToString(), m.Signature, m.State, m.Reason, m.State == DeclState.Bound ? alloc : "", m.PromotedTo));
        }
        foreach (var s in collector.SkippedTypes)
            entries.Add(new Entry(s.Module, s.Header, "type", s.Name, s.State, s.Reason, "", null));
        return entries.OrderBy(e => e.Module, StringComparer.Ordinal).ThenBy(e => e.Header, StringComparer.Ordinal)
            .ThenBy(e => e.Name, StringComparer.Ordinal).ToList();
    }

    public static Dictionary<string, int> Write(string dir, BindingConfig config, ModelRegistry registry, Collector collector)
    {
        Directory.CreateDirectory(dir);
        var entries = Collect(registry, collector);
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);

        var json = new JsonObject();
        var modules = new JsonObject();
        var md = new StringBuilder();
        md.AppendLine("# NSkia binding coverage");
        md.AppendLine();
        md.AppendLine("| Module | Bound | Manual | Denied | Unsupported | Bound + Manual % |");
        md.AppendLine("|---|---:|---:|---:|---:|---:|");
        foreach (var g in entries.GroupBy(e => e.Module))
        {
            int C(DeclState s) => g.Count(e => e.State == s);
            var total = g.Count();
            var ok = C(DeclState.Bound) + C(DeclState.Manual);
            counts[g.Key] = ok;
            md.AppendLine($"| {g.Key} | {C(DeclState.Bound)} | {C(DeclState.Manual)} | {C(DeclState.Denied)} | {C(DeclState.Unsupported)} | {(total == 0 ? 0 : 100.0 * ok / total):F1} |");
            var mod = new JsonObject
            {
                ["bound"] = C(DeclState.Bound), ["manual"] = C(DeclState.Manual),
                ["denied"] = C(DeclState.Denied), ["unsupported"] = C(DeclState.Unsupported),
                ["allocations"] = new JsonObject(g.Where(e => e.Alloc.Length > 0).GroupBy(e => e.Alloc).OrderBy(x => x.Key, StringComparer.Ordinal)
                    .Select(x => KeyValuePair.Create(x.Key, (JsonNode?)x.Count()))),
            };
            var headers = new JsonObject();
            foreach (var h in g.GroupBy(e => e.Header))
            {
                var arr = new JsonArray();
                foreach (var e in h)
                {
                    var o = new JsonObject { ["kind"] = e.Kind, ["name"] = e.Name, ["state"] = e.State.ToString() };
                    if (e.Reason != null) o["reason"] = e.Reason;
                    if (e.Alloc.Length > 0) o["alloc"] = e.Alloc;
                    if (e.Promoted != null) o["property"] = e.Promoted;
                    arr.Add(o);
                }
                headers[h.Key] = arr;
            }
            mod["headers"] = headers;
            modules[g.Key] = mod;
        }
        json["modules"] = modules;

        md.AppendLine();
        md.AppendLine("## Allocation classes of bound members");
        md.AppendLine();
        md.AppendLine("| Module | none | wrapper | borrowed-wrapper | copy | array | string | delegate | intern-miss |");
        md.AppendLine("|---|---:|---:|---:|---:|---:|---:|---:|---:|");
        foreach (var g in entries.Where(e => e.State == DeclState.Bound && e.Alloc.Length > 0).GroupBy(e => e.Module))
        {
            int A(string a) => g.Count(e => e.Alloc == a);
            md.AppendLine($"| {g.Key} | {A("none")} | {A("wrapper")} | {A("borrowed-wrapper")} | {A("copy")} | {A("array")} | {A("string")} | {A("delegate")} | {A("intern-miss")} |");
        }

        md.AppendLine();
        md.AppendLine("## Property promotions");
        md.AppendLine();
        foreach (var e in entries.Where(e => e.Promoted != null))
            md.AppendLine($"- `{e.Name}` → `{e.Promoted}`");

        md.AppendLine();
        md.AppendLine("## Overrides in effect");
        md.AppendLine();
        foreach (var p in config.Nullable.Patterns) md.AppendLine($"- nullable: `{p}`");
        foreach (var p in config.NonNull.Patterns) md.AppendLine($"- nonNull: `{p}`");
        foreach (var p in config.Ownership.Patterns) md.AppendLine($"- ownership: `{p}`");

        foreach (var g in entries.GroupBy(e => e.Module))
        {
            md.AppendLine();
            md.AppendLine($"## {g.Key}");
            foreach (var h in g.GroupBy(e => e.Header))
            {
                md.AppendLine();
                md.AppendLine($"### {h.Key}");
                md.AppendLine();
                md.AppendLine("| State | Kind | Declaration | Reason | Alloc |");
                md.AppendLine("|---|---|---|---|---|");
                foreach (var e in h)
                    md.AppendLine($"| {e.State} | {e.Kind} | `{e.Name.Replace("|", "\\|")}` | {e.Reason?.Replace("|", "\\|")} | {e.Alloc} |");
            }
        }

        File.WriteAllText(Path.Combine(dir, "coverage.json"), json.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
        File.WriteAllText(Path.Combine(dir, "coverage.md"), md.ToString());
        return counts;
    }

    /// <summary>Fails when a module's Bound + Manual count falls below the baseline. Returns the failures.</summary>
    public static List<string> CheckBaseline(string baselinePath, Dictionary<string, int> counts, bool update)
    {
        var failures = new List<string>();
        if (update || !File.Exists(baselinePath))
        {
            var obj = new JsonObject();
            foreach (var (k, v) in counts.OrderBy(x => x.Key, StringComparer.Ordinal)) obj[k] = v;
            File.WriteAllText(baselinePath, obj.ToJsonString(new JsonSerializerOptions { WriteIndented = true }) + "\n");
            return failures;
        }
        var baseline = JsonNode.Parse(File.ReadAllText(baselinePath))!.AsObject();
        foreach (var (module, node) in baseline)
        {
            var expected = node!.GetValue<int>();
            var actual = counts.GetValueOrDefault(module);
            if (actual < expected)
                failures.Add($"{module}: {actual} bound + manual declarations, baseline is {expected}");
        }
        return failures;
    }
}
