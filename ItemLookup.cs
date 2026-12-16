using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

internal static class ItemLookup
{
    sealed class ItemSource
    {
        public readonly int Achievement;
        public readonly string Pools;

        public ItemSource(int achievement, string pools)
        {
            Achievement = achievement;
            Pools = pools.Length == 0 ? null : pools;
        }
    }

    static readonly Dictionary<int, ItemSource> Sources = ReadSources();

    static Dictionary<int, ItemSource> ReadSources()
    {
        var result = new Dictionary<int, ItemSource>();
        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("item_lookup.tsv"), Encoding.UTF8))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                if (line.StartsWith("#", StringComparison.Ordinal)) continue;
                var fields = line.Split(new[] { '\t' }, 3);
                int id, achievement;
                if (fields.Length == 3 && Int32.TryParse(fields[0], NumberStyles.None, CultureInfo.InvariantCulture, out id)
                    && Int32.TryParse(fields[1], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out achievement))
                    result.Add(id, new ItemSource(achievement, fields[2]));
            }
        }
        foreach (var entry in CatalogOverrides.Installed.Lookups)
            result[entry.Key] = new ItemSource(entry.Value.Achievement, entry.Value.Pools);
        return result;
    }

    public static string PoolFor(int id)
    {
        ItemSource source;
        return Sources.TryGetValue(id, out source) ? source.Pools : null;
    }

    public static string[] RegularPools(int id)
    {
        const string prefix = "常规道具池 · ";
        string text = PoolFor(id);
        if (text == null || !text.StartsWith(prefix, StringComparison.Ordinal)) return new[] { "无已知常规道具池" };
        int end = text.IndexOf("  |  ", StringComparison.Ordinal);
        string regular = end < 0 ? text.Substring(prefix.Length) : text.Substring(prefix.Length, end - prefix.Length);
        return regular.Split(new[] { '、' }, StringSplitOptions.RemoveEmptyEntries);
    }

    public static int AchievementFor(Entry item)
    {
        ItemSource source;
        return Sources.TryGetValue(item.Id, out source) && source.Achievement != 0 ? source.Achievement : item.Unlock;
    }

    public static string UnlockRule(Entry requirement, bool defaultUnlock)
    {
        if (requirement != null) return requirement.Rule;
        return defaultUnlock ? "默认解锁" : "暂无确认的解锁条件";
    }

    public static string Describe(Entry item, SaveState save, Entry requirement, bool defaultUnlock, string pools)
    {
        var progress = LibraryProgress.For(item, save, requirement, defaultUnlock);
        return item.Display + "  #" + item.Id + "    ·    " + progress.Display + "\r\n" +
            "解锁条件 · " + UnlockRule(requirement, defaultUnlock) + "\r\n" +
            "出现来源 · " + (pools ?? "暂无已核实的道具池，可能来自特殊事件或固定掉落。") + "\r\n" +
            "效果 · " + item.Effect;
    }
}
