using System;
using System.IO;
using System.Linq;
using System.Text;

internal static class V3Checks
{
    public static void Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), "isaac-v3-checks-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            CheckSnapshots(directory);
            CheckOverrides(directory);
        }
        finally
        {
            // Only files created by this test are removed. The test directory has no subdirectories.
            foreach (string path in Directory.GetFiles(directory)) File.Delete(path);
            Directory.Delete(directory);
        }
        CheckRunAdvice();
    }

    static byte[] SaveFixture(params int[] unlocked)
    {
        var flags = new byte[750];
        foreach (int id in unlocked) flags[id] = 1;
        using (var stream = new MemoryStream())
        using (var writer = new BinaryWriter(stream))
        {
            writer.Write(Encoding.ASCII.GetBytes("ISAACNGSAVE09R  "));
            writer.Write(0);
            for (int section = 1; section <= 4; section++)
            {
                writer.Write(section);
                writer.Write(0);
                writer.Write(section == 1 ? flags.Length : section == 2 ? 500 : 0);
                if (section == 1) writer.Write(flags);
                if (section == 2) writer.Write(new byte[500 * 4]);
            }
            return stream.ToArray();
        }
    }

    static void CheckSnapshots(string directory)
    {
        string save = Path.Combine(directory, "rep+persistentgamedata1.dat");
        string other = Path.Combine(directory, "rep+persistentgamedata2.dat");
        byte[] older = SaveFixture(1), current = SaveFixture(1, 2);
        File.WriteAllBytes(save, older);
        File.WriteAllBytes(other, current);
        var manager = new SaveBackupManager(directory);
        var snapshot = manager.Create(1, save, "before\n testing");
        Require(manager.List(1, save).Single().Note == "before testing", "Snapshot is listed with normalized note");
        File.WriteAllBytes(save, current);
        Reject<InvalidOperationException>(() => manager.Restore(snapshot, 1, save, () => true));
        Reject<InvalidDataException>(() => manager.Restore(snapshot, 2, other, () => false));
        Require(File.ReadAllBytes(save).SequenceEqual(current) && File.ReadAllBytes(other).SequenceEqual(current), "Rejected restores preserve both slots");
        manager.Restore(snapshot, 1, save, () => false);
        Require(File.ReadAllBytes(save).SequenceEqual(older), "Restore replaces the selected save with exact bytes");
        var rollback = manager.List(1, save).Single(entry => entry.Path != snapshot.Path);
        manager.Restore(rollback, 1, save, () => false);
        Require(File.ReadAllBytes(save).SequenceEqual(current), "Pre-restore backup can recover the newer progress");
        var corrupt = File.ReadAllBytes(snapshot.Path);
        corrupt[corrupt.Length - 1] ^= 1;
        File.WriteAllBytes(snapshot.Path, corrupt);
        Reject<InvalidDataException>(() => manager.Restore(snapshot, 1, save, () => false));
        Require(File.ReadAllBytes(save).SequenceEqual(current), "Hash failure cannot replace current progress");
    }

    static void CheckOverrides(string directory)
    {
        string aliases = Path.Combine(directory, "alias_override.tsv");
        string catalogFile = Path.Combine(directory, "catalog_override.tsv");
        File.WriteAllText(aliases, "114\t别名测试\tmd-test\n", Encoding.UTF8);
        File.WriteAllText(catalogFile, "I\t1\tThe Sad Onion\t测试洋葱\t0\t1\t测试效果\nL\t1\t-1\t测试道具池\n", Encoding.UTF8);
        var overrides = CatalogOverrides.Load(directory);
        var catalog = new Catalog(overrides);
        Require(CatalogOverrides.LoadAliases(directory)[114].Length == 2, "Override loads Chinese and Latin aliases");
        Require(catalog.Items.Single(entry => entry.Id == 1).Display == "测试洋葱" && overrides.Lookups[1].Pools == "测试道具池", "Catalog and lookup overrides replace entries");
        File.AppendAllText(aliases, "bad row\n", Encoding.UTF8);
        File.AppendAllText(catalogFile, "bad row\n", Encoding.UTF8);
        overrides = CatalogOverrides.Load(directory);
        Require(CatalogOverrides.LoadAliases(directory).Count == 0 && overrides.Lookups.Count == 0
            && new Catalog(overrides).Items.Single(entry => entry.Id == 1).Display != "测试洋葱", "Invalid files fall back as a whole");
    }

    static void CheckRunAdvice()
    {
        var intel = RoomIntel.Read(BridgeFields.Parse("pills=5:16,14:11,12:11,-1:16,3:1000 devil=1 treasure=0"));
        Require(intel.PillsKnown && intel.Pills.Length == 2 && intel.Pills.Any(x => x.Contains("射速↑")) && intel.Pills.Any(x => x.Contains("射程↓")), "Known pill effects render in Chinese and invalid colors are filtered");
        Require(intel.RoomState(true).Contains("常规天使房受限") && intel.RoomState(true).Contains("星象房目标"), "Room guidance respects visit and deal flags");
        Require(CraftingGuide.FixedResult(Enumerable.Repeat(12, 8).ToArray()) == 343 && CraftingGuide.FixedResult(1, 1) == -1, "Fixed crafting recipes require eight matched components");
        var catalog = new Catalog(new CatalogOverrides());
        Require(NextRunAdvisor.Recommend(catalog, null) == null, "No recommendation without a save");
        var save = SaveState.Parse(SaveFixture());
        var advice = NextRunAdvisor.Recommend(catalog, save);
        Require(advice != null && advice.Character == 0 && advice.Route.CanRecommend(save) && advice.Route.Missing.Length != 0,
            "Recommendation skips locked characters and gates");
    }

    static void Reject<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException("Expected " + typeof(T).Name);
    }

    static void Require(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }
}
