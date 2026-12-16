using System;
using System.Linq;

internal sealed class PrerequisiteProgression
{
    public int Character=-1,Mark=-1;
    public bool Hard;
    public Entry Goal;
    public NextRunAdvisor Recommendation;
    public static PrerequisiteProgression Evaluate(Catalog catalog,SaveState save,Entry tracked,RunState run)
    {
        if(save==null||tracked==null||tracked.Type!="route_prerequisite")return null;
        var milestone=RouteUnlocks.Find(tracked.Id,catalog);
        if(milestone==null||save.Unlocked(milestone.Achievement)!=true)return null;
        return AfterCompletion(catalog,save,run);
    }
    public static PrerequisiteProgression AfterCompletion(Catalog catalog,SaveState save,RunState run)
    {
        var next=new PrerequisiteProgression();
        if(run==null)
        {
            var priority=UnlockPriorityPlanner.Build(catalog,save).FirstOrDefault();
            if(priority!=null){next.Goal=priority.Goal;next.Character=priority.Character;}
            else next.Recommendation=NextRunAdvisor.Recommend(catalog,save);
            return next;
        }
        if(run.Players!=1||run.Challenge!=0)return next;
        next.Character=OverlayRunHints.CharacterIndex(run);next.Hard=run.Hard;
        if(next.Character<0)return next;
        next.Mark=AutomaticMarkChoice.Select(catalog,save,run);
        if(next.Mark<0&&!run.IsGreed)next.Goal=RouteUnlocks.PrerequisiteForCharacter(catalog,save,next.Character,run.Hard);
        return next;
    }
}

// Read the same one-based achievement definitions and collection/mark sections as the gallery.
internal static class TrackedGoalCompletion
{
    public static bool Complete(Catalog catalog,SaveState save,Entry goal,int character=-1,int mark=-1,bool hard=true)
    {
        if(catalog==null||save==null||goal==null||goal.IsMod)return false;
        if(goal.Item)
            return goal.ObjectKind==0&&catalog.Items.Any(item=>item.Id==goal.Id)&&save.Collected(goal.Id)==true;
        Entry definition;
        if(goal.Id>0)
            return catalog.ByAchievement.TryGetValue(goal.Id,out definition)&&save.Unlocked(definition)==true;
        if(goal.Type!="character_completion")return false;
        if(character<0)character=Array.FindIndex(Enumerable.Range(0,CompletionMarks.CharacterCount).Select(CompletionMarks.CharacterKey).ToArray(),key=>key==RunState.NormalizeCharacter(goal.Character));
        if(mark<0)
        {
            mark=Array.IndexOf(CompletionMarks.Targets,goal.Target=="greedier"?"greed":goal.Target);
            string rule=goal.OriginalRule??"";
            hard=rule.IndexOf("hard",StringComparison.OrdinalIgnoreCase)>=0||rule.IndexOf("Greedier",StringComparison.OrdinalIgnoreCase)>=0||goal.Target=="greedier";
        }
        if(character<0||character>=CompletionMarks.CharacterCount||mark<0||mark>=CompletionMarks.MarkCount)return false;
        int? value=save.Mark(character,mark);
        return value.HasValue&&value.Value>=(hard?2:1);
    }
    public static bool CompleteRoute(CollectionRoute route,SaveState save)
    {return save!=null&&route!=null&&route.CanRecommend(save)&&route.Marks.Length>0&&route.Known&&route.Missing.Length==0&&route.Unlocks.Length==0;}
}
