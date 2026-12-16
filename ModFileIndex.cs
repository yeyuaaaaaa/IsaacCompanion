using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

internal sealed class ModFileIndex
{
    internal sealed class Definition
    {
        public string Folder, ModName, Name, Gfx, Sprite;
        public int Kind;
    }

    internal sealed class Match
    {
        public Definition Owner;
        public bool Ambiguous;
    }

    static readonly string[,] Titles = {
        { "Fiend Folio", "恶魔图鉴" }, { "Epiphany", "主显节" }, { "Revelations", "启示录" },
        { "Retribution", "惩戒" }, { "Samael", "萨麦尔" }, { "Andromeda", "仙女座" },
        { "Community Remix", "社区重制" }, { "The Future", "未来层" }, { "Fall from Grace", "锅炉层" },
        { "Heaven's Call", "天界呼唤" }, { "Tainted Treasure Rooms", "堕化道具房" }, { "Deliverance", "解脱" }
    };
    static readonly Regex Cjk = new Regex(@"[\u3400-\u9fff]", RegexOptions.CultureInvariant);
    readonly Dictionary<string, List<Definition>> names = new Dictionary<string, List<Definition>>(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<string, List<Definition>> paths = new Dictionary<string, List<Definition>>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly ModEidTranslations translations = new ModEidTranslations();
    readonly Dictionary<string, string> unknownSprites = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    string[] enabledRoots = new string[0];
    int definitionCount;

    public static bool Chinese(string value) { return value != null && Cjk.IsMatch(value); }
    public static string Label(string original)
    {
        if (Chinese(original)) return original;
        string normalized = original.Replace('’', '\'');
        for (int i = 0; i < Titles.GetLength(0); i++)
            if (Regex.IsMatch(normalized, @"(?<![\p{L}\p{N}])" + Regex.Escape(Titles[i, 0]) + @"(?![\p{L}\p{N}])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                return Titles[i, 1] + " (" + original + ")";
        return original;
    }

    public static ModFileIndex Scan(string root)
    {
        var index = new ModFileIndex();
        if (String.IsNullOrWhiteSpace(root)) return index;
        string mods = Path.Combine(root, "mods");
        var enabled = Directories(mods, 512).Where(path => !File.Exists(Path.Combine(path, "disable.it"))).ToArray();
        index.enabledRoots = enabled;
        foreach (string mod in enabled)
        {
            index.folders.Add(Path.GetFileName(mod));
            index.ScanDefinitions(mod);
        }
        index.translations.Scan(enabled);
        return index;
    }

    void ScanDefinitions(string mod)
    {
        string folder = Path.GetFileName(mod);
        string title = folder;
        XmlDocument metadata = ReadXml(Path.Combine(mod, "metadata.xml"));
        if (metadata != null)
        {
            XmlNode name = metadata.SelectSingleNode("/metadata/name");
            if (name != null && name.InnerText.Trim().Length > 0) title = name.InnerText.Trim();
        }
        if (title.Length > 160) title = title.Substring(0, 160);
        string content = Path.Combine(mod, "content");
        if (!SafePath(content)) return;
        foreach (string file in new[] { "items.xml", "pocketitems.xml" })
        {
            XmlDocument data = ReadXml(Path.Combine(content, file));
            if (data == null || data.DocumentElement == null) continue;
            string prefix = data.DocumentElement.GetAttribute("gfxroot");
            foreach (XmlElement node in data.DocumentElement.ChildNodes.OfType<XmlElement>())
            {
                int kind;
                switch (node.Name.ToLowerInvariant())
                {
                    case "passive": case "active": case "familiar": kind = 0; break;
                    case "trinket": kind = 1; break;
                    default: continue;
                }
                string name = node.GetAttribute("name").Trim();
                if (name.Length == 0 || name.Length > 256) continue;
                if (++definitionCount > 25000) return;
                string gfx = GfxPath(node.GetAttribute("gfx"), prefix);
                var definition = new Definition { Folder = folder, ModName = title, Name = name, Kind = kind, Gfx = gfx, Sprite = Sprite(mod, gfx) };
                Add(names, kind + ":" + name, definition);
                if (gfx.Length > 0) Add(paths, kind + ":" + gfx, definition);
            }
        }
    }

    static void Add(Dictionary<string, List<Definition>> index, string key, Definition item)
    {
        List<Definition> list;
        if (!index.TryGetValue(key, out list)) index[key] = list = new List<Definition>();
        list.Add(item);
    }

    public bool ContainsFolder(string folder) { return folders.Contains(folder); }

    public Match Resolve(int kind, string name, string gfx)
    {
        gfx = GfxPath(gfx, "");
        List<Definition> byName, byPath;
        names.TryGetValue(kind + ":" + name, out byName);
        paths.TryGetValue(kind + ":" + gfx, out byPath);
        if (byName != null && byPath != null)
        {
            var both = byName.Intersect(byPath).ToArray();
            if (both.Length > 0) return Pick(both);
        }
        if (byName != null)
        {
            // Some game/API combinations report only the image filename.
            var compatible = byName.Where(item => gfx.Length == 0 || item.Gfx.Length == 0 ||
                (IsBareGfx(gfx) && Path.GetFileName(item.Gfx).Equals(Path.GetFileName(gfx), StringComparison.OrdinalIgnoreCase))).ToArray();
            if (compatible.Length > 0) return Pick(compatible);
            return new Match { Ambiguous = true };
        }
        // Localized ItemConfig names can differ from XML. A unique full path still identifies the definition.
        if (byPath != null) return Pick(byPath);
        return new Match();
    }

    static bool IsBareGfx(string path)
    {
        const string standard = "gfx\\items\\";
        return path.StartsWith(standard, StringComparison.OrdinalIgnoreCase) && path.IndexOf('\\', standard.Length) < 0;
    }

    static Match Pick(IEnumerable<Definition> items)
    {
        var candidates = items.GroupBy(item => item.Folder + "\0" + item.Name + "\0" + item.Gfx, StringComparer.OrdinalIgnoreCase).Select(group => group.First()).Take(2).ToArray();
        return candidates.Length == 1 ? new Match { Owner = candidates[0] } : new Match { Ambiguous = true };
    }

    public ModEidTranslations.Text Translation(int kind, int id, string name, Match match)
    {
        if (match.Ambiguous) return null;
        List<Definition> sameName;
        names.TryGetValue(kind + ":" + name, out sameName);
        return translations.Find(kind, id, name, match.Owner == null ? null : match.Owner.Folder, sameName == null || sameName.Select(item => item.Folder).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1);
    }

    static XmlDocument ReadXml(string file)
    {
        try
        {
            if (!File.Exists(file) || !SafePath(file) || new FileInfo(file).Length > 2 * 1024 * 1024) return null;
            var document = new XmlDocument { XmlResolver = null };
            using (var reader = XmlReader.Create(file, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 2 * 1024 * 1024 })) document.Load(reader);
            return document;
        }
        catch (XmlException) { return null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
    }

    static string GfxPath(string value, string prefix)
    {
        string path = (value ?? "").Trim().Replace('/', '\\');
        if (path.Length == 0) return "";
        if (!path.StartsWith("gfx\\", StringComparison.OrdinalIgnoreCase))
        {
            string root = prefix.Replace('/', '\\').TrimEnd('\\');
            path = (root.Length == 0 ? "gfx\\items" : root) + "\\" + path;
            if (!path.StartsWith("gfx\\", StringComparison.OrdinalIgnoreCase)) path = "gfx\\items\\" + path;
        }
        return path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && path.Length <= 260 &&
            !path.Split('\\').Any(part => part.Length == 0 || part == "." || part == ".." || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) ? path : "";
    }

    public string UniqueSprite(string gfx)
    {
        string relative = GfxPath(gfx, "");
        if (relative.Length == 0) return null;
        string result;
        if (unknownSprites.TryGetValue(relative, out result)) return result;
        var matches = enabledRoots.Select(mod => Sprite(mod, relative)).Where(file => file != null).Take(2).ToArray();
        result = matches.Length == 1 ? matches[0] : null;
        if (unknownSprites.Count < 5000) unknownSprites.Add(relative, result);
        return result;
    }

    static string Sprite(string mod, string gfx)
    {
        if (gfx.Length == 0) return null;
        foreach (string resource in new[] { "resources-dlc3", "resources", "content", "" })
        {
            string path = mod;
            bool safe = true;
            foreach (string part in (resource.Length == 0 ? gfx : resource + "\\" + gfx).Split('\\'))
            {
                path = Path.Combine(path, part);
                if (!SafePath(path)) { safe = false; break; }
            }
            if (safe && File.Exists(path)) return path;
        }
        return null;
    }

    internal static bool SafePath(string path)
    {
        try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) == 0; }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    internal static string[] Directories(string path, int limit)
    {
        try { return SafePath(path) ? Directory.EnumerateDirectories(path).Take(limit).Where(SafePath).OrderBy(value => value, StringComparer.OrdinalIgnoreCase).ToArray() : new string[0]; }
        catch (IOException) { return new string[0]; }
        catch (UnauthorizedAccessException) { return new string[0]; }
    }
}
