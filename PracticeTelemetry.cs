using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

internal sealed class PracticeTelemetry
{
    public readonly Dictionary<string, int> Forms = new Dictionary<string, int>();
    public int[] SpecialRooms = new int[0], SafeDrop = new int[0], Rare = new int[0], Summary = new int[0];
    public bool? DevilLocked, RedExposed, NeedTrinket;
    public int Jam = -1, Challenge;
    public string SeedCode = "", Lethal = "", ChallengeName = "", ChallengeBoss = "", ChallengeRules = "";
    public bool ExactForms, HasCurrent;
    public int RoomType = -1, Sacrifice = -1, Dice = -1;
    public readonly HashSet<string> ActiveForms = new HashSet<string>();
    public readonly Dictionary<string,int> OwnedForms = new Dictionary<string,int>();
    public readonly Dictionary<string,int[]> FormItems = new Dictionary<string,int[]>();
    public static readonly string[] FormKeys = { "guppy", "seraphim", "spun", "bookworm", "conjoined", "leviathan", "poop", "bob", "funguy", "mother" };
    public static readonly string[] FormNames = { "猫咪", "天使", "针套", "书虫", "连体", "海王", "大便", "鲍勃", "蘑菇", "妈妈" };
    // Keep effects in the same order as the existing bridge form keys and Chinese names.
    public static readonly string[] FormEffects = {
        "获得飞行；泪弹命中有几率生成蓝苍蝇，辅助输出",
        "获得飞行和 3 颗魂心",
        "伤害 +2、移速 +0.15，提高输出与走位能力",
        "25% 几率额外发射一颗泪弹，可与其他多重射击搭配",
        "正前方外增加两枚斜向泪弹；伤害 -0.3、射速 -0.3",
        "获得飞行和 2 颗黑心",
        "摧毁大便可回复半颗红心；敌方大便变为友方伙伴",
        "行走留下绿色毒液，对接触的敌人持续造成伤害",
        "增加一个红心容器并回复一颗红心，角色体型变大",
        "获得身后近战菜刀，接触敌人时造成伤害"
    };
    internal static string CleanFormText(string value)
    {
        string text=System.Text.RegularExpressions.Regex.Replace(value??"",@"\s+"," ").Trim();
        return text.TrimEnd('。','.','；',';','、',' ','：',':');
    }
    public string FormToolTip(string key,Func<int,string> itemName)
    {
        int index=Array.IndexOf(FormKeys,key);if(index<0)return "";
        bool active=ActiveForms.Contains(key);int count,owned;Forms.TryGetValue(key,out count);
        string status=active?"已激活（3/3）":"当前 "+count+"/3"+(ExactForms?"":"（历史观测下限）");
        var lines=new List<string>{FormNames[index]+" · "+status,"触发：本局集齐 3 件对应套装道具（不同种类）","效果："+CleanFormText(FormEffects[index])};
        string basis=active?"游戏已确认激活":ExactForms?"游戏原生进度":"历史记录是曾持有下限，不含仅见过的道具";
        if(OwnedForms.TryGetValue(key,out owned))basis+=" · 当前持有 "+owned+" 件";
        lines.Add("计数："+basis);
        int[] members;
        if(FormItems.TryGetValue(key,out members)&&members!=null&&members.Length>0)
        {
            int[] ids=members.Distinct().ToArray();
            string related=String.Join("、",ids.Take(3).Select(id=>{
                string text=CleanFormText(itemName==null?"":itemName(id));
                if(text.Length==0)text="道具 #"+id;
                return text.Length>24?text.Substring(0,23)+"…":text;
            }));
            lines.Add("本局关联："+related+(ids.Length>3?" 等 "+ids.Length+" 件":""));
        }
        return String.Join("\r\n",lines.Select(CleanFormText));
    }
    static bool? Flag(IDictionary<string, string> fields, string name)
    { string raw = BridgeFields.Get(fields, name); return raw == "1" ? true : raw == "0" ? (bool?)false : null; }
    static int[] Vector(string text, int limit)
    { return text.Split(',').Take(limit).Select(s => { int n; return Int32.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n) && n < 100000000 ? n : -1; }).Where(n => n >= 0).ToArray(); }
    internal static string Decode(string text)
    {
        if (text == "-" || text.Length == 0 || text.Length > 720 || text.Length % 2 != 0) return "";
        try
        {
            var bytes = new byte[text.Length / 2];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = Byte.Parse(text.Substring(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return new string(new UTF8Encoding(false, true).GetString(bytes).Where(c => !Char.IsControl(c)).ToArray());
        }
        catch (FormatException) { return ""; }
        catch (DecoderFallbackException) { return ""; }
    }
    public static PracticeTelemetry Read(IDictionary<string, string> fields)
    {
        var result = new PracticeTelemetry {
            HasCurrent = BridgeFields.Get(fields, "transformations").Length > 0,
            DevilLocked = Flag(fields, "devilDealLocked"), RedExposed = Flag(fields, "redHeartExposed"), NeedTrinket = Flag(fields, "needAscentTrinketHint"),
            Jam = BridgeFields.Number(fields, "greedJamChance", -1), Challenge = BridgeFields.Number(fields, "challengeGoal", 0),
            SpecialRooms = Vector(BridgeFields.Get(fields, "unvisitedSpecialRooms"), 4).Where(n => n == 12 || n == 20 || n == 21 || n == 24).Distinct().ToArray(),
            SafeDrop = Vector(BridgeFields.Get(fields, "taintedIsaacSafeDropIds"), 8).Where(n => n == 195 || n == 344 || n == 428).Distinct().ToArray(),
            Rare = Vector(BridgeFields.Get(fields, "rareConsumables"), 24).Where(n => n > 0 && n <= 97).Distinct().ToArray(),
            Summary = Vector(BridgeFields.Get(fields, "runSummary"), 3), SeedCode = Decode(BridgeFields.Get(fields, "seedCode")), Lethal = Decode(BridgeFields.Get(fields, "lethalSource")),
            ChallengeName = Decode(BridgeFields.Get(fields, "challengeName")), ChallengeBoss = Decode(BridgeFields.Get(fields, "challengeBoss")), ChallengeRules = Decode(BridgeFields.Get(fields, "challengeRules")),
            ExactForms = BridgeFields.Get(fields, "transformationsMethod") == "exact"
        };
        string[] meta = BridgeFields.Get(fields, "currentRoomMeta").Split(':');
        int type, metaCount, dice;
        if (meta.Length == 3 && Int32.TryParse(meta[0], out type) && type >= 0 && type <= 60 &&
            Int32.TryParse(meta[1], out metaCount) && metaCount >= 0 && metaCount <= 9999 && Int32.TryParse(meta[2], out dice) && dice >= -1 && dice <= 6)
        { result.RoomType = type; result.Sacrifice = metaCount; result.Dice = dice >= 1 ? dice : -1; }
        if (result.Jam > 100) result.Jam = -1;
        foreach (string token in BridgeFields.Get(fields, "transformations").Split(',').Take(10))
        {
            string[] parts = token.Split(':'); int count;
            if (parts.Length == 2 && FormKeys.Contains(parts[0]) && Int32.TryParse(parts[1], out count) && (count == 1 || count == 2)) result.Forms[parts[0]] = count;
        }
        foreach(string key in BridgeFields.Get(fields,"activeForms").Split(',').Take(10))
            if(FormKeys.Contains(key))result.ActiveForms.Add(key);
        foreach(string token in BridgeFields.Get(fields,"ownedForms").Split(',').Take(10))
        {
            string[] pair=token.Split(':');int n;
            if(pair.Length==2&&FormKeys.Contains(pair[0])&&Int32.TryParse(pair[1],out n)&&n>0&&n<=999)result.OwnedForms[pair[0]]=n;
        }
        foreach(string token in BridgeFields.Get(fields,"formItems").Split(',').Take(10))
        {
            string[] pair=token.Split(':');
            if(pair.Length==2&&FormKeys.Contains(pair[0]))result.FormItems[pair[0]]=Vector(pair[1].Replace('.',','),12).Where(id=>id>0&&id<=65535).ToArray();
        }
        return result;
    }
    public string FormLine()
    {
        return String.Join(" · ", FormKeys.Where(ActiveForms.Contains).Select(key=>"【已激活："+FormNames[Array.IndexOf(FormKeys,key)]+"】")
            .Concat(FormKeys.Where(key=>Forms.ContainsKey(key)&&!ActiveForms.Contains(key)).Select(FormCaption)));
    }
    public string FormCaption(string key)
    {
        string name=FormNames[Array.IndexOf(FormKeys,key)];
        if(ActiveForms.Contains(key))return "【已激活："+name+"】";
        int count=Forms[key],owned;
        string basis=ExactForms?"进度":"历史观测";
        return name+" "+count+"/3"+(OwnedForms.TryGetValue(key,out owned)?"（已拿"+owned+"·"+basis+count+"）":ExactForms?"":"（历史观测）");
    }

    public string SpecialLine()
    { return SpecialRooms.Length == 0 ? "" : "本层未开：" + String.Join(" · ", SpecialRooms.Select(n => n == 24 ? "星球房" : n == 12 ? "图书馆" : n == 21 ? "骰子房" : "双锁宝箱房")); }
    public static bool MissingMark(SaveState save, RunState run, int mark)
    {
        if (save == null || run == null || run.IsGreed || run.Challenge != 0) return false;
        int character = Enumerable.Range(0, CompletionMarks.CharacterCount).FirstOrDefault(i => CompletionMarks.CharacterKey(i) == run.Character);
        return run.Hard ? save.Mark(character, mark) < 2 : save.Mark(character, mark) == 0;
    }
}
