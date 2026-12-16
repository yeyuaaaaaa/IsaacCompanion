using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

internal static class AliasSearch
{
    static readonly Dictionary<int, string[]> Aliases = new Dictionary<int, string[]> {
        { 114, new[] { "妈刀", "妈妈刀" } }, { 81, new[] { "死猫", "九命猫" } }, { 118, new[] { "硫磺火", "硫磺" } },
        { 636, new[] { "R键", "R Key" } }, { 105, new[] { "D6", "六面骰" } }, { 245, new[] { "2020", "20/20", "双眼" } },
        { 331, new[] { "神性" } }, { 182, new[] { "圣心" } }, { 2, new[] { "大眼" } }, { 68, new[] { "大眼", "科技" } },
        { 395, new[] { "科技X", "科技十" } }, { 723, new[] { "计数骰", "反向骰" } }, { 628, new[] { "死亡证明", "死证" } },
        { 330, new[] { "豆浆" } }, { 169, new[] { "独眼巨人", "大眼" } }, { 149, new[] { "吐根", "炸弹眼" } },
        { 52, new[] { "史诗胎儿", "导弹" } }, { 168, new[] { "胎儿博士" } }, { 153, new[] { "变异蜘蛛", "四眼" } },
        { 108, new[] { "圣饼" } }, { 313, new[] { "圣斗篷" } }, { 399, new[] { "虚空黑洞" } }, { 579, new[] { "灵魂出窍" } }
    };
    static readonly Dictionary<char, char> Letters = LoadLetters();
    static readonly Dictionary<string, string> Cache = new Dictionary<string, string>(StringComparer.Ordinal);

    static Dictionary<char, char> LoadLetters()
    {
        var result = new Dictionary<char, char>();
        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("pinyin.tsv"), Encoding.UTF8))
            for (int c = reader.Read(); c >= 0; c = reader.Read())
            {
                int first = reader.Read();
                if (first < 0) break;
                result[(char)c] = (char)first;
            }
        return result;
    }

    static string Initials(string name)
    {
        if (String.IsNullOrEmpty(name)) return "";
        string initials;
        if (Cache.TryGetValue(name, out initials)) return initials;
        var result = new StringBuilder(name.Length);
        foreach (char ch in name)
        {
            char value;
            if (Letters.TryGetValue(ch, out value)) result.Append(value);
            else if (ch <= 127 && Char.IsLetterOrDigit(ch)) result.Append(Char.ToLowerInvariant(ch));
        }
        initials = result.ToString();
        Cache[name] = initials;
        return initials;
    }

    public static bool MatchesName(string name, string query)
    {
        if (name == null) return false;
        if (name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (query.Length < 2 || !query.All(ch => ch <= 127 && Char.IsLetterOrDigit(ch))) return false;
        return Initials(name).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    static IEnumerable<string> NamesFor(Entry entry)
    {
        yield return entry.Chinese;
        if (!entry.Item || entry.ObjectKind != 0) yield break;
        string[] names;
        if (CatalogOverrides.GetAliases(entry.Id, out names))
            foreach (string name in names) yield return name;
        if (Aliases.TryGetValue(entry.Id, out names))
            foreach (string name in names) yield return name;
    }

    public static bool For(Entry entry, string query)
    {
        return NamesFor(entry).Any(name => MatchesName(name, query));
    }

    public static int Rank(Entry entry, string query)
    {
        // Exact identifiers, names, and aliases appear before partial matches, even in short lists.
        const StringComparison comparison = StringComparison.OrdinalIgnoreCase;
        if (entry.Id.ToString() == query || String.Equals(entry.Name, query, comparison)) return 0;
        var names = NamesFor(entry).ToArray();
        if (names.Any(name => String.Equals(name, query, comparison))) return 0;
        if (query.Length >= 2 && names.Any(name => String.Equals(Initials(name), query, comparison))) return 1;
        return 2;
    }
}
