using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

internal sealed class Entry
{
    public int Id, Unlock, ItemType;
    public int ObjectKind { get; set; }
    public string Name, Chinese, Rule, OriginalRule, Reward, Type, Character, Target, Effect;
    public bool Item, IsCharacter;
    public bool IsMod { get; set; }
    public int ModQuality = -1;
    public string ModSprite { get; set; }
    public string ModFolder { get; set; }
    public string ModSource { get; set; }
    public int CollectionKey { get { return Id + (ObjectKind == 0 ? 0 : ObjectKind == 1 ? 10000 : 20000); } }
    public string Display { get { return String.IsNullOrEmpty(Chinese) ? Name : Chinese; } }

    public bool Matches(string text, string displayedRule)
    {
        return text.Length == 0 || (Display + " " + Name + " " + Id + " " + displayedRule + " " + OriginalRule + " " + ModSource + " " + ModFolder)
            .IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 || AliasSearch.For(this, text);
    }
}

internal sealed class Catalog
{
    static readonly Lazy<Catalog> Shared=new Lazy<Catalog>(()=>new Catalog());
    public static Catalog Installed {get{return Shared.Value;}}
    CharacterUnlocks characters;
    public CharacterUnlocks Characters {get{return characters??(characters=new CharacterUnlocks(this));}}
    AchievementMilestones milestones;
    public AchievementMilestones Milestones {get{return milestones??(milestones=new AchievementMilestones(this));}}
    public readonly List<Entry> Achievements = new List<Entry>();
    public readonly List<Entry> Items = new List<Entry>();
    public readonly Dictionary<int, Entry> ByAchievement = new Dictionary<int, Entry>();

    public Catalog() : this(CatalogOverrides.Installed) { }

    internal Catalog(CatalogOverrides overrides)
    {
        using (var reader = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("catalog.tsv"), Encoding.UTF8))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                var fields = line.Split('\t');
                var entry = new Entry { Id = Int32.Parse(fields[1]), Name = fields[2], Chinese = fields[3] };
                if (fields[0] == "A")
                {
                    entry.Rule = fields[4]; entry.Reward = fields[5]; entry.Type = fields[6];
                    entry.Character = fields[7]; entry.Target = fields[8]; entry.IsCharacter = fields[9] == "1";
                    entry.OriginalRule = fields[10];
                    Achievements.Add(entry); ByAchievement.Add(entry.Id, entry);
                }
                else
                {
                    entry.Item = true; entry.Unlock = Int32.Parse(fields[4]);
                    entry.ItemType = Int32.Parse(fields[5]); entry.Effect = fields[6]; Items.Add(entry);
                }
            }
        }
        overrides.Apply(this);
        for(int character=1;character<CompletionMarks.CharacterCount;character++)
        {var definition=Characters.Definition(character);if(definition!=null)definition.IsCharacter=true;}
    }
}

internal sealed class SaveState
{
    private byte[] achievements;
    private byte[] items;
    private byte[,] marks;
    private uint[] statistics=new uint[0];
    // Native EventCounter.NUM_EDEN_TOKENS, shared by both Eden variants.
    public int? EdenTokens {get{return statistics.Length>21&&statistics[21]<=Int32.MaxValue?(int?)statistics[21]:null;}}
    public int AchievementCount { get { return Math.Min(641, Math.Max(0, achievements.Length - 1)); } }
    public string EditionLabel { get { return achievements.Length >= 640 ? "忏悔+" : achievements.Length == 637 || achievements.Length == 638 ? "忏悔 1.7.9b" : "存档版本未知"; } }
    public int? Mark(int character, int mark) { return marks == null ? (int?)null : marks[character, mark]; }
    public bool? Unlocked(int id) { return id > 0 && id < achievements.Length ? (bool?)(achievements[id] != 0) : null; }
    // Index zero is reserved; gallery definitions already contain one-based IDs.
    public bool? Unlocked(Entry definition) { return definition==null?(bool?)null:Unlocked(definition.Id); }
    public bool? Collected(int id) { return id > 0 && id < items.Length ? (bool?)(items[id] != 0) : null; }

    public static SaveState Parse(byte[] bytes)
    {
        if (bytes.Length < 80 || Encoding.ASCII.GetString(bytes, 0, 16) != "ISAACNGSAVE09R  ")
            throw new InvalidDataException("无法识别该存档格式。");
        var widths = new[] { 1, 4, 4, 1, 1, 1, 1, 4, 4, 1 };
        int cursor = 20;
        var data = new SaveState();
        for (int section = 0; section < widths.Length; section++)
        {
            // Chunks 1–4 are required for progress. Some snapshots end after the collection chunk.
            if (section >= 4 && cursor == bytes.Length) break;
            if (cursor > bytes.Length - 12 || BitConverter.ToUInt32(bytes, cursor) != section + 1)
                throw new InvalidDataException("存档区块不完整。");
            uint declared = BitConverter.ToUInt32(bytes, cursor + 4);
            uint count = BitConverter.ToUInt32(bytes, cursor + 8);
            cursor += 12;
            if (count > 20000 || count * widths[section] > bytes.Length - cursor ||
                (declared != 0 && declared != count * widths[section] && !((section == 3 || section == 4 || section == 5 || section == 6 || section == 9) && declared == count * 4)))
                throw new InvalidDataException("存档长度与记录不一致。");
            if (section == 1)
            {
                data.marks = CompletionMarks.Read(bytes, cursor, (int)count);
                data.statistics=new uint[(int)count];
                for(int i=0;i<data.statistics.Length;i++)data.statistics[i]=BitConverter.ToUInt32(bytes,cursor+i*4);
            }
            if (section == 0 || section == 3)
            {
                var flags = new byte[(int)count];
                Buffer.BlockCopy(bytes, cursor, flags, 0, flags.Length);
                if (section == 0) data.achievements = flags; else data.items = flags;
            }
            cursor += (int)count * widths[section];
        }
        if (cursor < bytes.Length)
        {
            // Chunk 11 is a trailing structured directory. Its byte field is not the total payload size.
            if (cursor > bytes.Length - 12 || BitConverter.ToUInt32(bytes, cursor) != 11 ||
                BitConverter.ToUInt32(bytes, cursor + 4) > bytes.Length - cursor - 12)
                throw new InvalidDataException("存档尾部区块不完整。");
        }
        return data;
    }

    public bool SameProgress(SaveState other)
    {
        return other!=null&&EdenTokens==other.EdenTokens&&achievements.SequenceEqual(other.achievements)&&items.SequenceEqual(other.items)
            &&(marks==null?other.marks==null:other.marks!=null&&marks.Cast<byte>().SequenceEqual(other.marks.Cast<byte>()));
    }

    public static SaveState Read(string path)
    {
        using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        {
            if (file.Length > 8 * 1024 * 1024) throw new InvalidDataException("文件过大，无法作为游戏存档读取。");
            using (var reader = new BinaryReader(file)) return Parse(reader.ReadBytes((int)file.Length));
        }
    }
}

internal enum LibraryFilter { All, Unlocked, Locked, Collected, NotCollected, UnknownUnlock }

internal struct LibraryProgress
{
    readonly bool isItem;
    readonly bool? unlocked, collected;

    private LibraryProgress(bool isItem, bool? unlocked, bool? collected)
    {
        this.isItem = isItem;
        this.unlocked = unlocked;
        this.collected = collected;
    }

    public static LibraryProgress For(Entry row, SaveState save, Entry requirement, bool defaultUnlock)
    {
        if (!row.Item)
            return new LibraryProgress(false, save == null ? null : save.Unlocked(row.Id), null);
        if (row.IsMod) return new LibraryProgress(false, true, null);
        bool? unlocked = null;
        if (defaultUnlock) unlocked = true;
        else if (save != null && requirement != null) unlocked = save.Unlocked(requirement.Id);
        bool collectible = row.ObjectKind == 0;
        return new LibraryProgress(collectible, unlocked, !collectible || save == null ? null : save.Collected(row.Id));
    }

    public bool Matches(LibraryFilter filter)
    {
        switch (filter)
        {
            case LibraryFilter.All: return true;
            case LibraryFilter.Unlocked: return unlocked == true;
            case LibraryFilter.Locked: return unlocked == false;
            case LibraryFilter.Collected: return isItem && collected == true;
            case LibraryFilter.NotCollected: return isItem && collected == false;
            case LibraryFilter.UnknownUnlock: return !unlocked.HasValue;
            default: return false;
        }
    }

    public string Display
    {
        get
        {
            string unlockText = unlocked.HasValue ? (unlocked.Value ? "已解锁" : "未解锁") : (isItem ? "解锁状态未知" : "未读取");
            if (!isItem) return unlockText;
            string collectionText = collected.HasValue ? (collected.Value ? "已收集" : "未收集") : "收集状态未读取";
            return unlockText + " · " + collectionText;
        }
    }
}

internal sealed class RunState
{
    static readonly string[] Keys = { "isaac", "magdalene", "cain", "judas", "blue_baby", "eve", "samson", "azazel", "lazarus", "eden", "lost", "lazarus", "judas", "lilith", "keeper", "apollyon", "forgotten", "forgotten", "bethany", "jacob_esau", "jacob_esau" };
    static readonly string[] Names = { "以撒", "抹大拉", "该隐", "犹大", "???", "夏娃", "参孙", "阿撒泻勒", "拉撒路", "伊甸", "游魂", "拉撒路", "犹大", "莉莉丝", "店主", "亚玻伦", "遗骸", "遗骸", "伯大尼", "雅各和以扫", "雅各和以扫" };
    static readonly int[] Tainted = { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 13, 14, 15, 16, 18, 19, 8, 19, 16 };
    public int Player, Difficulty, Stage, StageType, Seconds, Coins, Containers, Soul, Challenge, Players;
    public int Curses=-1;
    public bool IsGreed { get { return Difficulty == 2 || Difficulty == 3; } }
    public bool Hard { get { return Difficulty == 1 || Difficulty == 3; } }
    private int BaseIndex { get { return Player < 21 ? Player : Tainted[Player - 21]; } }
    public string Character { get { return (Player < 21 ? "" : "tainted_") + Keys[BaseIndex]; } }
    public string Display { get { return (Player < 21 ? "" : "里") + Names[BaseIndex]; } }
    public string Mode { get { return new[] { "普通", "困难", "贪婪", "贪婪+" }[Difficulty]; } }

    public static RunState Parse(string text)
    {
        var parts = text.Split(' ');
        var v = new int[10];
        if (parts.Length != v.Length) return null;
        for (int i = 0; i < v.Length; i++) if (!Int32.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out v[i])) return null;
        if (v[0] > 40 || v[1] > 3 || v[2] > 99) return null;
        return new RunState { Player = v[0], Difficulty = v[1], Stage = v[2], StageType = v[3], Seconds = v[4], Coins = v[5], Containers = v[6], Soul = v[7], Challenge = v[8], Players = v[9] };
    }

    public static string NormalizeCharacter(string value)
    {
        value=(value??"").Trim().ToLowerInvariant().Replace("the_lost", "lost").Replace("the_forgotten", "forgotten").Replace("jacob_and_esau", "jacob_esau");
        return value=="tainted_jacob"?"tainted_jacob_esau":value;
    }

    public string NextStep(Entry entry)
    {
        if (Challenge != 0) return entry.Target == "challenge_" + Challenge ? "当前正在打这个挑战" : null;
        if ((entry.Id == 4 || entry.Id == 5 || entry.Id == 6 || entry.Id == 641) && !IsGreed) return Stage <= 6 ? "本局继续推进到妈腿" : null;
        if (entry.Id == 1 && !IsGreed) return (Containers / 2) + " / 7 个红心容器";
        if (entry.Id == 2 && !IsGreed) return Coins + " / 55 枚硬币";
        if (entry.Id == 80 && !IsGreed) return (Soul / 2.0).ToString("0.#") + " / 4 颗魂心";
        if (entry.Id == 390 && !IsGreed && Stage == 1 && Seconds <= 60) return "开局首领时限剩 " + (60 - Seconds) + " 秒，需要继续走铲子路线";
        if (entry.Character.Length != 0 && NormalizeCharacter(entry.Character) != Character) return null;
        if (entry.IsCharacter && entry.Character.Length != 0 && entry.Type == "conditional" && !IsGreed && Player < 21 && Stage <= 8)
            return "走回家路线，需要红钥匙或碎裂的钥匙";
        if (entry.Type != "boss_first_kill" && entry.Type != "character_completion") return null;
        if (entry.OriginalRule.IndexOf("hard mode", StringComparison.OrdinalIgnoreCase) >= 0 && !Hard) return null;
        if (entry.Target == "greed")
        {
            if (!IsGreed || (entry.OriginalRule.IndexOf("Greedier", StringComparison.OrdinalIgnoreCase) >= 0 && Difficulty != 3)) return null;
            return "当前角色与贪婪模式匹配";
        }
        if (IsGreed) return null;
        switch (entry.Target)
        {
            case "boss_rush": return Stage <= 6 && Seconds < 1200 ? "20 分钟门槛尚余 " + Clock(1200 - Seconds) + "，在妈腿房进入" : null;
            case "hush": return Stage <= 8 && Seconds < 1800 ? "30 分钟门槛尚余 " + Clock(1800 - Seconds) + "，在妈心房进入" : null;
            case "mother": return Stage <= 8 ? "需走下水道／矿洞／陵墓，取得刀柄和刀尖" : null;
            case "beast": return Stage <= 8 ? "需走回家路线，经奇怪的门进入返程" : null;
            case "moms_heart": return Stage <= 8 ? "走子宫路线，击败妈心或它还活着" : null;
            case "isaac": case "blue_baby": return Stage <= 8 || (Stage <= 11 && StageType == 0) ? "需走大教堂／宝箱路线" : null;
            case "satan": case "lamb": return Stage <= 8 || (Stage <= 11 && StageType != 0) ? "需走阴间／黑暗层路线" : null;
            case "mega_satan": return Stage <= 11 ? "宝箱层或黑暗层，需要钥匙碎片或开门手段" : null;
            case "delirium": return Stage <= 11 ? "需要进入虚空，击败死寂后有入口" : null;
            case "mom": return Stage <= 6 ? "本局继续推进到妈腿" : null;
            default: return null;
        }
    }

    public static string Clock(int seconds) { return String.Format("{0:00}:{1:00}", seconds / 60, seconds % 60); }
}
