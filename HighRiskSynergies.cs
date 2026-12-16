using System;
using System.Collections.Generic;
using System.Linq;

internal static class HighRiskSynergies
{
    // Rules describe concrete behavior/risk, not an assertion that every combination is bad.
    static readonly SynergyScanner.Rule[] Pairs = {
        new SynergyScanner.Rule(149,533,true,"吐根配三圣颂会产生爆炸交互，远距离试射并留退路"),
        new SynergyScanner.Rule(149,5,true,"回旋吐根弹可能贴身爆炸，先拉开距离"),
        new SynergyScanner.Rule(149,47,true,"遥控爆炸与吐根均可自伤，避免在脚下引爆"),
        new SynergyScanner.Rule(149,224,true,"分裂爆炸弹可能落在近身位置"),
        new SynergyScanner.Rule(149,229,true,"散射爆炸弹覆盖更宽，避免贴墙或贴怪"),
        new SynergyScanner.Rule(149,233,true,"环绕的爆炸弹需额外安全距离"),
        new SynergyScanner.Rule(149,531,true,"分裂后的爆炸弹需留意落点"),
        new SynergyScanner.Rule(330,118,true,"豆奶会改变激光单发伤害与节奏，先评估当前蓄力构筑"),
        new SynergyScanner.Rule(561,118,true,"杏仁奶会改变激光节奏和弹道效果，非必然负收益"),
        new SynergyScanner.Rule(330,395,true,"豆奶科技X会改变光环大小与伤害，先试射"),
        new SynergyScanner.Rule(561,395,true,"杏仁奶科技X的光环弹道与伤害会变化"),
        new SynergyScanner.Rule(52,5,true,"回旋炸弹可能回到角色附近"),
        new SynergyScanner.Rule(52,229,true,"一次散射多枚炸弹，防止近身自伤"),
        new SynergyScanner.Rule(52,233,true,"环绕炸弹需要更大的安全走位空间"),
        new SynergyScanner.Rule(533,5,true,"回旋光束会改变覆盖方向，先看弹道再近身"),
        new SynergyScanner.Rule(330,310,true,"极低单发伤害与射速倍率交互，先比较当前输出")
    };
    public static string[] Warnings(int incoming, GuideTelemetry guide, RunState run)
    {
        if (incoming <= 0 || guide == null || !guide.KnowsOwned) return new string[0];
        var items = guide.Owned;
        var values = Pairs.Where(r => (r.A == incoming || r.B == incoming) && items.Contains(r.Other(incoming))).Select(r => r.Note).ToList();
        bool blastProof = items.Contains(223) || items.Contains(375) || incoming == 223 || incoming == 375;
        if (blastProof) values.RemoveAll(s => s.Contains("爆炸") || s.Contains("炸弹"));
        if (incoming == 316 && !items.Contains(260)) values.Add("未持有黑蜡烛：蓄力中受伤可能传送，导致 Boss 重打");
        if (incoming == 81 && run != null && run.Containers >= 8) values.Add("死猫会将红心容量压至一格，当前高红心构筑请慎拿");
        if (incoming == 230 && run != null && (run.Character.Contains("keeper") || run.Character.EndsWith("bethany", StringComparison.Ordinal)))
            values.Add("亚巴顿会移除红心容量；店主与伯大尼有特殊血量规则，请先核对角色效果");
        if (incoming == 304 && guide.Damage >= 1000) values.Add("天秤会重新平衡四项属性，高攻构筑的伤害可能下降");
        if (incoming == 721) values.Add("TMTRAINER 会让后续道具变为未知效果，可能重置资源或中断路线");
        if (incoming == 258) values.Add("编号丢失会在新层重随整套构筑，成型局请谨慎");
        return values.Distinct().ToArray();
    }
}

internal sealed partial class PanelWindow
{
    string displayedRisk = "";
    string HighRiskWarnings(RoomSnapshot room, GuideTelemetry guide)
    {
        if (quietMode.Checked || room == null || guide == null) return "";
        return String.Join("\n", room.Ids.Where(id => id > 0).Distinct().SelectMany(id => HighRiskSynergies.Warnings(id, guide, run)
            .Select(note => "⚠ 冲突预警 · " + GuideItemName(id) + "：" + note)));
    }
}
