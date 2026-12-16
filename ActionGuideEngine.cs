using System;
using System.Collections.Generic;
using System.Linq;

internal static class ActionGuideEngine
{
    public static string[] Hints(RunState run, GuideTelemetry guide, LiveGoalTelemetry live, int route, int mark, bool rushMissing, bool hushMissing, int phase = 0)
    {
        var hints = new List<string>();
        if (run == null || guide == null) return hints.ToArray();
        bool alt = run.StageType == 4 || run.StageType == 5;
        int stage=RunFloorProgress.EffectiveStage(run);
        var owned = guide.Owned ?? new int[0];
        if (guide.Type == 13)
        {
            if (guide.Partial || guide.Sacrifice < 0) hints.Add("献祭历史次数不全，先核对刺数再决定是否继续");
            else
            {
                int n = guide.Sacrifice;
                string threshold = n < 6 ? "第6刺有机会传天使房" : n < 7 ? "第7刺可出天使道具或魂心" : n < 9 ? "第9刺召乌列拿钥匙" : n < 11 ? "第11刺召加百列拿钥匙" : "第12刺起可能传暗室";
                hints.Add("已献祭" + n + "次，" + threshold);
            }
        }
        if (guide.Type == 21) hints.Add(Dice(guide.Dice));
        hints.AddRange(Donations(run, guide));
        if (run.Challenge > 0)
        {
            var challenge = ChallengeInfo.All.FirstOrDefault(c => c.Id == run.Challenge);
            if (challenge != null) hints.Add("挑战目标：" + challenge.Goal + "，按限制稳步推进");
            return hints.ToArray();
        }
        if (run.IsGreed)
        {
            int jam = guide.Practice.Jam;
            if (jam >= 0) hints.Add("贪婪机卡币率" + jam + "%" + (jam >= 5 ? "，下局换角色再捐币" : "，打完首领后留钱捐币"));
            if (guide.Type == 2)
            {
                if (guide.SteamSales >= 2) hints.Add("双蒸汽特卖叠加仍应核对标价，别误当免费拿");
                else if (owned.Contains(64)) hints.Add("蒸汽特卖可降商店价格，先核对折扣再买补给");
                if (guide.ShopStock.Any(p => p[0] == 90)) hints.Add("商店有电池，先确认充能能否带来额外收益");
                if (guide.Prices.Any(p => p[0] == 64)) hints.Add("蒸汽特卖可省钱，重复折扣仍要核对实际价格");
                if (guide.Prices.Any(p => p[1] > 0 && p[1] < 15)) hints.Add("商店有折价道具，留出后续波次的补给预算");
            }
            return hints.Distinct().ToArray();
        }
        bool mom = live != null && live.Beat("mom"), hush = live != null && live.Beat("hush");
        int seconds = live != null && live.Seconds.HasValue ? live.Seconds.Value : run.Seconds;
        if (rushMissing && mark != 8 && stage <= 6 && !mom && seconds >= 1020 && seconds < 1200)
            hints.Add("车轮战关门" + RunState.Clock(1200-seconds) + "，直奔Boss暂缓支线");
        if (hushMissing && mark != 3 && stage <= 8 && !hush && seconds >= 1620 && seconds < 1800)
            hints.Add("蓝子宫关门" + RunState.Clock(1800-seconds) + "，直奔Boss暂缓支线");
        if (route == 3)
        {
            if (stage == 2 && alt && !owned.Contains(626)) hints.Add("下水道Ⅱ碰白火变魂，进镜面宝箱房拿刀柄");
            else if (stage <= 2 && !owned.Contains(626)) hints.Add("预留一把钥匙进下水道Ⅱ，镜面宝箱房取刀柄");
            if (stage == 4 && alt && !owned.Contains(627)) hints.Add("矿层Ⅱ按黄按钮坐矿车，追逐段尽头拿刀尖");
            else if (stage > 2 && stage <= 4 && !owned.Contains(627)) hints.Add("预留两炸弹进矿层Ⅱ，按按钮开矿车拿刀尖");
            if (stage == 6 && alt) hints.Add("小刀开妈腿房肉门，击败陵墓妈心再进入尸宫");
            if (stage >= 7 && alt) hints.Add("沿尸宫路线推进至母亲，进终战前补齐血量");
        }
        if (route == 4)
        {
            if (phase == 0 && stage <= 6) hints.Add("回程留钥匙：先在Boss房或宝箱房丢一枚饰品");
            if (phase == 0 && stage == 6) hints.Add("妈腿后拿照片或底片，用愚者传出再开奇怪门");
            if (phase == 1) hints.Add("陵墓取爸爸便条开启回溯，记得取回裂开钥匙");
            if (phase == 2) hints.Add("回溯取裂开钥匙，到家在妈妈卧室左侧开壁橱");
        }
        if ((route == 0 || route == 1 || mark == 6) && (owned.Contains(327) || owned.Contains(328)) && (!owned.Contains(238) || !owned.Contains(239)))
            hints.Add("炸天使像取钥匙碎片，献祭第9／11刺也可取");
        if ((route == 0 || route == 1) && mom && stage <= 6)
            hints.Add(route == 0 ? "妈腿后拿全家福，妈心后进光柱去大教堂" : "妈腿后拿底片，妈心后跳坑进阴间");
        if (guide.RedHeartExposed == true && stage <= 6) hints.Add("红心裸露易掉双房率，先找魂心或炸标记石护体");
        string[] specials = guide.Practice.SpecialRooms.Select(SpecialName).Where(s => s.Length > 0).ToArray();
        if (specials.Length > 0) hints.Add("本层未开：" + String.Join("、", specials.Take(2)) + "，备足资源再探");
        if (hints.Count == 0 && route >= 0)
        {
            if (stage <= 6) hints.Add("优先本层发育与Boss，妈腿战后按目标选照片");
            else if (stage <= 8) hints.Add(route == 1 ? "妈心后跳坑进阴间，携底片进黑暗层" : route == 0 ? "妈心后进光柱去大教堂，携全家福进宝箱层" : "推进至妈心后按目标选出口，先补血再走后段");
            else hints.Add("按追踪节点推进本层Boss，离层前核对关键物");
        }
        return hints.Distinct().ToArray();
    }
    static string SpecialName(int type)
    { return type == 24 ? "星球房" : type == 12 ? "图书馆" : type == 20 ? "双锁房" : type == 21 ? "骰子房" : ""; }
    public static string Dice(int n)
    {
        string[] lines = { "一点骰重随自身道具，构筑已成型时别踩中央", "二点骰重随本房掉落，先拿需要的资源再踩", "三点骰重随全层掉落，先拿关键消耗品再踩", "四点骰重随全层底座，想保留的道具先拿走", "五点骰重生本层并重置掉落，先确认路线再踩", "六点骰重随自身与全层，强构筑慎踩中央图案" };
        return n >= 1 && n <= 6 ? lines[n-1] : "骰子点数尚未确认，先看中央图案再决定是否踩";
    }
    public static string[] Donations(RunState run, GuideTelemetry state)
    {
        var result = new List<string>();
        if (state.Slots.Contains(2) || state.Slots.Contains(5))
        {
            bool unusual = run.Player == 10 || run.Player == 31 || run.Character.Contains("keeper") || run.Character.Contains("forgotten") || run.Character.Contains("bethany") || run.Character == "tainted_jacob" || run.Character == "tainted_lazarus";
            if (unusual || state.Red < 0 || state.Soul < 0 || state.Bones > 0 || state.Rotten > 0)
                result.Add("特殊血量献血代价不稳定，先看实际扣血再继续");
            else
            {
                // Keep a full red heart; late floors/devil beggars can charge a full heart.
                int cost = state.Slots.Contains(5) || run.Stage >= 7 ? 2 : 1;
                int safe = Math.Max(0, (state.Red - 2) / cost);
                result.Add("献血保留一红心，按当前血量保守可点" + safe + "次");
            }
        }
        if (state.Slots.Contains(8)) result.Add("捐赠机现有" + run.Coins + "币，先留补给钱再逐次捐");
        return result.ToArray();
    }
    public static string Decision(Entry entry, GuideTelemetry state, RunState run)
    {
        if (entry == null || state == null || run == null) return "";
        var price = state.Prices.FirstOrDefault(p => p[0] == entry.Id);
        string effect = entry.Effect ?? "";
        string role = effect.Contains("伤害") ? "偏输出" : effect.Contains("心容器") || effect.Contains("红心上限") ? "偏红心上限" : effect.Contains("射速") ? "偏射速" : "功能补强";
        if (price != null && price[1] > 0) return role + (run.Coins >= price[1] ? "，现有硬币够买，先留补给预算" : "，现有硬币不足，先补钱再决定");
        if (state.Type == 14 && price != null && price[1] < 0)
            return role + (state.Red + state.Soul <= 4 || run.Character.Contains("keeper") || run.Character.Contains("bethany") ? "，当前血量或角色特殊，换血需慎重" : "，先看实际血量价格，留足后续容错");
        return role + (role == "偏红心上限" ? "，魂心或金币血角色先确认收益再拿" : "，结合现有构筑与房间出口再决定拿法");
    }
}
