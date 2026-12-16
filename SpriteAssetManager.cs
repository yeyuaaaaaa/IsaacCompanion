using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;

internal sealed class SpriteAssetManager : IDisposable
{
    const int CacheLimit = 384;
    static readonly string[] Categories = { "collectibles", "trinkets", "cards" };
    static readonly Regex NumericName = new Regex(@"^(?:(?:collectibles?|trinkets?|cards?|pocketitems?)_)?(\d+)(?:[_.-]|$)", RegexOptions.IgnoreCase);
    static readonly Dictionary<int, int> PackagedQualities = V2Catalog.Rows("item_quality.tsv").Where(row => row.Length == 2 && !row[0].StartsWith("#", StringComparison.Ordinal))
        .ToDictionary(row => V2Catalog.Number(row[0]), row => V2Catalog.Number(row[1]));
    static readonly Color[] QualityColors = { Color.FromArgb(181, 166, 150), Color.FromArgb(130, 199, 127), Color.FromArgb(104, 171, 241), Color.FromArgb(192, 131, 243), DungeonTheme.Important };
    readonly Dictionary<int, string> paths = new Dictionary<int, string>();
    readonly Dictionary<int, int> localQualities = new Dictionary<int, int>();
    readonly Dictionary<int, Bitmap> images = new Dictionary<int, Bitmap>();
    readonly HashSet<int> invalid = new HashSet<int>();
    readonly Queue<int> cacheOrder = new Queue<int>();
    readonly string baseDirectory;
    string configured, game;

    public SpriteAssetManager(string baseDirectory) { this.baseDirectory = baseDirectory; }

    public void Configure(string overrideDirectory, string gameDirectory, bool reload = false)
    {
        if (!reload && configured == overrideDirectory && game == gameDirectory) return;
        configured = overrideDirectory;
        game = gameDirectory;
        DisposeImages();
        paths.Clear();
        invalid.Clear();
        localQualities.Clear();
        if (!String.IsNullOrEmpty(game))
        {
            string resources = Path.Combine(game, "resources");
            IndexRoot(Path.Combine(resources, "gfx", "items"));
            IndexDirectory(Path.Combine(resources, "gfx", "ui", "cards"), 2);
            ReadQualities(Path.Combine(resources, "items.xml"));
        }
        if (!String.IsNullOrWhiteSpace(overrideDirectory))
        {
            IndexRoot(overrideDirectory);
            if (String.Equals(Path.GetFileName(overrideDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)), "collectibles", StringComparison.OrdinalIgnoreCase))
                IndexDirectory(overrideDirectory, 0);
            ReadQualities(Path.Combine(overrideDirectory, "items.xml"));
        }
        IndexRoot(Path.Combine(baseDirectory, "Assets", "sprites"));
    }

    void IndexRoot(string directory)
    {
        for (int type = 0; type < Categories.Length; type++)
            IndexDirectory(Path.Combine(directory, Categories[type]), type);
    }

    void IndexDirectory(string directory, int kind)
    {
        try
        {
            if (!Directory.Exists(directory)) return;
            // Index suffixed game files first so a simple ID.png takes precedence.
            foreach (string file in Directory.GetFiles(directory, "*.png").OrderByDescending(file => Path.GetFileNameWithoutExtension(file).Length))
            {
                var match = NumericName.Match(Path.GetFileNameWithoutExtension(file));
                int id;
                if (match.Success && Int32.TryParse(match.Groups[1].Value, out id) && id > 0 && id < 10000)
                    paths[kind * 10000 + id] = file;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (ArgumentException) { }
    }

    void ReadQualities(string xml)
    {
        try
        {
            if (!File.Exists(xml)) return;
            using (var reader = XmlReader.Create(xml, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 4000000 }))
                while (reader.Read())
                {
                    int id, quality;
                    if (reader.NodeType == XmlNodeType.Element && Int32.TryParse(reader.GetAttribute("id"), out id)
                        && Int32.TryParse(reader.GetAttribute("quality"), out quality) && quality >= 0 && quality <= 4)
                        localQualities[id] = quality;
                }
        }
        catch (XmlException) { }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (ArgumentException) { }
    }

    public int Quality(Entry entry)
    {
        if (entry.IsMod) return entry.ModQuality;
        int quality;
        return entry.ObjectKind == 0 && (localQualities.TryGetValue(entry.Id, out quality) || PackagedQualities.TryGetValue(entry.Id, out quality)) ? quality : -1;
    }

    public static Color QualityColor(int quality) { return quality < 0 || quality > 4 ? DungeonTheme.Muted : QualityColors[quality]; }

    internal Bitmap Load(Entry entry)
    {
        int key = (entry.ObjectKind >= 2 ? 2 : entry.ObjectKind) * 10000 + entry.Id;
        Bitmap image;
        if (images.TryGetValue(key, out image)) return image;
        string path;
        if (invalid.Contains(key)) return null;
        if (entry.IsMod) path = entry.ModSprite;
        else if (!paths.TryGetValue(key, out path)) return null;
        if (String.IsNullOrEmpty(path)) return null;
        try
        {
            using (var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                if (stream.Length > 4 * 1024 * 1024 || !ValidPngHeader(stream)) { invalid.Add(key); return null; }
                using (var source = Image.FromStream(stream, false, true)) image = new Bitmap(source);
            }
            if (images.Count == CacheLimit)
            {
                int oldest = cacheOrder.Dequeue();
                images[oldest].Dispose();
                images.Remove(oldest);
            }
            images.Add(key, image);
            cacheOrder.Enqueue(key);
            return image;
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (ArgumentException) { }
        catch (System.Runtime.InteropServices.ExternalException) { }
        catch (OutOfMemoryException) { }
        invalid.Add(key);
        return null;
    }

    static bool ValidPngHeader(Stream stream)
    {
        byte[] header = new byte[24];
        if (stream.Read(header, 0, header.Length) != header.Length || header[0] != 137 || header[1] != 80 || header[2] != 78 || header[3] != 71
            || header[12] != 73 || header[13] != 72 || header[14] != 68 || header[15] != 82) return false;
        int width = BigEndian(header, 16), height = BigEndian(header, 20);
        stream.Position = 0;
        return width > 0 && height > 0 && width <= 512 && height <= 512;
    }

    static int BigEndian(byte[] value, int offset)
    {
        return (value[offset] << 24) | (value[offset + 1] << 16) | (value[offset + 2] << 8) | value[offset + 3];
    }

    public void Draw(Graphics graphics, Entry entry, int itemType, Rectangle bounds)
    {
        Bitmap image = Load(entry);
        if (image != null) PixelIconPainter.DrawImage(graphics, image, bounds);
        else if (entry.IsMod) DynamicModCatalog.DrawBadge(graphics, entry, bounds);
        else PixelIconPainter.Draw(graphics, FallbackSymbol(entry, itemType), bounds);
    }

    public static PixelSymbol FallbackSymbol(Entry entry, int itemType)
    {
        if (entry.ObjectKind == 1) return PixelSymbol.Trinket;
        if (entry.ObjectKind == 3) return PixelSymbol.Soul;
        if (entry.ObjectKind == 2) return entry.Id >= 32 && entry.Id <= 41 || entry.Id == 55 || entry.Id == 56
            || (entry.Name ?? "").StartsWith("Rune", StringComparison.OrdinalIgnoreCase) ? PixelSymbol.Rune : PixelSymbol.Card;
        return itemType == 3 ? PixelSymbol.Active : itemType == 4 ? PixelSymbol.Familiar : PixelSymbol.Passive;
    }

    void DisposeImages()
    {
        foreach (Bitmap image in images.Values) image.Dispose();
        images.Clear();
        cacheOrder.Clear();
    }

    public void Dispose() { DisposeImages(); }
}
