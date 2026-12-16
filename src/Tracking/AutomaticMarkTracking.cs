using System;
using System.Linq;

internal static class AutomaticMarkChoice
{
    static readonly int[] Order={0,2,1,5,4,3,8,6,10,11,9};
    public static int Select(Catalog catalog,SaveState save,RunState run)
    {
        int character=OverlayRunHints.CharacterIndex(run);
        if(save==null||run==null||character<0||run.Players!=1||run.Challenge!=0)return -1;
        int threshold=run.Hard?2:1;
        Func<int,bool> missing=m=>save.Mark(character,m).HasValue&&save.Mark(character,m)<threshold;
        if(run.IsGreed)return missing(7)&&RouteUnlocks.CanMark(save,7,run.Hard,catalog)?7:-1;
        if(RouteUnlocks.EarlyPrerequisite(catalog,save,character,run.Hard)!=null)return -1;
        foreach(var pick in UnlockPriorityPlanner.All(catalog,save).Where(p=>p.Character==character&&!p.Unlocked&&p.Available))
        {int mark=Array.IndexOf(CompletionMarks.Targets,pick.Goal.Target);if(mark>=0&&mark!=7&&missing(mark)&&RouteUnlocks.CanMark(save,mark,run.Hard,catalog))return mark;}
        return Order.Where(m=>missing(m)&&RouteUnlocks.CanMark(save,m,run.Hard,catalog)).DefaultIfEmpty(-1).First();
    }
}
internal sealed partial class PanelWindow
{
    string automaticTrackingRun="",automaticTrackingSavePath="";
    SaveState automaticTrackingObservedSave;
    bool automaticTrackingAssigned,automaticTrackingManual,applyingAutomaticGoal,automaticTrackingGoal,automaticTrackingAwaitingKey,automaticTrackingManualBeforeKey;
    bool trackedMarkHard=true;
    void MarkTrackingManual()
    {
        if(applyingAutomaticGoal)return;
        automaticTrackingGoal=false;
        if(run!=null||bridgeRunActive)
        {automaticTrackingManual=true;if(automaticTrackingAwaitingKey)automaticTrackingManualBeforeKey=true;}
    }
    void StartAutomaticTrackingRun()
    {
        automaticTrackingAwaitingKey=true;automaticTrackingManualBeforeKey=false;
    }
    void ObserveAutomaticTrackingRun(string key,bool continuing=false)
    {
        if(String.IsNullOrEmpty(key)||key==automaticTrackingRun)return;
        bool hadRun=automaticTrackingRun.Length>0;
        bool resume=continuing&&hadRun;
        automaticTrackingRun=key;
        if(!resume)
        {
            automaticTrackingManual=automaticTrackingAwaitingKey?automaticTrackingManualBeforeKey:!hadRun&&automaticTrackingManual;
            automaticTrackingAssigned=false;
            if(automaticTrackingGoal){trackedGoal=null;trackedMark=-1;trackedRoute=trackedCharacter=-1;automaticTrackingGoal=false;NotifyCompanionState();}
        }
        automaticTrackingAwaitingKey=false;automaticTrackingManualBeforeKey=false;
    }
    void TryAutoTrackCurrentMark()
    {
        bool slotChanged=!String.Equals(automaticTrackingSavePath,currentSave??"",StringComparison.OrdinalIgnoreCase);
        if(automaticTrackingObservedSave!=save||slotChanged)
        {
            automaticTrackingObservedSave=save;automaticTrackingSavePath=currentSave??"";
            if(!automaticTrackingManual&&automaticTrackingGoal&&(slotChanged||!RouteUnlocks.CanGoal(save,LiveTrackedRequirement())))
            {trackedGoal=null;trackedMark=-1;trackedRoute=trackedCharacter=-1;automaticTrackingAssigned=automaticTrackingGoal=false;NotifyCompanionState();}
        }
        if(trackingSlotPending||SaveSelectionPending||runConditions.Ineligible||!MutationAllowed||automaticTrackingRun.Length==0||automaticTrackingManual||automaticTrackingAssigned||trackedGoal!=null||trackedRoute>=0||run==null||run.Players!=1||run.Challenge!=0)return;
        int mark=AutomaticMarkChoice.Select(catalog,save,run);
        Entry prerequisite=mark<0&&!run.IsGreed?RouteUnlocks.PrerequisiteForCharacter(catalog,save,OverlayRunHints.CharacterIndex(run),run.Hard):null;
        if(mark<0&&prerequisite==null)return;
        applyingAutomaticGoal=true;
        try
        {
            if(prerequisite==null)SetCompletionMarkTarget(OverlayRunHints.CharacterIndex(run),mark,run.Hard,true);
            else { prerequisite.Chinese="自动 · "+prerequisite.Display;SetTrackedGoal(prerequisite);trackedCharacter=OverlayRunHints.CharacterIndex(run);NotifyCompanionState();PostActionFeedback("已自动追踪前置："+prerequisite.Rule); }
            automaticTrackingAssigned=true;automaticTrackingGoal=true;
        }
        finally{applyingAutomaticGoal=false;}
    }
    void SetCompletionMarkTarget(int character,int mark,bool hard,bool automatic)
    {
        int threshold=hard?2:1;
        if(character<0||character>=CompletionMarks.CharacterCount||mark<0||mark>=CompletionMarks.MarkCount||save==null||!save.Mark(character,mark).HasValue||save.Mark(character,mark)>=threshold)return;
        string mode=mark==7?(hard?"贪婪+":"贪婪"):(hard?"困难":"普通");
        if(!SetTrackedGoal(new Entry{Id=0,Chinese=(automatic?"自动 · ":"")+CompletionMarks.CharacterName(character)+" · "+CompletionMarks.Names[mark]+"（"+mode+"）",Name="Completion target",Rule="用该角色在"+mode+"模式完成此印记。",OriginalRule=hard?"hard mode":"normal mode",Type="character_completion",Character=CompletionMarks.CharacterKey(character),Target=CompletionMarks.Targets[mark],Reward=""}))return;
        trackedCharacter=character;trackedMark=mark;trackedMarkHard=hard;
        NotifyCompanionState();PostActionFeedback((automatic?"已自动追踪：":"已锁定目标：")+trackedGoal.Display);
    }
}
