using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

internal sealed class CatalogOverrides
{
    internal sealed class Lookup
    {
        public readonly int Achievement;
        public readonly string Pools;
        public Lookup(int achievement, string pools) { Achievement = achievement; Pools = pools; }
    }

    readonly Dictionary<int, Entry> achievements = new Dictionary<int, Entry>();
    readonly Dictionary<int, Entry> items = new Dictionary<int, Entry>();
    public readonly Dictionary<int, Lookup> Lookups = new Dictionary<int, Lookup>();
    static readonly Lazy<CatalogOverrides> InstalledData = new Lazy<CatalogOverrides>(() => LoadFile(AppDomain.CurrentDomain.BaseDirectory,
        "catalog_override.tsv", ReadCatalog, () => new CatalogOverrides(), status => catalogStatus = status));
    static readonly Lazy<Dictionary<int, string[]>> InstalledAliases = new Lazy<Dictionary<int, string[]>>(() => LoadFile(AppDomain.CurrentDomain.BaseDirectory,
        "alias_override.tsv", ReadAliases, () => new Dictionary<int, string[]>(), status => aliasStatus = status));
    static string aliasStatus, catalogStatus;
    public static string AliasStatus { get { return StatusLine("alias_override.tsv", InstalledAliases, () => aliasStatus); } }
    public static string CatalogStatus { get { return StatusLine("catalog_override.tsv", InstalledData, () => catalogStatus); } }
    static string StatusLine<T>(string name, Lazy<T> data, Func<string> status) { GC.KeepAlive(data.Value); return name + " · " + status(); }
    public static CatalogOverrides Installed { get { return InstalledData.Value; } }

    public static CatalogOverrides Load(string directory)
    {
        return LoadFile(directory, "catalog_override.tsv", ReadCatalog, () => new CatalogOverrides());
    }

    public static Dictionary<int, string[]> LoadAliases(string directory)
    {
        return LoadFile(directory, "alias_override.tsv", ReadAliases, () => new Dictionary<int, string[]>());
    }

    public static bool GetAliases(int id, out string[] aliases) { return InstalledAliases.Value.TryGetValue(id, out aliases); }

    static T LoadFile<T>(string directory, string name, Func<IEnumerable<string>, T> parse, Func<T> fallback, Action<string> report = null)
    {
        try
        {
            using (var stream = new FileStream(Path.Combine(directory, name), FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var reader = new StreamReader(stream, new UTF8Encoding(false, true)))
            {
                if (stream.Length > 1024 * 1024) throw new FormatException();
                var result = parse(reader.ReadToEnd().Split('\n'));
                if (report != null) report("已加载");
                return result;
            }
        }
        catch (FileNotFoundException) { if (report != null) report("使用内置"); return fallback(); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (FormatException) { }
        catch (DecoderFallbackException) { }
        catch (ArgumentException) { }
        if (report != null) report("读取失败 · 已回退内置");
        return fallback();
    }

    static IEnumerable<string[]> Rows(IEnumerable<string> lines)
    {
        foreach (var raw in lines)
        {
            string line = raw.TrimEnd('\r');
            if (String.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#", StringComparison.Ordinal)) continue;
            if (line.Length > 4096 || line.Any(ch => Char.IsControl(ch) && ch != '\t')) throw new FormatException();
            yield return line.Split('\t');
        }
    }

    static int Number(string value, int min, int max)
    {
        int number;
        if (!Int32.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number) || number < min || number > max)
            throw new FormatException();
        return number;
    }

    static Dictionary<int, string[]> ReadAliases(IEnumerable<string> lines)
    {
        var rows = new Dictionary<int, List<string>>();
        foreach (var row in Rows(lines))
        {
            if (row.Length < 2 || row.Length > 17) throw new FormatException();
            int id = Number(row[0], 1, 732);
            var values = row.Skip(1).Select(x => x.Trim()).ToArray();
            if (values.Any(value => value.Length == 0 || value.Length > 60)) throw new FormatException();
            List<string> existing;
            if (!rows.TryGetValue(id, out existing)) rows.Add(id, existing = new List<string>());
            existing.AddRange(values);
            if (existing.Count > 32) throw new FormatException();
        }
        return rows.ToDictionary(entry => entry.Key, entry => entry.Value.Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
    }

    static CatalogOverrides ReadCatalog(IEnumerable<string> lines)
    {
        var result = new CatalogOverrides();
        foreach (var row in Rows(lines))
        {
            if (row.Length < 4) throw new FormatException();
            string kind = row[0];
            int id = Number(row[1], 1, kind == "A" ? 20000 : 732);
            if (kind == "L" && row.Length == 4)
            {
                result.Lookups.Add(id, new Lookup(Number(row[2], -1, 20000), row[3]));
                continue;
            }
            if (String.IsNullOrWhiteSpace(row[2]) || String.IsNullOrWhiteSpace(row[3])) throw new FormatException();
            var entry = new Entry { Id = id, Name = row[2], Chinese = row[3] };
            if (kind == "A" && row.Length == 11 && (row[9] == "0" || row[9] == "1"))
            {
                entry.Rule = row[4]; entry.Reward = row[5]; entry.Type = row[6]; entry.Character = row[7];
                entry.Target = row[8]; entry.IsCharacter = row[9] == "1"; entry.OriginalRule = row[10];
                result.achievements.Add(id, entry);
            }
            else if (kind == "I" && row.Length == 7)
            {
                entry.Item = true; entry.Unlock = Number(row[4], -1, 20000);
                entry.ItemType = Number(row[5], 0, 4); entry.Effect = row[6];
                result.items.Add(id, entry);
            }
            else throw new FormatException();
        }
        return result;
    }

    public void Apply(Catalog catalog)
    {
        ApplyRows(catalog.Achievements, achievements);
        ApplyRows(catalog.Items, items);
        foreach (var change in achievements) catalog.ByAchievement[change.Key] = change.Value;
    }

    static void ApplyRows(List<Entry> current, Dictionary<int, Entry> overrides)
    {
        foreach (var change in overrides.OrderBy(item => item.Key))
        {
            int index = current.FindIndex(row => row.Id == change.Key);
            if (index < 0) current.Add(change.Value); else current[index] = change.Value;
        }
    }
}
