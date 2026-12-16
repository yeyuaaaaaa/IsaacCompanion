using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

internal sealed class DynamicModCatalog
{
    public const string CacheName = "mod_catalog_cache.json";
    const int MaximumItems = 5000;

    internal sealed class RawItem
    {
        public int Id { get; set; }
        public int Kind { get; set; }
        public int Quality { get; set; }
        public int Type { get; set; }
        public string Name { get; set; }
        public string Description { get; set; }
        public string Gfx { get; set; }
        public string Folder { get; set; }
        public int Key { get { return Kind * 10000 + Id; } }
        public bool Valid { get { return Id < 10000 && (Kind == 0 && Id > 732 || Kind == 1 && Id > 189) && !String.IsNullOrWhiteSpace(Name) && Name.Length <= 256; } }
    }
    sealed class Cache
    {
        public string Root { get; set; }
        public RawItem[] Items { get; set; }
    }

    readonly Dictionary<int, Entry> entries = new Dictionary<int, Entry>();
    readonly Dictionary<int, RawItem> reported = new Dictionary<int, RawItem>();
    readonly HashSet<int> verified = new HashSet<int>();
    ModFileIndex index;
    string indexedRoot;
    bool receiving, complete;
    int expectedCount;

    public IEnumerable<Entry> Entries { get { return entries.Values; } }
    public IEnumerable<Entry> LiveEntries { get { return entries.Values.Where(entry => verified.Contains(entry.CollectionKey)); } }
    public Entry Find(int id, int kind) { Entry entry; return entries.TryGetValue(kind * 10000 + id, out entry) ? entry : null; }
    public Entry FindLive(int id, int kind) { return verified.Contains(kind * 10000 + id) ? Find(id, kind) : null; }
    public bool CanGive(Entry entry)
    {
        if (!entry.IsMod) return true;
        var live = FindLive(entry.Id, entry.ObjectKind);
        return live != null && String.Equals(live.Name, entry.Name, StringComparison.Ordinal) &&
            String.Equals(live.ModFolder, entry.ModFolder, StringComparison.OrdinalIgnoreCase);
    }

    public void ResetLive()
    {
        reported.Clear();
        verified.Clear();
        receiving = complete = false;
        expectedCount = 0;
    }

    public void Clear()
    {
        ResetLive();
        entries.Clear();
        index = null;
        indexedRoot = null;
    }

    public void Begin(int count)
    {
        ResetLive();
        receiving = count >= 0 && count <= 20000;
        expectedCount = count;
    }

    public bool End(int count)
    {
        complete = receiving && count == reported.Count && count <= expectedCount && count <= MaximumItems;
        receiving = false;
        if (!complete) return false;
        foreach (int key in entries.Keys.Where(key => !reported.ContainsKey(key)).ToArray()) entries.Remove(key);
        return true;
    }

    public Entry Read(IDictionary<string, string> fields, string root, bool scan = true)
    {
        var raw = new RawItem {
            Id = BridgeFields.Number(fields, "id", 0), Kind = BridgeFields.Number(fields, "kind", -1),
            Quality = BridgeFields.Number(fields, "quality", -1), Type = BridgeFields.Number(fields, "type", 0),
            Name = Decode(BridgeFields.Get(fields, "name"), 256), Description = Decode(BridgeFields.Get(fields, "description"), 512),
            Gfx = Decode(BridgeFields.Get(fields, "gfx"), 256)
        };
        if (!raw.Valid || reported.Count >= MaximumItems || reported.ContainsKey(raw.Key)) return null;
        if (index == null)
        {
            index = scan ? ModFileIndex.Scan(root) : new ModFileIndex();
            indexedRoot = root;
        }
        reported.Add(raw.Key, raw);
        verified.Add(raw.Key);
        Entry entry = Build(raw);
        raw.Folder = entry.ModFolder;
        return entries[raw.Key] = entry;
    }

    public void ApplyIndex(string root, ModFileIndex files, RawItem[] cached)
    {
        index = files;
        indexedRoot = root;
        entries.Clear();
        if (!complete)
            foreach (var raw in cached)
            {
                if (!raw.Valid || reported.ContainsKey(raw.Key)) continue;
                if (!String.IsNullOrEmpty(raw.Folder) && !files.ContainsFolder(raw.Folder)) continue;
                var entry = Build(raw);
                if (String.IsNullOrEmpty(raw.Folder) || String.Equals(entry.ModFolder, raw.Folder, StringComparison.OrdinalIgnoreCase)) entries[raw.Key] = entry;
            }
        foreach (var raw in reported.Values)
        {
            if (!String.IsNullOrEmpty(raw.Folder) && !files.ContainsFolder(raw.Folder)) continue;
            var entry = Build(raw);
            raw.Folder = entry.ModFolder ?? raw.Folder;
            entries[raw.Key] = entry;
        }
    }

    Entry Build(RawItem raw)
    {
        var match = index.Resolve(raw.Kind, raw.Name, raw.Gfx);
        var owner = match.Owner;
        string original = owner != null && ModFileIndex.Chinese(raw.Name) && !ModFileIndex.Chinese(owner.Name) ? owner.Name : raw.Name;
        var text = index.Translation(raw.Kind, raw.Id, original, match);
        return new Entry { Id = raw.Id, Item = true, ObjectKind = raw.Kind, IsMod = true, Name = original,
            Chinese = text != null && text.Name != null ? text.Name : ModFileIndex.Chinese(raw.Name) ? raw.Name : null,
            Effect = text != null && text.Effect != null ? text.Effect : raw.Description ?? "", ItemType = raw.Type,
            ModQuality = raw.Kind == 0 && raw.Quality >= 0 && raw.Quality <= 4 ? raw.Quality : -1,
            ModSprite = owner == null ? match.Ambiguous ? null : index.UniqueSprite(raw.Gfx) : owner.Sprite, ModFolder = owner == null ? null : owner.Folder,
            ModSource = owner == null ? match.Ambiguous ? "来源待确认" : "其他 Mod" : ModFileIndex.Label(owner.ModName) };
    }

    static string Decode(string hex, int max)
    {
        if (hex.Length == 0 || hex.Length % 2 != 0 || hex.Length > max * 2) return "";
        try
        {
            var bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            string text = new UTF8Encoding(false, true).GetString(bytes);
            return new String(text.Where(c => !Char.IsControl(c)).ToArray()).Trim();
        }
        catch (FormatException) { return ""; }
        catch (DecoderFallbackException) { return ""; }
    }

    static JavaScriptSerializer Serializer()
    { return new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024, RecursionLimit = 12 }; }

    public static RawItem[] Load(string path, string root)
    {
        try
        {
            if (!File.Exists(path) || !ModFileIndex.SafePath(path) || new FileInfo(path).Length > 16 * 1024 * 1024) return new RawItem[0];
            var cache = Serializer().Deserialize<Cache>(File.ReadAllText(path));
            if (cache != null && String.Equals(cache.Root, root, StringComparison.OrdinalIgnoreCase) && cache.Items != null)
                return cache.Items.Where(item => item != null).Take(MaximumItems).ToArray();
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (ArgumentException) { }
        catch (InvalidOperationException) { }
        catch (OverflowException) { }
        return new RawItem[0];
    }

    public bool Save(string path)
    {
        if (!complete || String.IsNullOrEmpty(indexedRoot)) return false;
        var items = reported.Values.OrderBy(item => item.Key).ToArray();
        foreach (var item in items)
        {
            Entry entry;
            if (entries.TryGetValue(item.Key, out entry)) item.Folder = entry.ModFolder ?? item.Folder;
        }
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            string data = Serializer().Serialize(new Cache { Root = indexedRoot, Items = items });
            if (File.Exists(path) && ModFileIndex.SafePath(path))
            {
                if (new FileInfo(path).Length < 16 * 1024 * 1024 && File.ReadAllText(path) == data) return true;
                File.WriteAllText(temp, data, new UTF8Encoding(false));
                File.Replace(temp, path, null);
            }
            else
            {
                File.WriteAllText(temp, data, new UTF8Encoding(false));
                File.Move(temp, path);
            }
            return true;
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        catch (InvalidOperationException) { return false; }
        finally
        {
            try { File.Delete(temp); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    public static void DrawBadge(Graphics graphics, Entry entry, Rectangle bounds)
    {
        var color = SpriteAssetManager.QualityColor(entry.ModQuality);
        using (var fill = new SolidBrush(DungeonTheme.TableBase)) graphics.FillRectangle(fill, bounds);
        using (var edge = new Pen(color)) graphics.DrawRectangle(edge, bounds.X, bounds.Y, Math.Max(0, bounds.Width - 1), Math.Max(0, bounds.Height - 1));
        using (var font = new Font(FontFamily.GenericMonospace, Math.Max(5, Math.Min(10, bounds.Width / 5f)), FontStyle.Bold, GraphicsUnit.Pixel))
            System.Windows.Forms.TextRenderer.DrawText(graphics, entry.ModQuality < 0 ? "MOD" : "MOD\nQ" + entry.ModQuality, font, bounds, color,
                System.Windows.Forms.TextFormatFlags.HorizontalCenter | System.Windows.Forms.TextFormatFlags.VerticalCenter | System.Windows.Forms.TextFormatFlags.NoPadding);
    }
}

internal sealed partial class PanelWindow
{
    readonly DynamicModCatalog modCatalog = new DynamicModCatalog();
    Task<Tuple<ModFileIndex, DynamicModCatalog.RawItem[]>> modScan;
    string modRoot;
    bool modCatalogChanged, modArtChanged, modSavePending, modRescanPending;

    void ScanModSources(string directory, bool force)
    {
        if (String.IsNullOrEmpty(directory)) return;
        bool sameRoot = String.Equals(directory, modRoot, StringComparison.OrdinalIgnoreCase);
        if (sameRoot && !force) return;
        if (sameRoot && modScan != null) { modRescanPending = true; return; }
        modRescanPending = false;
        if (!String.Equals(directory, modRoot, StringComparison.OrdinalIgnoreCase))
        {
            modCatalog.Clear();
            modSavePending = false;
            modCatalogChanged = modArtChanged = true;
        }
        modRoot = directory;
        string cache = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, DynamicModCatalog.CacheName);
        modScan = Task.Run(() => Tuple.Create(ModFileIndex.Scan(directory), DynamicModCatalog.Load(cache, directory)));
    }

    void ReadModEntry(IDictionary<string, string> fields)
    {
        var entry = modCatalog.Read(fields, modRoot ?? root, modScan == null);
        modCatalogChanged |= entry != null;
    }

    void FinishModReport(int count)
    {
        if (!modCatalog.End(count)) return;
        modCatalogChanged = modArtChanged = modSavePending = true;
    }

    void RefreshModCatalog()
    {
        if (modScan != null && modScan.IsCompleted)
        {
            if (modScan.Status == TaskStatus.RanToCompletion)
            {
                var data = modScan.Result;
                modCatalog.ApplyIndex(modRoot, data.Item1, data.Item2);
                modCatalogChanged = modArtChanged = true;
            }
            else if (modScan.Exception != null) System.Diagnostics.Debug.WriteLine(modScan.Exception);
            modScan = null;
            if (modRescanPending) ScanModSources(modRoot, true);
        }
        if (modSavePending && modScan == null)
        {
            modCatalog.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, DynamicModCatalog.CacheName));
            modSavePending = false;
        }
        if (!modCatalogChanged) return;
        modCatalogChanged = false;
        foreach (var entry in modCatalog.Entries) grantEffectsById[entry.CollectionKey] = GrantEffectFilter.Classify(entry.Effect);
        if (modArtChanged)
        {
            modArtChanged = false;
            ReloadSprites(true);
        }
        RefreshModSourceFilters();
        libraryDirty = grantCatalogDirty = true;
    }
}
