using System;
using System.Linq;

internal sealed partial class PanelWindow
{
    string runCharacterNotice="";
    DateTime runCharacterNoticeUntil;
    bool trackingSlotPending;
    void ObserveLiveRun(RunState next)
    {
        var previous=run;
        if(next!=null&&previous!=null&&next.Stage==previous.Stage&&next.StageType==previous.StageType)next.Curses=previous.Curses;
        else if(previous!=null)ClearRoomIntel();
        run=next;
        if(next==null||previous==null||readingInitialLog||!linked||!bridgeRunActive||next.Players!=1||previous.Player==next.Player||previous.Character==next.Character)return;
        ClearRoomIntel();
        runCharacterNotice="当前角色已变更为【"+next.Display+"】，后续印记将计入该角色";
        runCharacterNoticeUntil=DateTime.UtcNow.AddSeconds(14);
        int character=OverlayRunHints.CharacterIndex(next);
        if(character>=0){RebindCharacterTarget(character);postItCharacter.SelectedIndex=character;routeCharacter.SelectedIndex=0;}
        RefreshPostIt();ShowMarks();RefreshMissingMarkTargets();RefreshPlanner();
        NotifyCompanionState();PostActionFeedback(runCharacterNotice);
    }
    void RebindCharacterTarget(int character)
    {
        if(trackingSlotPending||SaveSelectionPending)return;
        bool wasApplying=applyingAutomaticGoal,wasAutomatic=automaticTrackingGoal;
        applyingAutomaticGoal=true;
        try
        {
            if(trackedRoute>=0){trackedCharacter=character;return;}
            var goal=LiveTrackedRequirement();
            if(goal==null||String.IsNullOrEmpty(goal.Character))return;
            if(goal.Type!="character_completion"&&goal.Type!="route_prerequisite")return;
            int mark=trackedMark>=0?trackedMark:Array.IndexOf(CompletionMarks.Targets,goal.Target);
            bool hard=trackedMark>=0?trackedMarkHard:(goal.OriginalRule??"").IndexOf("hard",StringComparison.OrdinalIgnoreCase)>=0;
            trackedGoal=null;trackedMark=trackedRoute=trackedCharacter=-1;
            automaticTrackingAssigned=automaticTrackingGoal=false;
            if(mark>=0&&save!=null&&save.Mark(character,mark).HasValue&&save.Mark(character,mark)<(hard?2:1))
                SetCompletionMarkTarget(character,mark,hard,wasAutomatic);
            else if(goal.Type=="route_prerequisite")
            {var prerequisite=RouteUnlocks.PrerequisiteForCharacter(catalog,save,character,hard);if(prerequisite!=null){SetTrackedGoal(prerequisite);trackedCharacter=character;}}
            automaticTrackingAssigned=automaticTrackingGoal=wasAutomatic&&trackedGoal!=null;
        }
        finally{applyingAutomaticGoal=wasApplying;}
    }
    void ResetTrackingForSlot()
    {
        trackedGoal=null;trackedMark=trackedRoute=trackedCharacter=-1;
        automaticTrackingManual=automaticTrackingAssigned=automaticTrackingGoal=false;
        automaticTrackingObservedSave=null;automaticTrackingSavePath="";trackingSlotPending=true;
        runCharacterNotice="";runCharacterNoticeUntil=DateTime.MinValue;ClearTrackingCompletionNotice();
        if(fullLayout!=null)NotifyCompanionState();
    }
}
