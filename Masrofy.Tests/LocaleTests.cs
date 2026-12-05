using System.Text.Json;
using System.Text.RegularExpressions;

namespace Masrofy.Tests;

public class LocaleTests
{
    private static readonly string WwwRoot = Path.GetFullPath(
        Path.Combine(AppContext.BaseDirectory, "../../../../Masrofy/wwwroot"));

    private static Dictionary<string, string> Load(string file)
    {
        var path = Path.Combine(WwwRoot, "locales", file);
        Assert.True(File.Exists(path), $"missing locale file: {path}");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        Walk(doc.RootElement, "", result);
        return result;

        static void Walk(JsonElement node, string prefix, Dictionary<string, string> acc)
        {
            if (node.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in node.EnumerateObject())
                    Walk(prop.Value, prefix.Length == 0 ? prop.Name : prefix + "." + prop.Name, acc);
            }
            else
            {
                acc[prefix] = node.ToString();
            }
        }
    }

    [Fact]
    public void ArAndEn_HaveIdenticalKeySets()
    {
        var ar = Load("ar.json");
        var en = Load("en.json");

        var missingInEn = ar.Keys.Except(en.Keys).OrderBy(k => k).ToList();
        var missingInAr = en.Keys.Except(ar.Keys).OrderBy(k => k).ToList();

        Assert.True(missingInEn.Count == 0 && missingInAr.Count == 0,
            $"locale key mismatch — missing in en: [{string.Join(", ", missingInEn)}], " +
            $"missing in ar: [{string.Join(", ", missingInAr)}]");
        Assert.Equal(274, ar.Count);
    }

    [Fact]
    public void EveryReferencedKey_ExistsInBothLocales()
    {
        var ar = Load("ar.json");
        var en = Load("en.json");
        var referenced = new HashSet<string>(StringComparer.Ordinal);

        var html = File.ReadAllText(Path.Combine(WwwRoot, "index.html"));
        foreach (Match m in Regex.Matches(html, @"data-i18n(?:-ph)?=""([^""]+)"""))
            referenced.Add(m.Groups[1].Value);

        var js = File.ReadAllText(Path.Combine(WwwRoot, "app.js"));
        foreach (Match m in Regex.Matches(js, @"data-i18n(?:-ph)?=\s*""([^""]+)"""))
            referenced.Add(m.Groups[1].Value);
        foreach (Match m in Regex.Matches(js, @"\bt\(\s*""([^""]+)""\s*[,)]"))
            referenced.Add(m.Groups[1].Value);
        foreach (Match m in Regex.Matches(js, @"\bt\(\s*'([^']+)'\s*[,)]"))
            referenced.Add(m.Groups[1].Value);

        Assert.NotEmpty(referenced);

        var missing = referenced
            .Where(k => !ar.ContainsKey(k) && !k.EndsWith('.'))
            .OrderBy(k => k)
            .ToList();
        var missingPrefix = referenced
            .Where(k => k.EndsWith('.') && ar.Keys.All(a => !a.StartsWith(k, StringComparison.Ordinal)))
            .OrderBy(k => k)
            .ToList();

        Assert.True(missing.Count == 0 && missingPrefix.Count == 0,
            $"keys referenced but not translated — exact: [{string.Join(", ", missing)}], " +
            $"prefix: [{string.Join(", ", missingPrefix)}]");

        var missingEn = referenced.Where(k => !en.ContainsKey(k) && !k.EndsWith('.')).ToList();
        Assert.True(missingEn.Count == 0, $"missing in en: [{string.Join(", ", missingEn)}]");
    }
}
