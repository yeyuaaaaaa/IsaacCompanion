using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

internal static class CompletionMarks
{
    // The stats section stores interleaved 32-bit counters using these three layouts.
    static readonly int[] Early = { 27, 41, 55, 69, 83, 97, 116, 130, 144, 173, 423, 457 };
    static readonly int[] Forgotten = { 203, 204, 205, 206, 207, 208, 209, 210, 211, 213, 437, 471 };
    static readonly int[] Late = { 199, 218, 237, 256, 275, 294, 313, 332, 351, 389, 423, 457 };
    public static readonly string[] Names = { "妈心", "大教堂(以撒)", "撒但", "车轮战", "???", "羔羊", "超级撒但", "贪婪", "死寂", "百变怪", "母亲", "祸兽" };
    public static readonly string[] Targets = { "moms_heart", "isaac", "satan", "boss_rush", "blue_baby", "lamb", "mega_satan", "greed", "hush", "delirium", "mother", "beast" };
    public static readonly string[] Characters = { "以撒", "抹大拉", "该隐", "犹大", "???", "夏娃", "参孙", "阿撒泻勒", "拉撒路", "伊甸", "游魂", "莉莉丝", "店主", "亚玻伦", "遗骸", "伯大尼", "雅各和以扫" };
    static readonly string[] CharacterKeys = { "isaac", "magdalene", "cain", "judas", "blue_baby", "eve", "samson", "azazel", "lazarus", "eden", "lost", "lilith", "keeper", "apollyon", "forgotten", "bethany", "jacob_esau" };
    public static readonly string[] Routes = {
        "推进到子宫，击败妈心或它还活着。", "走大教堂路线，击败以撒。", "走阴间路线，击败撒但。",
        "在妈腿房留意车轮战入口和时间门槛。", "走大教堂到宝箱层，击败 ???。", "走阴间到黑暗层，击败羔羊。",
        "在宝箱层或黑暗层打开金门。", "选择贪婪或贪婪+模式，击败终点首领。", "在妈心房留意通往蓝子宫的入口和时间门槛。",
        "经入口进入虚空，击败百变怪。", "走下水道、矿洞、陵墓路线，取得刀柄和刀尖。", "走回家路线，经奇怪的门开始返程。"
    };
    public const int CharacterCount = 34;
    public const int MarkCount = 12;

    public static string CharacterName(int index) { return (index >= 17 ? "里" : "") + Characters[index % 17]; }
    public static string CharacterKey(int index) { return (index >= 17 ? "tainted_" : "") + CharacterKeys[index % 17]; }
    public static string Difficulty(int? value) { return value == 2 ? "困难" : value == 1 ? "普通" : value == 0 ? "未完成" : "未知"; }

    public static byte[,] Read(byte[] bytes, int offset, int count)
    {
        var marks = new byte[CharacterCount, MarkCount];
        for (int character = 0; character < CharacterCount; character++)
        for (int mark = 0; mark < MarkCount; mark++)
        {
            int counter = character < 14 ? Early[mark] + character : character == 14 ? Forgotten[mark] : Late[mark] + character;
            if (counter >= count) return null;
            uint value = BitConverter.ToUInt32(bytes, offset + counter * 4);
            if (value > 15) return null;
            marks[character, mark] = (byte)Math.Min(2, Math.Max(value & 3, value >> 2));
        }
        return marks;
    }
}

internal sealed partial class RoomSnapshot
{
    public readonly string RunKey;
    public readonly int[] Ids, Owned;
    public readonly int RoomIndex, Stage, StageType, Bombs, Keys, Phase, RoomType;
    public readonly uint FloorSeed, RoomSeed;
    public bool HasLocation { get { return RoomIndex >= 0; } }
    public readonly bool Extended, RevealedBlind;
    public string FloorKey { get { return RunKey + ":" + Stage + ":" + StageType + ":" + Phase + ":" + FloorSeed; } }
    public string RoomKey { get { return FloorKey + ":" + RoomIndex + ":" + RoomSeed; } }

    RoomSnapshot(string runKey, int[] ids, int index = -1, uint floor = 0, uint room = 0,
        int stage = 0, int stageType = 0, int bombs = 0, int keys = 0, int[] owned = null, int phase = 0, int roomType = 0, bool extended = false, bool revealedBlind = false)
    {
        RunKey = runKey; Ids = ids; RoomIndex = index; FloorSeed = floor; RoomSeed = room;
        Stage = stage; StageType = stageType; Bombs = bombs; Keys = keys; Owned = owned; Phase = phase; RoomType = roomType; Extended = extended; RevealedBlind = revealedBlind;
    }

    public RoomSnapshot Concealed()
    {
        return new RoomSnapshot(RunKey, new int[Ids.Length], RoomIndex, FloorSeed, RoomSeed, Stage, StageType, Bombs, Keys, Owned, Phase, RoomType, Extended);
    }
    public bool SameContent(RoomSnapshot other)
    {
        return RevealedBlind == other.RevealedBlind && Extended == other.Extended && RoomKey == other.RoomKey && RoomType == other.RoomType && Bombs == other.Bombs && Keys == other.Keys && Ids.SequenceEqual(other.Ids)
            && (Owned == null ? other.Owned == null : other.Owned != null && Owned.SequenceEqual(other.Owned));
    }

    public static RoomSnapshot Parse(string payload, string nonce, string runKey)
    {
        if (nonce.Length != 8 || payload.Length > 4096) return null;
        var parts = payload.Split(' ');
        if ((parts.Length != 3 && parts.Length != 13) || parts[0] != nonce || (runKey.Length > 0 && parts[1] != runKey)) return null;
        if (!System.Text.RegularExpressions.Regex.IsMatch(parts[1], @"^[0-9]{1,10}-[0-9]{1,10}$")) return null;
        if (parts.Length == 3)
        {
            var legacy = ParseItems(parts[2], 128, 1000000, true);
            return legacy == null ? null : new RoomSnapshot(parts[1], legacy);
        }
        uint floor, room;
        int index, stage, stageType, bombs, keys, phase, roomType;
        if (!UInt32.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out floor)
            || !Int32.TryParse(parts[3], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out index) || index < -1 || index > 2048
            || !UInt32.TryParse(parts[4], NumberStyles.None, CultureInfo.InvariantCulture, out room)
            || !ParseBounded(parts[5], 99, out stage) || !ParseBounded(parts[6], 32, out stageType)
            || !ParseBounded(parts[7], 9999, out bombs) || !ParseBounded(parts[8], 9999, out keys)
            || !ParseBounded(parts[9], 2, out phase) || !ParseBounded(parts[10], 128, out roomType)) return null;
        var ids = ParseItems(parts[11], 128, 1000000, true);
        var owned = parts[12] == "?" ? null : ParseItems(parts[12], 732, 732, false);
        if (ids == null || (owned == null && parts[12] != "?")) return null;
        return new RoomSnapshot(parts[1], ids, index, floor, room, stage, stageType, bombs, keys, owned, phase, roomType, true);
    }

    static bool ParseBounded(string text, int limit, out int value)
    {
        return Int32.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value <= limit;
    }

    static int[] ParseItems(string text, int count, int maximum, bool allowHidden)
    {
        if (text == "-") return new int[0];
        var values = text.Split(',');
        if (values.Length > count) return null;
        var ids = new int[values.Length];
        for (int i = 0; i < ids.Length; i++)
            if (!ParseBounded(values[i], maximum, out ids[i]) || (!allowHidden && ids[i] == 0)) return null;
        Array.Sort(ids);
        return ids;
    }
}

internal sealed class ProgressChange
{
    public readonly string Kind, Name, Details;
    ProgressChange(string kind, string name, string details) { Kind = kind; Name = name; Details = details; }

    public static List<ProgressChange> Compare(Catalog catalog, SaveState before, SaveState after)
    {
        var changes = new List<ProgressChange>();
        foreach (var achievement in catalog.Achievements)
            if (before.Unlocked(achievement.Id) == false && after.Unlocked(achievement.Id) == true)
                changes.Add(new ProgressChange("成就", achievement.Display, achievement.Rule));
        foreach (var item in catalog.Items)
            if (before.Collected(item.Id) == false && after.Collected(item.Id) == true)
                changes.Add(new ProgressChange("道具", item.Display, "图鉴新增登记"));
        for (int character = 0; character < CompletionMarks.CharacterCount; character++)
        for (int mark = 0; mark < CompletionMarks.MarkCount; mark++)
        {
            var previous = before.Mark(character, mark);
            var current = after.Mark(character, mark);
            if (previous.HasValue && current.HasValue && current.Value > previous.Value)
                changes.Add(new ProgressChange("通关标记", CompletionMarks.CharacterName(character) + " · " + CompletionMarks.Names[mark], CompletionMarks.Difficulty(current)));
        }
        return changes;
    }
}

internal sealed class ItemList
{
    public readonly string Name;
    public readonly HashSet<int> Ids = new HashSet<int>();
    public ItemList(string name) { Name = name; }
    public override string ToString() { return Name; }
}

internal sealed class ItemLists
{
    public readonly List<ItemList> Lists = new List<ItemList> { new ItemList("我的收藏") };
    public const int Limit = 32;

    public ItemList Find(string name) { return Lists.Find(x => String.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)); }
    public static bool ValidName(string name) { return name.Length > 0 && name.Length <= 24 && !name.Any(Char.IsControl); }

    public void Read(string path)
    {
        if (!File.Exists(path)) return;
        if (new FileInfo(path).Length > 180000) throw new InvalidDataException("收藏文件过大。");
        LoadLines(File.ReadLines(path));
    }

    public void LoadLines(IEnumerable<string> lines)
    {
        foreach (string line in lines.Take(Limit))
        {
            var fields = line.Split('\t');
            if (fields.Length != 2 || !ValidName(fields[0])) continue;
            var list = Find(fields[0]);
            if (list == null) { list = new ItemList(fields[0]); Lists.Add(list); }
            foreach (string token in fields[1].Split(','))
            {
                int id;
                if (Int32.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0 && (id <= 732 || (id >= 10001 && id <= 10199) || (id >= 20001 && id <= 20199))) list.Ids.Add(id);
            }
        }
    }

    public string Serialize()
    {
        return String.Join("\n", Lists.Select(list => list.Name + "\t" + String.Join(",", list.Ids.OrderBy(id => id))));
    }
}
