using System;
using System.Text.RegularExpressions;

internal sealed class GrantEffectFilter
{
    public readonly string Label;
    readonly Regex pattern;

    GrantEffectFilter(string label, string pattern = null)
    {
        Label = label;
        if (pattern != null) this.pattern = new Regex(pattern, RegexOptions.CultureInvariant);
    }

    public static readonly GrantEffectFilter[] Options = {
        new GrantEffectFilter("全部效果"),
        new GrantEffectFilter("伤害提升", Boost("(?:左眼|右眼)?伤害") + @"|(?:普通|基础|角色的)?伤害(?:随[^；]{1,24})?(?:提升|增加)"),
        new GrantEffectFilter("射速提升", Boost("射速") + @"|射速(?:和伤害)?(?:提升|增加)"),
        new GrantEffectFilter("移速提升", Boost("移速") + @"|(?:移速|移动速度)至少"),
        new GrantEffectFilter("射程提升", Boost("(?:左眼|右眼)?射程")),
        new GrantEffectFilter("弹速提升", Boost("弹速")),
        new GrantEffectFilter("幸运提升", Boost("幸运")),
        new GrantEffectFilter("追踪泪弹", @"追踪泪弹|泪弹(?:可以|具有|可|会)?追踪|追踪效果"),
        new GrantEffectFilter("多重射击", @"(?:一次|同时|连续)发射[2-9]\d*(?:颗|个|发)?泪弹|向[2-9]\d*(?:个)?方向发射|(?:蓄力)?发射[2-9]\d*颗泪弹|多重射击|双发|三发|四发"),
        new GrantEffectFilter("穿透／灵体", @"穿透泪弹|穿刺泪弹|灵体泪弹|泪弹[^；]{0,14}(?:穿透|穿刺|灵体)"),
        new GrantEffectFilter("激光／攻击替换", @"发射[^；]{0,10}激光|(?:泪弹|发射)[^；]{0,24}取代|泪弹[^；]{0,10}替换为|改为发射"),
        new GrantEffectFilter("异常状态", @"中毒|恐惧|石化|减速|冰冻|冻结|燃烧|流血|致盲|魅惑|混乱|眩晕"),
        new GrantEffectFilter("范围伤害／爆炸", @"爆炸|伤害(?:光环|水迹)|(?:周围|附近|所有)敌人[^；]{0,12}(?:伤害|击杀)|(?:伤害|击杀)[^；]{0,12}(?:周围|附近|所有)敌人"),
        new GrantEffectFilter("召唤友军", @"(?:生成|召唤|创建|获得)[^；]{0,16}(?:蓝苍蝇|蓝蜘蛛|跟班|友方|魂火)|(?:环绕苍蝇|环绕物)\s*\+"),
        new GrantEffectFilter("生命／治疗", @"↑\s*(?:红心|空心容器)|回满血|治[疗愈]|回复[^；]{0,10}(?:红心|血量)|(?:生成|获得|给予|增加|转换为)[^；]{0,10}(?:魂心|黑心|骨心|心之容器|随机心)|\+\d+\s*(?:魂心|黑心|骨心|腐心|永恒之心)"),
        new GrantEffectFilter("护盾／无敌", @"无敌|护盾|神圣屏障|阻挡[^；]{0,18}(?:伤害|弹幕)|抵挡[^；]{0,18}(?:伤害|弹幕)|免疫[^；]{0,15}伤害"),
        new GrantEffectFilter("复活", @"↑\s*生命|(?:角色|死亡时[^；]{0,18})[^；]{0,6}重生|复活"),
        new GrantEffectFilter("飞行", @"飞行"),
        new GrantEffectFilter("掉落物／资源", @"(?:生成|掉落|获得|给予|额外拾取)[^；]{0,20}(?:硬币|钥匙|炸弹|卡牌|符文|胶囊|电池|掉落物|福袋|箱子|宝箱(?!房))|\+\d+\s*(?:硬币|钥匙|炸弹)|房间清理奖励"),
        new GrantEffectFilter("主动充能", @"充能|过载|主动道具[^；]{0,12}(?:使用两次|使用2次)|生成[^；]{0,10}电池"),
        new GrantEffectFilter("重置／复制", @"重置(?:[^；，,]{0,18})(?:道具|掉落物|石头|障碍物|敌人|整层|角色属性)|(?:重摇|重随机|重新随机|重新开始(?:当前)?房间|整局重新开始|复制)"),
        new GrantEffectFilter("地图／传送", @"地图|传送|(?:打开|显示|揭示|标出)[^；]{0,15}隐藏房"),
        new GrantEffectFilter("恶魔／天使房", @"(?:恶魔房|天使房)[^；]{0,15}(?:几率|概率|价格|交易)|(?:进入|开启|打开|传送至|生成)[^；]{0,18}(?:恶魔房|天使房)|恶魔交易|天使交易"),
        new GrantEffectFilter("其他效果")
    };

    static string Boost(string stat)
    {
        // The catalog's up-arrow denotes a stat increase. A plain mention may be a penalty,
        // activation condition, or the amount of damage a follower deals.
        return @"↑\s*(?:[^↑↓；]{0,26},\s*)?" + stat + @"(?:修正)?\s*(?:[+＋x×]|(?:至少|增加|提升))";
    }

    public static int Classify(string effect)
    {
        int mask = 0;
        for (int i = 1; i < Options.Length - 1; i++)
            if (Options[i].pattern.IsMatch(effect)) mask |= 1 << i;
        return mask == 0 ? 1 << (Options.Length - 1) : mask;
    }
}
