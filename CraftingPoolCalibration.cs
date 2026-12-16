using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;

internal static class CraftingPoolCalibration
{
    public sealed class Addition
    {
        public int Pool, Id, Quality;
        public float Weight;
    }

    static readonly string[] Names = { "treasure", "shop", "boss", "devil", "angel", "secret", "library", "shellGame", "goldenChest", "redChest", "beggar", "demonBeggar", "curse" };

    public static Addition[] Load(string root, Entry[] mods)
    {
        if (String.IsNullOrEmpty(root) || mods.Length == 0) return new Addition[0];
        var unique = mods.Where(entry => entry.ObjectKind == 0 && entry.ModQuality >= 0)
            .GroupBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.OrdinalIgnoreCase);
        var result = new List<Addition>();
        try
        {
            string directory = Path.Combine(root, "mods");
            if (!Directory.Exists(directory) || unique.Count == 0) return new Addition[0];
            foreach (var mod in Directory.EnumerateDirectories(directory).Take(256))
            {
                if ((File.GetAttributes(mod) & FileAttributes.ReparsePoint) != 0 || File.Exists(Path.Combine(mod, "disable.it"))) continue;
                Read(Path.Combine(mod, "content", "itempools.xml"), unique, result);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return result.ToArray();
    }

    static void Read(string path, Dictionary<string, Entry> names, List<Addition> result)
    {
        if (!File.Exists(path)) return;
        try
        {
            using (var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 1048576 }))
            {
                int pool = -1;
                while (result.Count < 4000 && reader.Read())
                {
                    if (reader.NodeType == XmlNodeType.EndElement && reader.Name == "Pool") pool = -1;
                    if (reader.NodeType != XmlNodeType.Element) continue;
                    if (reader.Name == "Pool")
                    {
                        string name = reader.GetAttribute("Name");
                        pool = Array.FindIndex(Names, value => String.Equals(value, name, StringComparison.OrdinalIgnoreCase));
                        if (String.Equals(name, "planetarium", StringComparison.OrdinalIgnoreCase)) pool = 26;
                        if (reader.IsEmptyElement) pool = -1;
                    }
                    else if (pool >= 0 && reader.Name == "Item")
                    {
                        Entry item;
                        float weight;
                        string name = reader.GetAttribute("Name");
                        if (name != null && names.TryGetValue(name, out item) && Single.TryParse(reader.GetAttribute("Weight"), NumberStyles.Float,
                            CultureInfo.InvariantCulture, out weight) && weight > 0 && weight <= 100)
                            result.Add(new Addition { Pool = pool, Id = item.Id, Quality = item.ModQuality, Weight = weight });
                    }
                }
            }
        }
        catch (XmlException) { }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
