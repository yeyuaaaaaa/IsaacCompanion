using System;

internal static class RunFloorProgress
{
    public static bool IsXL(RunState run){return run!=null&&!run.IsGreed&&run.Stage>=1&&run.Stage<=8&&run.Curses>=0&&(run.Curses&2)!=0;}
    public static int EffectiveStage(RunState run)
    {return run==null?0:IsXL(run)&&run.Stage%2==1?run.Stage+1:run.Stage;}
}

internal static class RunDeadlineGuide
{
    public static string Describe(RunState run,SaveState save,string target,LiveGoalTelemetry live,RunConditions conditions,int phase=0)
    {
        if(run==null||run.IsGreed||run.Challenge!=0||run.Players!=1||phase>0||conditions!=null&&conditions.Ineligible)return "";
        int stage=RunFloorProgress.EffectiveStage(run),seconds=run.Seconds;if(stage<1)return "";
        bool rush=(target=="boss_rush"||PracticeTelemetry.MissingMark(save,run,3))&&RouteUnlocks.CanTarget(save,"boss_rush")&&(live==null||!live.Beat("rush"));
        bool hush=(target=="hush"||target=="delirium"||PracticeTelemetry.MissingMark(save,run,8))&&RouteUnlocks.StatusOf(save,"blue_womb")==true&&(live==null||!live.Beat("hush"));
        if(rush&&stage<=6&&seconds<1200)return "车轮战关门 "+RunState.Clock(Math.Max(0,1200-seconds));
        if(hush&&stage<=8&&seconds<1800)return "蓝子宫关门 "+RunState.Clock(Math.Max(0,1800-seconds));
        return "";
    }
}
