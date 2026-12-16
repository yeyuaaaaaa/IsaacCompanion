using System;
using System.Collections.Generic;

internal sealed class RunConditions
{
    public bool? CustomRun;
    public int VictoryLap=-1;
    public bool Ineligible {get{return CustomRun==true||VictoryLap>0;}}
    public static RunConditions Read(IDictionary<string,string> data)
    {
        string custom=BridgeFields.Get(data,"customRun");int lap=BridgeFields.Number(data,"victoryLap",-1);
        return new RunConditions{CustomRun=custom=="1"?true:custom=="0"?(bool?)false:null,VictoryLap=lap>=0&&lap<=9999?lap:-1};
    }
}
internal static class RunSafetyRules
{
    public const string BeginnerWarning="首胜妈腿前开启任意Mod会禁用成就，请先在游戏内关闭Mod击败1次妈腿后再启用桥接";
    public static string Warning(SaveState save,bool bridgePresent,RunState run,bool hardTarget,RunConditions conditions,Catalog catalog=null)
    {
        if(bridgePresent&&RouteUnlocks.StatusOf(save,"womb",catalog)==false)return BeginnerWarning;
        if(run==null)return "";
        if(run.Challenge!=0)return "挑战模式不计常规角色印记，请按挑战目标通关";
        if(conditions!=null&&conditions.VictoryLap>0)return "胜利巡游不计常规角色印记与成就，请新开一局";
        if(conditions!=null&&conditions.CustomRun==true)return "自定义种子局不计常规角色印记与成就，请新开随机局";
        if(hardTarget&&!run.Hard)return run.IsGreed?"当前普通贪婪不计困难印记，请改选贪婪+":"当前为普通难度，不计困难印记，请新开困难局";
        return "";
    }
}
