using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

internal static class V41Checks
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
    public static void Run()
    {
        Check(GameInstallation.Classify("Repentance+ v1.9.7.10.J212", "plus") == IsaacEdition.Plus10 &&
            GameInstallation.Classify("1.9.7.13", "plus") == IsaacEdition.Plus13 &&
            GameInstallation.Classify("1.7.9b", "rep") == IsaacEdition.Repentance &&
            GameInstallation.Classify("1.9.7.13", "rep") == IsaacEdition.Unsupported &&
            GameInstallation.Classify("", "plus") == IsaacEdition.Unknown, "Patch version and DLC identity checks");
        Check(SaveState.Parse(SaveFixture(638)).AchievementCount == 637 && SaveState.Parse(SaveFixture(641)).AchievementCount == 640,
            "Legacy and Plus achievement datasets use their own array counts");
        var guide = GuideTelemetry.Read(BridgeFields.Parse("roomtype=14 clear=1 dmg=350 delay=600 luck=100 trinkets=7 prices=1:-10 pillslots=2053:28 dealdoor=15 red=6 gsoul=4 bones=0 rotten=0"));
        Check(guide.DealDoor == 15, "Deal-room doors use named fields");
        string old = RunAdvisorEngine.Advice(guide, null, id => "道具", IsaacEdition.Plus10);
        string updated = RunAdvisorEngine.Advice(guide, null, id => "道具", IsaacEdition.Plus13);
        Check(!old.Contains("50%") && !old.Contains("念珠") && !old.Contains("超级镇痛药") && updated.Contains("50%") && updated.Contains("念珠") && updated.Contains("超级镇痛药"), "Patch-specific advice stays scoped");
        var room = RoomSnapshot.ParseNamed(BridgeFields.Parse("run=1234-1 token=abcdabcd ids=341,182 revealedblind=1"), "abcdabcd", "1234-1");
        Check(room.RevealedBlind && room.Concealed().Ids.All(id => id == 0), "Blind packet can be safely concealed in the panel");
        var mods = new DynamicModCatalog();
        var entry = mods.Read(BridgeFields.Parse("id=733 kind=0 name=4d6f644974656d description=4e6f7465 quality=4 type=1 gfx=2e2e2f666f6f2e706e67"), Path.GetTempPath());
        Check(entry.Display == "ModItem" && entry.ModQuality == 4 && entry.ModSprite == null && mods.Find(733, 0) == entry, "Mod text decoding, quality and traversal rejection");
        Check(BuildLabEngine.Defaults.Length == 7 && BuildLabEngine.Estimate(guide).Contains("15.0"), "Preset count and base DPS formula");
        Check(ModifierHotkeyManager.Accept(Keys.Alt | Keys.K, new[] { (int)Keys.F8 }) &&
            !ModifierHotkeyManager.Accept(Keys.W, new int[0]) && !ModifierHotkeyManager.Accept(Keys.Control | Keys.K, new int[0]) &&
            !ModifierHotkeyManager.Accept(Keys.F8, new[] { (int)Keys.F8 }), "Modifier key bindings protect game keys and panel shortcuts");
        CheckModSources();
        Console.WriteLine("V4.1 version, save, telemetry, blind protection, Mod, build lab and hotkey checks passed");
    }
    static string ModHex(string text) { return BitConverter.ToString(Encoding.UTF8.GetBytes(text)).Replace("-", ""); }
    static void CheckModSources()
    {
        string root = Path.Combine(Path.GetTempPath(), "isaac-multi-mod-" + Guid.NewGuid().ToString("N"));
        try
        {
            string modsDir = Path.Combine(root, "mods");
            string first = Path.Combine(modsDir, "fiend");
            string other = Path.Combine(modsDir, "epiphany");
            string chinese = Path.Combine(modsDir, "language", "zh_cn");
            Directory.CreateDirectory(Path.Combine(first, "content"));
            Directory.CreateDirectory(Path.Combine(other, "content"));
            Directory.CreateDirectory(chinese);
            File.WriteAllText(Path.Combine(first, "metadata.xml"), "<metadata><name>Fiend Folio</name></metadata>");
            File.WriteAllText(Path.Combine(other, "metadata.xml"), "<metadata><name>Epiphany</name></metadata>");
            File.WriteAllText(Path.Combine(first, "content", "items.xml"), "<items gfxroot='gfx/items/fiend/'><passive name='Shared Name' gfx='shared.png'/><active name='First Item' gfx='a.png'/></items>");
            File.WriteAllText(Path.Combine(other, "content", "items.xml"), "<items gfxroot='gfx/items/epiphany/'><passive name='Shared Name' gfx='shared.png'/></items>");
            File.WriteAllText(Path.Combine(other, "content", "pocketitems.xml"), "<pocketitems gfxroot='gfx/items/'><trinket name='Second Trinket' gfx='second.png'/></pocketitems>");
            File.WriteAllText(Path.Combine(chinese, "eid.lua"), "-- EID:addCollectible(734, '错误描述', '错误汉化')\nlocal id = Isaac.GetItemIdByName('First Item')\nEID:addCollectible(id, '提升伤害', '第一件', 'zh_cn')");
            File.WriteAllText(Path.Combine(chinese, "trinkets.lua"), "local trinkets = { [\"Second Trinket\"] = {\"190\", \"第二件饰品\", \"加速\"} }");
            var catalog = new DynamicModCatalog();
            catalog.Begin(6);
            Func<int, int, string, string, Entry> read = (id, kind, name, gfx) => catalog.Read(BridgeFields.Parse("id=" + id + " kind=" + kind + " name=" + ModHex(name) + " gfx=" + ModHex(gfx) + " quality=4 type=1"), root);
            var shared = read(733, 0, "Shared Name", "gfx/items/epiphany/shared.png");
            var translated = read(734, 0, "First Item", "gfx/items/fiend/a.png");
            var trinket = read(190, 1, "Second Trinket", "gfx/items/second.png");
            Check(shared.Matches("主显节", "") && !shared.Matches("恶魔图鉴", "") && trinket.Matches("Epiphany", ""), "Mod ownership uses exact name and gfx, including pocket XML");
            Check(translated.Display == "第一件" && translated.Effect == "提升伤害" && translated.Matches("First Item", ""), "Local EID translation preserves original-name search");
            Check(trinket.Display == "第二件饰品" && trinket.Effect == "加速", "EID zh_cn data tables resolve item names without executing Lua");
            Check(read(735, 0, "Shared Name", "shared.png").ModSource == "来源待确认", "A colliding filename is never assigned an arbitrary owner");
            Check(read(736, 0, "Script Item", "script.png").ModSource == "其他 Mod", "Script-only items have a separate source");
            Check(!catalog.End(6), "A lost Mod report packet must not finish the snapshot");
            catalog.Begin(3);
            read(733, 0, "Shared Name", "gfx/items/epiphany/shared.png");
            read(734, 0, "First Item", "gfx/items/fiend/a.png");
            read(190, 1, "Second Trinket", "gfx/items/second.png");
            string cachePath = Path.Combine(root, DynamicModCatalog.CacheName);
            Check(catalog.End(3) && catalog.Save(cachePath) && catalog.Find(736, 0) == null, "Complete batch prunes stale entries and persists metadata");
            Check(DynamicModCatalog.Load(cachePath, "another root").Length == 0, "A different install cannot reuse the cache");
            var offline = new DynamicModCatalog();
            offline.ApplyIndex(root, ModFileIndex.Scan(root), DynamicModCatalog.Load(cachePath, root));
            Check(offline.Entries.Count() == 3 && offline.Find(734, 0).Display == "第一件" && !offline.CanGive(offline.Find(734, 0)), "Cache is browsable offline and gives only after a live match");
            File.WriteAllText(Path.Combine(other, "disable.it"), "");
            offline.ApplyIndex(root, ModFileIndex.Scan(root), DynamicModCatalog.Load(cachePath, root));
            Check(offline.Entries.Count() == 1 && offline.Find(733, 0) == null && offline.Find(190, 1) == null, "Disabled owners are dropped from an offline cache");
            File.WriteAllText(cachePath, "{not JSON");
            Check(DynamicModCatalog.Load(cachePath, root).Length == 0, "Corrupt cache is safely ignored");

        }
        finally
        {
            if (Directory.Exists(root))
                foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) File.Delete(file);
            if (Directory.Exists(root))
                foreach (string directory in Directory.GetDirectories(root, "*", SearchOption.AllDirectories).OrderByDescending(path => path.Length)) Directory.Delete(directory);
            if (Directory.Exists(root)) Directory.Delete(root);
        }
    }

    static byte[] SaveFixture(int achievements)
    {
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(Encoding.ASCII.GetBytes("ISAACNGSAVE09R  "));
            writer.Write(0);
            var counts = new[] { achievements, 523, 14, 733, 7, 104, 46, 27, 2, 80 };
            var widths = new[] { 1, 4, 4, 1, 1, 1, 1, 4, 4, 1 };
            for (int idx = 0; idx < counts.Length; idx++)
            {
                int size = counts[idx] * widths[idx];
                writer.Write(idx + 1); writer.Write(size); writer.Write(counts[idx]); writer.Write(new byte[size]);
            }
            writer.Write(11); writer.Write(8); writer.Write(1); writer.Write(new byte[8]);
            return stream.ToArray();
        }
    }
    public static void CheckScaledViews()
    {
        foreach (float scale in new[] { 1.25f, 1.5f })
        {
            using (var guideDialog = new QuickGuideDialog())
            {
                guideDialog.Scale(new SizeF(scale, scale));
                var tabs = guideDialog.Controls.OfType<TabControl>().Single();
                Check(tabs.TabPages.Count == 6 && tabs.TabPages.Cast<TabPage>().All(page => page.Controls[0] is RichTextBox), "Six scrollable tutorial chapters");
            }
            using (var renderer = new CompactContextRenderer())
            using (var font = new Font(renderer.Font.FontFamily, renderer.Font.Size * scale))
            {
                int width = (int)(300 * scale);
                renderer.Font = font;
                foreach (string input in new[] { "roomtype=13 sacrifice=5 red=6 gsoul=8 bones=0 rotten=0", "roomtype=21 dice=6" })
                {
                    var state = GuideTelemetry.Read(BridgeFields.Parse(input));
                    renderer.SetRoomMode(state);
                    renderer.Bind(RunAdvisorEngine.Advice(state, null, id => ""), "", "", null, null, false, null);
                    int height = renderer.HeightAt(width);
                    Check(height > 20 && height < 170, "Compact advice fits its 125%/150% measured height");
                    renderer.Size = new Size(width, height);
                    using (var bitmap = new Bitmap(width, height)) renderer.DrawToBitmap(bitmap, new Rectangle(0, 0, width, height));
                }
            }
        }
        Console.WriteLine("Six tutorial chapters and 125%/150% scaled compact render checks passed");
    }
}
