using System;
using System.IO;
using System.Linq;

internal static class TrackerTest
{
    static void Assert(bool observed, string message)
    {
        if (!observed) throw new InvalidOperationException(message);
    }

    static void CheckLibraryFilters(Catalog catalog, SaveState save)
    {
        var unlocked = LibraryProgress.For(catalog.ByAchievement[4], save, null, false);
        Assert(unlocked.Matches(LibraryFilter.Unlocked) && !unlocked.Matches(LibraryFilter.Locked), "Unlocked achievement filter");
        var locked = LibraryProgress.For(catalog.ByAchievement[20], save, null, false);
        Assert(locked.Matches(LibraryFilter.Locked) && !locked.Matches(LibraryFilter.Unlocked), "Locked achievement filter");
        var item = catalog.Items.First(x => save.Collected(x.Id) == false);
        var available = LibraryProgress.For(item, save, null, true);
        Assert(available.Matches(LibraryFilter.Unlocked) && available.Matches(LibraryFilter.NotCollected), "Default item can be unlocked but uncollected");
        var gated = LibraryProgress.For(item, save, catalog.ByAchievement[20], false);
        Assert(gated.Matches(LibraryFilter.Locked) && gated.Matches(LibraryFilter.NotCollected), "Achievement-gated item uses its linked achievement");
        var unknown = LibraryProgress.For(item, save, null, false);
        Assert(unknown.Matches(LibraryFilter.All) && unknown.Matches(LibraryFilter.UnknownUnlock) && !unknown.Matches(LibraryFilter.Unlocked) && !unknown.Matches(LibraryFilter.Locked), "Unmapped item remains unknown");
        var noSave = LibraryProgress.For(catalog.ByAchievement[4], null, null, false);
        Assert(noSave.Matches(LibraryFilter.All) && !noSave.Matches(LibraryFilter.Locked), "Missing save never implies locked");
        var registeredItem = catalog.Items.First(x => save.Collected(x.Id) == true);
        Assert(LibraryProgress.For(registeredItem, save, null, true).Matches(LibraryFilter.Collected), "Collected filter uses collection flags");
    }

    static void Main(string[] args)
    {
        var catalog = new Catalog();
        Assert(catalog.Achievements.Count == 641 && catalog.Items.Count > 700, "Catalog coverage");
        var tooth = catalog.ByAchievement[13];
        Assert(tooth.Display == "萌死戳的牙" && tooth.Rule.Contains("第一章"), "Chinese achievement name and condition");
        Assert(tooth.Matches("MONSTRO", tooth.Rule) && tooth.Matches("第一章", tooth.Rule), "Bilingual catalog search");
        Assert(catalog.Items.Single(x => x.Id == 1).Display == "悲伤洋葱", "Chinese base-game item name");
        Assert(catalog.Achievements.All(x => !String.IsNullOrEmpty(x.Chinese) && x.Rule.Any(c => c >= '\u3400' && c <= '\u9fff')), "Complete localized achievement coverage");
        Assert(catalog.Items.All(x => !String.IsNullOrEmpty(x.Chinese)), "Complete localized item name coverage");
        Assert(catalog.ByAchievement[58].Rule.Contains("两块钥匙碎片") && catalog.ByAchievement[386].Rule.Contains("5 次"), "Truncated source conditions were restored");
        var normalIsaac = RunState.Parse("0 0 5 0 1000 0 0 0 0 1");
        var hardIsaac = RunState.Parse("0 1 5 0 1000 0 0 0 0 1");
        Assert(normalIsaac.NextStep(catalog.ByAchievement[167]) == null && hardIsaac.NextStep(catalog.ByAchievement[167]) != null, "Localization preserves hard-mode filtering");
        var greedIsaac = RunState.Parse("0 2 5 0 1000 0 0 0 0 1");
        var greedierIsaac = RunState.Parse("0 3 5 0 1000 0 0 0 0 1");
        Assert(greedIsaac.NextStep(catalog.ByAchievement[296]) == null && greedierIsaac.NextStep(catalog.ByAchievement[296]) != null, "Localization preserves Greedier filtering");
        var run = RunState.Parse("7 1 5 0 1000 27 10 2 0 1");
        Assert(run.Character == "azazel" && run.Hard, "Character and difficulty");
        Assert(run.NextStep(catalog.ByAchievement[9]).Contains("03:20"), "Boss Rush timer");
        Assert(run.NextStep(catalog.ByAchievement[2]).Contains("27 / 55"), "Coin progress");
        Assert(run.NextStep(catalog.ByAchievement[80]).Contains("1 / 4"), "Soul heart progress");
        run.Seconds = 1200;
        Assert(run.NextStep(catalog.ByAchievement[9]) == null, "Boss Rush past deadline");
        run.Challenge = 5;
        Assert(run.NextStep(catalog.ByAchievement[2]) == null, "Challenge excludes regular goals");
        Assert(RunState.Parse("-1 5 0 0 0 0 0 0 0 0") == null, "Invalid player payload");
        if (args.Length != 0)
        {
            var save = SaveState.Read(args[0]);
            CheckLibraryFilters(catalog, save);
            Assert(save.Unlocked(4) == true, "Real save Mom achievement");
            Assert(catalog.Achievements.Count(x => save.Unlocked(x.Id) == true) == 86, "Real save achievement count");
            Assert(catalog.Items.Count(x => save.Collected(x.Id) == true) == 413, "Real save collection count");
        }
        try { SaveState.Parse(new byte[16]); throw new Exception("Short save should fail"); }
        catch (InvalidDataException) {}
        Console.WriteLine("Tracker checks passed");
    }
}
