using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

internal static class PlanetariumGuide
{
    public const string LockedHint="星球房未解锁（单局拿3件占星道具解锁），跳宝箱房暂不加概率";
    public const string UnknownHint="未读到星球房解锁状态，暂不估算跳房概率";
    public static bool Visible(RunState run){return run!=null&&run.Players==1&&!run.IsGreed&&run.Challenge==0&&RunFloorProgress.EffectiveStage(run)>=1&&RunFloorProgress.EffectiveStage(run)<=8;}
    public static bool? Status(SaveState save,Catalog catalog=null){return RouteUnlocks.StatusOf(save,"planetarium",catalog);}
    public static string SkipAdvice(SaveState save,Catalog catalog=null)
    {bool? state=Status(save,catalog);return state==false?LockedHint:state==true?"星球房已解锁，跳过本层宝箱房可加20%基础率":UnknownHint;}
    public static string Describe(GuideTelemetry guide,SaveState save,Catalog catalog=null)
    {
        if(guide==null)return "";
        bool? state=Status(save,catalog);if(state!=true)return state==false?LockedHint:UnknownHint;
        var extra=guide.Extra;var parts=new List<string>();
        parts.Add(extra.PlanetChance<0?"星球房已解锁，等待当前概率":"星球房率 "+(extra.PlanetChance/100m).ToString("0.##",CultureInfo.InvariantCulture)+"%");
        if(extra.Skipped>=0)parts.Add("已跳"+(extra.SkipPartial?"≥":"")+extra.Skipped+"层宝箱房");
        if(extra.SkipPartial)parts.Add("续局早期历史未知");
        if((guide.Owned??new int[0]).Contains(194))parts.Add("8号球");
        if((guide.Active??new int[0]).Contains(158))parts.Add("水晶球");
        if(extra.Telescope==true)parts.Add("望远镜");
        return String.Join(" · ",parts);
    }
}
