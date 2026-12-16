using System;
using System.Linq;

internal static class RunAdvisorEngine
{
    static readonly string[] Rooms = { "未知", "普通房", "商店", "错误房", "宝箱房", "首领房", "小首领房", "隐藏房", "超级隐藏房", "赌博房", "诅咒房", "挑战房", "书房", "献祭房", "恶魔房", "天使房", "诡异房", "首领挑战", "卧室", "污秽卧室", "宝库", "骰子房", "黑市", "贪婪出口", "星象房", "传送门", "传送门2", "替代路线入口", "蓝子宫", "究极隐藏房" };
    public static string RoomName(int type) { return type >= 0 && type < Rooms.Length ? Rooms[type] : "房间 #" + type; }
    public static int SafeSpikes(int red, int soul, int bones, int rotten)
    {
        if (red < 0 || soul < 0 || bones < 0 || rotten < 0) return -1;
        return Math.Max(0, (red + soul - 2 * rotten - 1) / 2);
    }
    static readonly string[] ShortRewards = {
        "50% 硬币 · 50% 无", "50% 硬币 · 50% 无", "67% 提升天使房率", "50% 箱子 · 50% 无", "67% 天使房率↑ · 33% 三币",
        "33% 传双房 · 67% 箱子", "33% 天使道具 · 67% 魂心", "7 枚即爆炸弹", "挑战乌列", "50% 七魂心 · 50% 三十币", "挑战加百列", "50% 传暗室 · 50% 无"
    };
    public static string Sacrifice(GuideTelemetry state)
    {
        int safe = SafeSpikes(state.Red, state.Soul, state.Bones, state.Rotten);
        string count = state.Sacrifice < 0 ? "?" : (state.Partial ? "≥" : "") + state.Sacrifice;
        string health = safe < 0 ? "血量待确认" : safe == 0 ? "血量危险，别再踩" : "血量够踩 " + safe + " 下";
        if (state.Sacrifice < 0 || state.Partial) return "献祭 " + count + "/12 · " + health + "\n历史次数不全";
        return "献祭 " + count + "/12 · " + health + "\n第 " + (state.Sacrifice + 1) + " 下 · " + ShortRewards[Math.Min(state.Sacrifice,11)];
    }
    public static string DiceRoom(int value)
    {
        string[] summary = { "重随当前构筑", "重随本房掉落", "重随全层掉落", "重随全层底座", "重生当前楼层", "重随构筑与全层" };
        if (value < 1 || value > summary.Length) return "骰子房 · 点数未确认\n请先看中央地砖";
        bool risk = value == 1 || value >= 5;
        return "骰子房 " + value + " 点 · " + summary[value - 1] + "\n" + (risk ? "构筑成型，避开中央图案" : "想重随再踩中央图案");
    }
    public static string Combat(RunState run, GuideTelemetry state, LiveGoalTelemetry tracker,string deadline="")
    {
        if (run == null || run.IsGreed) return "战斗中";
        string title=String.IsNullOrEmpty(deadline)?"战斗中":deadline;
        if(state==null)return title;
        if (state.Owned.Contains(327)) title += " · 全家福";
        if (state.Owned.Contains(328)) title += " · 底片";
        int key = state.Owned.Distinct().Count(id => id == 238 || id == 239);
        int knife = state.Owned.Distinct().Count(id => id == 626 || id == 627);
        if (key > 0) title += " · 金钥匙 " + key + "/2";
        if (knife > 0) title += " · 菜刀 " + knife + "/2";
        return title;
    }
    public static string Advice(GuideTelemetry state, RunState run, Func<int, string> name, IsaacEdition edition = IsaacEdition.Unknown)
    {
        if (state == null) return "";
        var lines = new System.Collections.Generic.List<string>();
        if (state.Type == 13) lines.Add(Sacrifice(state));
        if (state.Type == 21) lines.Add(DiceRoom(state.Dice));
        if (state.Type == 15 && state.KnowsOwned && (!state.Owned.Contains(238) || !state.Owned.Contains(239)))
            lines.Add("钥匙碎片未齐，可炸天使像");
        if (state.Type == 14)
            foreach (var deal in state.Prices.Where(pair => pair[1] < 0).Take(4))
            {
                string text = name(deal[0]) + " · ";
                switch (deal[1])
                {
                    case -1: case -2: case -4:
                        int red = deal[1] == -2 ? 4 : 2, soul = deal[1] == -4 ? 4 : 0;
                        text += red / 2 + " 红心容器" + (soul > 0 ? " + 2 魂心" : "");
                        if (run != null && state.Red >= 0 && state.Soul >= 0 && state.Bones >= 0)
                            text += run.Containers - red + state.Bones * 2 + state.Soul - soul <= 2 ? " · 交易后容量偏低，先留保命血量" : " · 注意本层后续战斗";
                        break;
                    case -3: text += "3 魂心" + (state.Soul >= 0 && state.Soul <= 6 ? " · 魂心余量不足" : ""); break;
                    case -5: text += "尖刺代价 · 注意剩余血量"; break;
                    case -10:
                        if (edition != IsaacEdition.Plus13) { text += "特殊代价，先看游戏提示"; break; }
                        int safe = SafeSpikes(state.Red, state.Soul, state.Bones, state.Rotten);
                        text += "献祭刺交易\n首次 50% 给道具，第二次必给\n" + (safe < 0 ? "血量待确认" : safe == 0 ? "血量不足，建议跳过" : safe == 1 ? "血量只够踩一次" : "血量可承担两次扣血");
                        break;
                    case -7: case -8:
                        int cost = deal[1] == -7 ? 2 : 4;
                        text += cost / 2 + " 魂心" + (state.Soul >= 0 && state.Soul <= cost ? " · 魂心余量不足" : "");
                        break;
                    case -9: text += "1 红心容器 + 1 魂心"; break;
                    case -1000: text += "免费"; break;
                    default: text += "特殊价格，按游戏图标确认"; break;
                }
                lines.Add(text);
            }
        if (run != null && !run.IsGreed && (RunFloorProgress.EffectiveStage(run) == 6 || run.Stage == 7 && run.StageType >= 4) && state.Cards.Contains(1))
            lines.Add("妈腿战后拿底片或全家福，再用愚者");
        if (edition == IsaacEdition.Plus13 && state.Trinkets.Any(id => (id & 32767) == 7))
            lines.Add("念珠 · 恶魔房会转为天使房");
        foreach (var pill in state.Pills.Where(p => p[0] > 0 && (p[0] & 2048) != 0).GroupBy(p => p[1]).Select(g => g.First()))
        {
            if (edition == IsaacEdition.Plus13)
            {
                if (pill[1] == 28) lines.Add("超级镇痛药 · 回满血，受伤降为半心");
                if (pill[1] == 43) lines.Add("超级吞服 · 吞下饰品的金色版");
                if (pill[1] == 19) lines.Add("超级传送 · 必传特殊房");
            }
            else
            {
                if (pill[1] == 28) lines.Add("镇痛药 · 留到高伤害战斗");
                if (pill[1] == 43) lines.Add("吞服前先检查装备的饰品");
                if (pill[1] == 19) lines.Add("传送可能中断路线");
            }
        }
        string directions = SecretRoomHelper.RedDirections(state);
        if (directions.Length > 0) lines.Add(directions);
        return String.Join("\n", lines);
    }
}
