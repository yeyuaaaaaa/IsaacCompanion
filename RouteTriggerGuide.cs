using System;
using System.Collections.Generic;
using System.Linq;

internal static class RouteTriggerGuide
{
    internal sealed class Trigger
    {
        public readonly string Name,Short,Full;
        public Trigger(string name,string brief,string full){Name=name;Short=brief;Full=full;}
    }
    static readonly Dictionary<string,Trigger> Triggers=new Dictionary<string,Trigger>{
        {"mom",new Trigger("妈腿／开启主线","用以撒击败1次妈腿，解锁子宫主线","先用以撒推进到深牢Ⅱ并击败妈腿，解锁子宫。首胜后再按存档开放情况规划车轮战、妈心和后续终局路线。")},
        {"moms_heart",new Trigger("妈心","击败妈腿进子宫，子宫Ⅱ击败妈心","击败妈腿进入子宫，在子宫Ⅱ击败妈心／它还活着。累计10次妈心解锁蓝子宫；11次解锁它还活着，使后续光柱／活板门稳定出现。此前可借双房出口前往教堂／阴间。")},
        {"boss_rush",new Trigger("车轮战","20分钟内击败深牢Ⅱ妈腿，进入战后墙洞","20:00前击败深牢Ⅱ／对应第二章末妈腿，进入战后墙洞挑战车轮战；替代层陵墓Ⅱ的常规门槛为25:00，特殊开门道具另计。")},
        {"isaac",new Trigger("大教堂(以撒)","妈心后进光柱到大教堂，击败以撒","妈心／它还活着战后进入光柱前往大教堂，击败以撒。全家福未解锁时先累计5次以撒；它还活着未解锁时光柱可能需借天使房出口。")},
        {"blue_baby",new Trigger("宝箱层／蓝人","妈腿拿全家福，妈心进光柱，摸大箱子进宝箱层","先累计击败5次以撒解锁全家福。妈腿战后拿全家福→妈心战后进光柱到大教堂→击败以撒后携全家福触碰大箱子进入宝箱层→击败蓝人。")},
        {"satan",new Trigger("阴间／撒但","妈心后跳活板门到阴间，击败撒但","妈心／它还活着战后跳活板门到阴间，击败撒但。底片未解锁时先累计5次撒但；它还活着未解锁时活板门可能需借恶魔房出口。")},
        {"lamb",new Trigger("黑暗层／羔羊","妈腿拿底片，妈心跳坑，摸大箱子进黑暗层","先累计击败5次撒但解锁底片。妈腿战后拿底片→妈心后跳活板门到阴间→击败撒但后携底片触碰大箱子进入黑暗层→击败羔羊。")},
        {"mega_satan",new Trigger("金门／超撒","炸天使像凑两片钥匙，终层起点上方开金门","先击败1次蓝人或羔羊解锁天使像。炸天使房雕像并击败天使，或献祭第9／11刺凑齐两片钥匙；持全家福／底片到宝箱层／黑暗层，起点正上方开金门。爸爸的钥匙等特殊开门手段另计。")},
        {"hush",new Trigger("蓝子宫／死寂","累计10次妈心后，30分钟内打完妈心进蓝洞","累计击败10次妈心解锁蓝子宫。30:00前击败子宫Ⅱ妈心／它还活着，进入蓝色入口到蓝子宫，击败死寂。虚空未解锁时先完成死寂首杀，不把虚空当作已开放目标。")},
        // Repentance+ v1.9.7.9 official patch: Mother can open the Void after a prior Mother clear.
        {"delirium",new Trigger("虚空／百变怪","先击败1次死寂解锁虚空，再找虚空传送门","先击败1次死寂解锁虚空区域。已解锁后，死寂战后右上方入口必通虚空；也可争取超撒50%、蓝人／羔羊20%、以撒／撒但15%的传送门。忏悔+中已完成过母亲首杀后，再次击败母亲可开启虚空门；原版忏悔无此常规入口。特殊规则和Mod可能改变入口。")},
        {"mother",new Trigger("母亲支线／见证者","1钥匙拿刀柄→2炸弹矿洞拿刀尖→2心进陵墓","先击败3次死寂解锁秘密出口。1把钥匙进入下水道／污水井；Ⅱ层碰白火变灵魂，进镜面宝箱房拿刀柄。2枚炸弹开矿洞／灰坑门；Ⅱ层按3个黄按钮坐矿车，追逐段拿刀尖。花2心进陵墓／炼狱，妈腿后用完整小刀开肉门，击败陵墓妈心后进尸宫挑战母亲；特殊血量角色需核对实际代价。")},
        {"beast",new Trigger("回家／祸兽","深牢Ⅱ炸X头骨留愚者，妈腿取照片后传回开光门","先击败1次母亲解锁奇怪的门。走主线至深牢Ⅱ，炸带X头骨取得并保留愚者牌；妈腿后拿全家福／底片，用愚者传回起点，消耗照片开光门。取得爸爸的便条开始回溯到家，击败教条后挑战祸兽。")},
        {"greed",new Trigger("贪婪","选人界面选贪婪，通关后留钱捐贪婪机","选人界面选择贪婪，击败超级贪婪王后留钱捐贪婪机。累计500币解锁贪婪+；贪婪普通标记不要求先解锁贪婪+。")},
        {"greedier",new Trigger("贪婪+","贪婪机累计捐500币后，在选人界面选贪婪+","贪婪捐款机累计捐500币解锁贪婪+，在选人界面切到贪婪+并通关，击败超级贪婪王第二阶段取得困难贪婪印记。")},
        {"tainted",new Trigger("里角色解锁","Boss／宝箱房丢饰品，回溯取裂开钥匙开家层左红门","先解锁奇怪的门并走回家线。在Boss房或宝箱房丢任意饰品，回溯时拾取变成的裂开的钥匙（红钥匙碎片）；首次到家可开妈妈卧室大箱子取得红钥匙。在家层走廊左侧红门轮廓开门，触碰里面的对应里角色；随后仍可继续打教条／祸兽。")}
    };
    public static bool SameTrigger(string first,string second)
    {return !String.IsNullOrWhiteSpace(first)&&String.Equals(RouteUnlocks.CleanClause(first),RouteUnlocks.CleanClause(second),StringComparison.Ordinal);}
    public static string Name(string target){Trigger t;return Triggers.TryGetValue(target??"",out t)?t.Name:"当前目标";}
    public static string Short(string target){Trigger t;return Triggers.TryGetValue(target??"",out t)?t.Short:"";}
    public static string Full(string target){Trigger t;return Triggers.TryGetValue(target??"",out t)?t.Full:"";}
    public static string Brief(SaveState save,string target)
    {
        string text=Short(target);
        if(RouteUnlocks.Available(save,target)==true)
        {
            if(target=="hush")return "30分钟内打完妈心进蓝洞，挑战死寂";
            if(target=="greedier")return "选人界面切贪婪+并通关，取得困难贪婪印记";
            if(target=="delirium")return "击败死寂进虚空门，或留意其他终点传送门";
        }
        else if(target=="greedier")text+="；可先打普通贪婪攒500币并补普通贪婪印记";
        return text;
    }
    public static string Describe(SaveState save,string target,bool full=false)
    {
        string text=full?Full(target):Brief(save,target);
        if(RouteUnlocks.Available(save,target)==true)
        {
            if(full&&target=="hush")text=text.Substring(text.IndexOf('。')+1);
            if(full&&target=="greedier")text=text.Substring(text.IndexOf('，')+1);
            if(full&&(target=="blue_baby"||target=="lamb"||target=="delirium"||target=="mother"))text=text.Substring(text.IndexOf('。')+1);
        }
        else if(full&&target=="greedier")text+="；可先打普通贪婪攒500币并补普通贪婪印记";
        string key=target=="mega_satan"?"angels":target=="beast"||target=="tainted"?"strange_door":"";
        if(full&&key.Length>0&&RouteUnlocks.StatusOf(save,key)==true)
        {int first=text.IndexOf('。');if(first>=0)text=text.Substring(first+1);}
        return Name(target)+" ["+RouteUnlocks.StateText(save,target)+"] · "+text;
    }
    public static string RouteTarget(int route,CollectionRoute plan=null)
    {
        switch(route){case 0:return plan!=null&&!plan.Marks.Contains(4)?"isaac":"blue_baby";case 1:return plan!=null&&!plan.Marks.Contains(5)?"satan":"lamb";case 2:return plan!=null&&!plan.Marks.Contains(9)?"hush":"delirium";case 3:return "mother";case 4:return "beast";case 5:return "greedier";default:return "";}
    }
    public static string RouteDetails(int route,SaveState save)
    {
        string[][] targets={new[]{"boss_rush","isaac","blue_baby","mega_satan","hush","delirium"},new[]{"boss_rush","satan","lamb","mega_satan","hush","delirium"},new[]{"hush","delirium"},new[]{"mother"},new[]{"beast","tainted"},new[]{"greed","greedier"}};
        return route<0||route>=targets.Length?"":String.Join("\r\n\r\n",targets[route].Select(t=>Describe(save,t,true)));
    }
    public static string Next(string target,RunState run,RoomSnapshot room,LiveGoalTelemetry live,SaveState save,IsaacEdition edition=IsaacEdition.Unknown)
    {
        if(run==null||run.Challenge!=0||run.Players!=1||String.IsNullOrEmpty(target))return "";
        string warning=RouteUnlocks.Warning(save,target);if(warning.Length>0)return warning;
        bool greed=target=="greed"||target=="greedier";
        if(run.IsGreed!=greed)return run.IsGreed?"本局为贪婪，主线路线请下局选择普通或困难":"此目标需下局在选人界面切换贪婪模式";
        if(greed)return target=="greedier"&&run.Difficulty!=3?"本局是普通贪婪，困难印记需下局切贪婪+":"击败贪婪终点首领，留钱捐币推进500币前置";
        int stage=RunFloorProgress.EffectiveStage(run),phase=room==null?0:room.Phase;bool alt=run.StageType==4||run.StageType==5;
        int[] held=live!=null&&live.Held!=null?live.Held:room!=null&&room.Owned!=null?room.Owned:new int[0];
        if(target=="mom")return "推进到深牢Ⅱ击败妈腿，首胜开启子宫主线";
        if(target=="mother")
        {
            if(stage<=2&&!held.Contains(626))return stage==2&&alt?"下水道Ⅱ碰白火变魂，进镜面宝箱房拿刀柄":"先留1把钥匙进下水道，Ⅱ层白火进镜拿刀柄";
            if(stage<=4&&!held.Contains(627))return stage==4&&alt?"矿洞Ⅱ按3个黄钮坐矿车，完成追逐拿刀尖":"先留2枚炸弹进矿洞，Ⅱ层开矿车拿刀尖";
            if(stage<=4)return "刀片已齐，预留2心开陵墓门，低血先补给";
            if(stage<=6)return alt?"陵墓妈腿后用小刀开肉门，打妈心再进尸宫":"母亲需替代层，核对入口与两块刀片是否遗漏";
            return "进入尸宫后推进Ⅱ层，补好血再挑战母亲";
        }
        if(target=="beast"||target=="tainted")
        {
            if(stage==13)return target=="tainted"?"用裂开的钥匙或红钥匙开家层左侧红门，触碰里角色":"到家先补齐里角色解锁，再打教条与祸兽";
            if(phase==2)return "回溯取回裂开的钥匙，到家左侧走廊开红门";
            if(phase==1)return "取得爸爸的便条开始回溯，沿途取回钥匙碎片";
            if(stage==6)return "炸X头骨留愚者，妈腿拿照片后传回起点开光门";
            return "Boss房或宝箱房先丢饰品，回溯取裂开的钥匙";
        }
        if(target=="boss_rush")return run.Seconds>=1200?"已过20分钟常规门槛，替代层或特殊开门另计":"20分钟内打完深牢Ⅱ妈腿，进战后墙洞打车轮战";
        if(target=="hush")return stage==9?"在蓝子宫击败死寂，首杀解虚空，三杀开母亲线":run.Seconds>=1800?"已过蓝子宫30分钟常规门槛，特殊开门另计":"30分钟内打完子宫Ⅱ妈心，进蓝洞挑战死寂";
        if(target=="delirium")
        {
            if(stage==12)return "已到虚空，沿房间雷达找百变怪并保留补给";
            if(stage==13)return "当前已到家，虚空目标请下局按入口前置规划";
            if(alt&&stage>=7)return (edition==IsaacEdition.Plus10||edition==IsaacEdition.Plus13)&&save!=null&&Enumerable.Range(0,34).Any(c=>save.Mark(c,10)>0)?"忏悔+母亲已有首杀，战后虚空入口必开":"当前在尸宫，先完成母亲；虚空入口需核对版本前置";
            if(stage==9)return "击败死寂，进入战后右上方的虚空入口";
            if(stage<=8&&run.Seconds<1800&&RouteUnlocks.CanTarget(save,"hush"))return "30分钟内进蓝子宫，死寂战后虚空入口必开";
            return RouteUnlocks.CanTarget(save,"mega_satan")?"错过蓝子宫可拼超撒50%，蓝人或羔羊20%":"改走已开放教堂或阴间，终点留意虚空传送门";
        }
        if(target=="moms_heart")return stage<=6?"击败妈腿进子宫，累积妈心10／11次开后续入口":"子宫Ⅱ击败妈心，先完成此项以解锁后续路线";
        bool down=target=="satan"||target=="lamb"||target=="mega_satan"&&(stage>=10?run.StageType==0:held.Contains(328)&&!held.Contains(327)||!RouteUnlocks.CanTarget(save,"blue_baby"));
        bool end=target=="blue_baby"||target=="lamb"||target=="mega_satan";
        if(stage<=6)return end?(down?"妈腿后拿底片，妈心后跳坑进阴间":"妈腿后拿全家福，妈心后进光柱去大教堂"):(down?"击败妈腿进子宫，妈心战后跳活板门去阴间":"击败妈腿进子宫，妈心战后进光柱去大教堂");
        if(stage<=9)return down?(end?"妈心后跳坑进阴间，携底片摸大箱子进黑暗层":"妈心后跳活板门进阴间，击败撒但累计5次"):(end?"妈心后进光柱到教堂，携全家福摸箱进宝箱层":"妈心后进光柱到大教堂，击败以撒累计5次");
        if(stage==10)return end?(down?"击败撒但后携底片摸大箱子，进入黑暗层":"击败以撒后携全家福摸大箱子，进入宝箱层"):(down?"击败撒但，通关后核对底片的全局解锁状态":"击败以撒，通关后核对全家福的全局解锁状态");
        return target=="mega_satan"?"两片钥匙开起点正上方金门，挑战超级撒但":down?"推进黑暗层羔羊，离层前先核对目标":"推进宝箱层蓝人，离层前先核对目标";
    }
}
