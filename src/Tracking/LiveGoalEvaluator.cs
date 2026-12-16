using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

internal sealed class LiveGoalTelemetry
{
    public int? Coins, MaxHearts, Soul, Black, Keys, Bombs, Deals, Clean, NoHeart, Seconds;
    public int[] Held;
    public bool Partial;
    public HashSet<string> Bosses;

    static int? ReadNumber(IDictionary<string, string> fields, string key, int limit)
    {
        int value = BridgeFields.Number(fields, key, -1);
        return value < 0 || value > limit ? (int?)null : value;
    }

    public static LiveGoalTelemetry Read(IDictionary<string, string> fields)
    {
        if (BridgeFields.Get(fields, "follow") != "1") return null;
        string held = BridgeFields.Get(fields, "held"), bosses = BridgeFields.Get(fields, "bosses");
        var inventory = new List<int>();
        if (held.Length > 40) held = "?";
        if (held != "-" && held != "?")
            foreach (string field in held.Split(','))
            {
                int id;
                if (!Int32.TryParse(field, NumberStyles.None, CultureInfo.InvariantCulture, out id)) { held = "?"; break; }
                inventory.Add(id);
            }
        return new LiveGoalTelemetry {
            Coins = ReadNumber(fields, "coins", 9999), MaxHearts = ReadNumber(fields, "maxhearts", 200), Soul = ReadNumber(fields, "soul", 200),
            Black = ReadNumber(fields, "black", 200), Keys = ReadNumber(fields, "keys", 9999), Bombs = ReadNumber(fields, "bombs", 9999),
            Deals = ReadNumber(fields, "deals", 9999), Clean = ReadNumber(fields, "clean", 999), NoHeart = ReadNumber(fields, "noheart", 999),
            Seconds = ReadNumber(fields, "seconds", 9999999), Partial = BridgeFields.Get(fields, "partial") != "0",
            Held = held == "?" ? null : inventory.Distinct().ToArray(),
            Bosses = bosses.Length > 0 && bosses.Length <= 160 && bosses != "?"
                ? new HashSet<string>(bosses == "-" ? new string[0] : bosses.Split(','), StringComparer.Ordinal) : null
        };
    }

    public bool Beat(string key) { return Bosses != null && Bosses.Contains(key); }
}

internal sealed class LiveGoalState
{
    public sealed class Node
    {
        public readonly string Text;
        public readonly bool Done, Current;
        public Node(string text, bool done, bool current) { Text = text; Done = done; Current = current; }
    }

    public Node[] Nodes = new Node[0];
    public string Hint = "", Progress = "", Next = "";
    public string[] Badges = new string[0];
    public decimal? Value;
    public int Threshold;
}

internal static class LiveGoalEvaluator
{
    static readonly Regex resource = new Regex(@"^(?:Hold|Have) (\d+)(?: or more)? (Coins|Red Heart Containers|Soul Hearts|Keys|Bombs) at one time$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly string[] MarkNames = { "妈心", "大教堂(以撒)", "撒但", "车轮战", "蓝人", "羔羊", "超级撒但", "超级贪婪王", "死寂", "百变怪", "母亲（见证者）", "祸兽" };

    public static int RouteFor(Entry goal)
    {
        if (goal == null) return -1;
        if (Catalog.Installed.Characters.TaintedBase(goal)>=0) return 4;
        switch (RouteUnlocks.Target(goal))
        {
            case "satan": case "lamb": return 1;
            case "hush": case "delirium": return 2;
            case "mother": return 3;
            case "beast": return 4;
            case "greed": case "greedier": return 5;
            case "mom": case "isaac": case "blue_baby": case "moms_heart": case "boss_rush": case "mega_satan": return 0;
            default: return -1;
        }
    }

    public static LiveGoalState Evaluate(Entry goal, int route, RunState run, RoomSnapshot room, RoomIntel intel, LiveGoalTelemetry data, SaveState save=null)
    {
        var state = new LiveGoalState();
        if (run == null || run.Challenge != 0 || run.Players != 1) return state;
        if (goal != null) route = RouteFor(goal);
        if(RouteUnlocks.Target(goal)=="mega_satan")
        {
            int[] inventory=data!=null&&data.Held!=null?data.Held:room==null?null:room.Owned;
            if(run.Stage>=10&&run.StageType==0||run.Stage<10&&(inventory!=null&&inventory.Contains(328)&&!inventory.Contains(327)||!RouteUnlocks.CanTarget(save,"blue_baby")&&RouteUnlocks.CanTarget(save,"lamb")))route=1;
        }
        if (run.IsGreed && route != 5 || !run.IsGreed && route == 5) return state;
        AddProgress(state, goal, run, data);
        if (route >= 0) AddRoute(state, goal, route, run, room, data,save);
        string target=RouteUnlocks.Target(goal);
        AddBadges(state, target=="mom"||target=="isaac"||target=="satan"||target=="moms_heart"||target=="boss_rush"?-1:route, room, intel, data);
        return state;
    }

    static void AddProgress(LiveGoalState state, Entry goal, RunState run, LiveGoalTelemetry data)
    {
        if (goal == null) return;
        int target;
        string label;
        decimal? current;
        switch (goal.Id)
        {
            case 79: label = "恶魔交易"; target = 3; current = data == null ? null : data.Deals; break;
            case 67: label = "连续无伤层数"; target = 2; current = data == null ? null : data.Clean; break;
            case 42: label = "连续未捡心层数（估算）"; target = 2; current = data == null ? null : data.NoHeart; break;
            default:
                var match = resource.Match(goal.OriginalRule ?? "");
                if (!match.Success || !Int32.TryParse(match.Groups[1].Value, out target) || target <= 0) return;
                switch (match.Groups[2].Value.ToLowerInvariant())
                {
                    case "coins": label = "硬币进度"; current = (data == null ? null : data.Coins) ?? run.Coins; break;
                    case "red heart containers": label = "红心容器"; current = ((data == null ? null : data.MaxHearts) ?? run.Containers) / 2m; break;
                    case "soul hearts": label = "魂心／黑心"; current = ((data == null ? null : data.Soul) ?? run.Soul) / 2m; break;
                    case "keys": label = "钥匙"; current = (data == null ? null : data.Keys); break;
                    default: label = "炸弹"; current = (data == null ? null : data.Bombs); break;
                }
                break;
        }
        state.Value = current;
        state.Threshold = target;
        state.Progress = label + "  " + (current.HasValue ? current.Value.ToString("0.#", CultureInfo.InvariantCulture) : "?") + " / " + target;
    }

    static void AddRoute(LiveGoalState state, Entry goal, int route, RunState run, RoomSnapshot room, LiveGoalTelemetry data,SaveState save)
    {
        Func<string, bool> beat = key => data != null && data.Beat(key);
        int stage = RunFloorProgress.EffectiveStage(run), phase = room == null ? 0 : room.Phase;
        // Stage fallback highlights where to act. Only observed events or unambiguous arrival mark a node complete.
        var steps = new List<LiveGoalState.Node>();
        Action<string, bool, bool> add = (name, done, reached) => steps.Add(new LiveGoalState.Node(name, done, reached));
        string target = RouteUnlocks.Target(goal);
        if (route == 5)
        {
            add(run.Difficulty == 3 ? "超级贪婪王＋" : "超级贪婪王", beat(run.Difficulty == 3 ? "greedier" : "greed"), true);
        }
        else if (route == 3)
        {
            int[] held = data != null && data.Held != null ? data.Held : room == null ? null : room.Owned;
            bool knife1 = held != null && held.Contains(626), knife2 = held != null && held.Contains(627);
            bool corpse = room != null && room.StageType >= 4 && stage >= 7;
            add("刀柄", knife1, stage <= 2);
            add("刀尖", knife2, stage >= 3 && stage <= 4);
            add("陵墓妈心", beat("alt_heart") || corpse, stage >= 5 && !corpse);
            add("母亲", beat("mother"), corpse);
        }
        else if (route == 4)
        {
            add("妈腿／拿愚者", beat("mom") || phase > 0 || stage == 13, stage <= 6 && phase == 0);
            add("爸爸的便条", phase == 2 || stage == 13, phase == 1 || beat("mom") && stage <= 6);
            add("教条", beat("dogma") || beat("beast"), stage == 13);
            add("祸兽", beat("beast"), stage == 13 && beat("dogma"));
            if (Catalog.Installed.Characters.TaintedBase(goal)>=0)
            {
                steps.RemoveRange(2, 2);
                add("家／开壁橱", false, stage == 13);
            }
        }
        else
        {
            add("妈腿", beat("mom"), stage <= 6);
            if (target == "boss_rush") add("车轮战", beat("rush"), stage >= 6);
            else if(target!="mom")
            {
                add("妈心", beat("heart"), stage >= 7 && stage <= 8);
                if (route == 2)
                {
                    add("死寂", beat("hush"), stage >= 9 && stage < 12);
                    if (target != "hush") add("虚空／百变怪", beat("delirium"), stage == 12);
                }
                else if (target != "moms_heart")
                {
                    bool down = route == 1;
                    bool matchingBranch = run.StageType == (down ? 0 : 1);
                    add(down ? "阴间／撒但" : "大教堂／以撒", beat(down ? "satan" : "isaac"), stage == 10 && matchingBranch);
                    if (target != "satan" && target != "isaac")
                        add(target == "mega_satan" ? "超级撒但" : down ? "黑暗层／羔羊" : "宝箱层／蓝人",
                            beat(target == "mega_satan" ? "mega" : down ? "lamb" : "blue"), stage == 11 && (matchingBranch || target == "mega_satan"));
                    if ((stage == 10 || stage == 11) && !matchingBranch && target != "mega_satan")
                        AddHint(state, down ? "当前已走大教堂线，追踪目标需要阴间线。" : "当前已走阴间线，追踪目标需要大教堂线。");
                    if (goal == null && beat("mega")) add("超级撒但", true, false);
                }
            }
        }
        int active = steps.FindLastIndex(node => node.Current && !node.Done);
        if (active < 0)
        {
            int lastDone = steps.FindLastIndex(node => node.Done);
            active = steps.FindIndex(lastDone + 1, node => !node.Done);
        }
        state.Nodes = steps.Select((node, index) => new LiveGoalState.Node(node.Text, node.Done, index == active)).ToArray();
        if (route != 2 && route != 3 && route != 4 && route != 5 && target != "mom" && target != "moms_heart" && target != "boss_rush")
        {
            int[] held = data != null && data.Held != null ? data.Held : room == null ? null : room.Owned;
            if ((beat("mom") && stage >= 5 && stage <= 6 || stage >= 7 && stage <= 8) && held != null && !held.Contains(route == 1 ? 328 : 327))
                state.Hint = stage <= 6 ? "妈腿战后记得拿【" + (route == 1 ? "底片" : "全家福") + "】。" : "走终层前，确认妈腿战后已拿到【" + (route == 1 ? "底片" : "全家福") + "】。";
        }
        if (state.Nodes.Length > 0 && state.Nodes.All(node => node.Done))
            state.Next = "本局已完成这条节点链，可查看存档新增进度。";
        else if (beat("mom") && stage <= 6 && phase == 0)
        {
            if (route == 4) state.Next = "用愚者牌回起始房，准备全家福或底片开启奇怪的门。";
            else if (target == "boss_rush") state.Next = "妈腿已击败，检查车轮战入口。";
            else if (route < 3) state.Next = "妈腿已击败，确认底座道具后，继续推进到子宫。";
        }
        else if (route < 3 && beat("heart") && stage == 8)
        {
            if (route == 2) state.Next = "妈心已击败，检查蓝子宫入口。";
            else state.Next = route == 1 ? "妈心后跳坑进阴间，携底片进黑暗层。" : "妈心后进光柱去大教堂，携全家福进宝箱层。";
        }
        int seconds = (data == null ? null : data.Seconds) ?? run.Seconds;
        if (route < 3 && RouteUnlocks.CanTarget(save,"boss_rush") && stage <= 6 && !beat("mom") && seconds < 1200)
            AddHint(state, "距车轮战常规关门还有 " + RunState.Clock(1200 - seconds));
        else if (route < 3 && RouteUnlocks.CanTarget(save,"hush") && stage <= 8 && !beat("hush") && seconds < 1800 && target != "boss_rush")
            AddHint(state, "距死寂常规关门还有 " + RunState.Clock(1800 - seconds));
        if (goal != null && !String.IsNullOrEmpty(goal.Character) && RunState.NormalizeCharacter(goal.Character) != run.Character)
            AddHint(state, "当前角色和解锁条件不同。" + StartAdvice(goal, -1, null, null));
        if (data != null && data.Partial) AddHint(state, "早于本次续局的记录未知");
    }

    static void AddHint(LiveGoalState state, string hint)
    {
        state.Hint += (state.Hint.Length == 0 ? "" : " · ") + hint;
    }

    static void AddBadges(LiveGoalState state, int route, RoomSnapshot room, RoomIntel intel, LiveGoalTelemetry data)
    {
        int[] held = data != null && data.Held != null ? data.Held : room == null ? null : room.Owned;
        var badges = new List<string>();
        if (held != null || route >= 0)
        {
            if (route == 0 || route == 4) badges.Add("全家福 " + (held == null ? "?" : held.Contains(327) ? "已拿" : "未拿"));
            if (route == 1 || route == 4) badges.Add("底片 " + (held == null ? "?" : held.Contains(328) ? "已拿" : "未拿"));
            if (route == 0 || route == 1 || route < 0 && held != null && (held.Contains(238) || held.Contains(239)))
                badges.Add("金门钥匙 " + (held == null ? "?" : held.Count(id => id == 238 || id == 239).ToString()) + "/2");
            if (route == 3) badges.Add("菜刀碎片 " + (held == null ? "?" : held.Count(id => id == 626 || id == 627).ToString()) + "/2");
        }
        if (intel != null && intel.Treasure.HasValue && route != 5) badges.Add("本层宝箱房 " + (intel.Treasure.Value ? "已进" : "未进"));
        state.Badges = badges.ToArray();
    }

    public static string StartAdvice(Entry goal, int character, CollectionRoute plan, NextRunAdvisor recommendation)
    {
        if (goal == null && plan == null)
            return recommendation == null ? "开局指引：在图鉴选一个目标，或读取存档；未读到解锁状态。" :
                "开局推荐：" + CompletionMarks.CharacterName(recommendation.Character) + " · " + (recommendation.PrerequisiteGoal==null?recommendation.Route.Name:recommendation.PrerequisiteGoal.Display);
        if (plan != null && goal == null)
            return "开局指引：用【" + CompletionMarks.CharacterName(character) + (plan.Marks.Contains(7) ? " · 贪婪+" : " · 困难") + "】走【" + plan.Name + "】。";
        int mark = Array.IndexOf(CompletionMarks.Targets, goal.Target);
        string key = RunState.NormalizeCharacter(goal.Character ?? "");
        int role = Enumerable.Range(0, CompletionMarks.CharacterCount).Where(index => CompletionMarks.CharacterKey(index) == key).DefaultIfEmpty(-1).First();
        int taintedBase=Catalog.Installed.Characters.TaintedBase(goal);
        if(taintedBase>=0)role=taintedBase;
        bool normalCompletion=goal.OriginalRule=="normal mode";
        if (role >= 0)
            return "开局指引：用【" + CompletionMarks.CharacterName(role) + (mark == 7 ? (normalCompletion?" · 贪婪":" · 贪婪+") : normalCompletion?" · 普通":" · 困难") + "】开局，目标【" +
                (taintedBase>=0 ? "返程回家，打开壁橱" : mark >= 0 ? MarkNames[mark] : goal.Display) + "】。";
        if (Catalog.Installed.Characters.Definition(3)!=null&&goal.Id==Catalog.Installed.Characters.Definition(3).Id) return "开局指引：选任意已解锁角色走【阴间线】，击败撒但解锁犹大。";
        if (mark == 7 || goal.Target == "greedier") return "开局指引：选任意已解锁角色开贪婪或贪婪+，击败终点首领。";
        if (goal.Item) return "开局指引：选任意已解锁角色，留意道具的出现来源与房间底座。";
        return "开局指引：用任意已解锁角色开单人主线局。" + (mark >= 0 ? "目标【" + MarkNames[mark] + "】。" : goal.Rule ?? "");
    }
}
