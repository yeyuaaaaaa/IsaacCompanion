using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal sealed partial class PanelWindow
{
    readonly Label compactRouteTrigger=new Label();
    string TrackedEntranceTarget()
    {
        var plan=TrackedRoutePlan();
        return plan==null?RouteUnlocks.Target(LiveTrackedRequirement()):plan.Index==2?"hush":plan.Target;
    }
    string TrackedEntranceWarning(){return RouteUnlocks.Warning(save,TrackedEntranceTarget());}
    string TrackedRouteAction()
    {
        var goal=LiveTrackedRequirement();var plan=TrackedRoutePlan();
        string target=plan==null?RouteUnlocks.Target(goal):plan.Target;
        if(run!=null&&trackedCharacter>=0&&run.Character!=CompletionMarks.CharacterKey(trackedCharacter))return "当前角色与追踪目标不同，请核对角色后推进";
        return RouteTriggerGuide.Next(target,run,ActiveRoom(),liveGoalTelemetry,save,Edition);
    }
    void MountCompactRouteTrigger(TableLayoutPanel direction)
    {
        direction.RowCount=4;direction.RowStyles.Add(new RowStyle(SizeType.Absolute));
        direction.SetCellPosition(compactTracker,new TableLayoutPanelCellPosition(0,3));
        ConfigureCompactLabel(compactRouteTrigger);compactRouteTrigger.ForeColor=Color.FromArgb(179,150,114);
        compactRouteTrigger.AutoEllipsis=true;compactRouteTrigger.AccessibleName="开局路线的触发条件与入口状态";
        direction.Controls.Add(compactRouteTrigger,0,2);
    }
    string OpeningTriggerTarget(CollectionRoute plan)
    {
        var goal=LiveTrackedRequirement();var recommendation=goal==null&&plan==null?OpeningRecommendation():null;
        if(recommendation!=null){goal=recommendation.PrerequisiteGoal;plan=goal==null?recommendation.Route:null;}
        return plan==null?RouteUnlocks.Target(goal):plan.Target;
    }
    void RefreshCompactRouteTrigger(CollectionRoute plan)
    {
        string target="";string text="";
        if(WaitingForSingleRun)
        {
            target=OpeningTriggerTarget(plan);
            string brief=RouteTriggerGuide.Brief(save,target);
            if(brief.Length>0)text="触发："+brief;
            if(save==null||RouteUnlocks.Available(save,target)==null)text=(text.Length==0?"":text+" · ")+"未读到解锁状态";
        }
        compactRouteTrigger.Text=text;
        compactTips.SetToolTip(compactRouteTrigger,target.Length==0?text:RouteTriggerGuide.Describe(save,target,true));
    }
}
