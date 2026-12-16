using System;
using System.Collections.Generic;
using System.Linq;

internal static class RouteUnlocks
{
    internal sealed class Milestone
    {
        public readonly string Key,Name,Target;
        public readonly Entry Achievement;
        readonly string fallbackRequirement;
        public int Id {get{return Achievement==null?0:Achievement.Id;}}
        public string Requirement {get{return CleanClause(Achievement!=null&&!String.IsNullOrEmpty(Achievement.Rule)?Achievement.Rule:fallbackRequirement);}}
        public Milestone(string key,Entry achievement,string name,string requirement,string target){Key=key;Achievement=achievement;Name=name;fallbackRequirement=requirement;Target=target;}
    }
    public static string CleanClause(string text){return (text??"").Trim().TrimEnd('。','.','；',';',' ','\t','\r','\n');}
    static string Clauses(params string[] values){return String.Join("；",values.Select(CleanClause).Where(s=>s.Length>0).Distinct());}
    static Catalog Source(Catalog catalog){return catalog??Catalog.Installed;}
    public static Milestone[] Milestones {get{return Catalog.Installed.Milestones.Values;}}
    public static Milestone Definition(string key,Catalog catalog=null){return Source(catalog).Milestones.Get(key);}
    public static bool? Status(SaveState save,int id,Catalog catalog=null)
    {Entry definition;return save!=null&&Source(catalog).ByAchievement.TryGetValue(id,out definition)?save.Unlocked(definition):null;}
    public static bool? StatusOf(SaveState save,string key,Catalog catalog=null)
    {var definition=Definition(key,catalog);return save==null||definition==null?null:save.Unlocked(definition.Achievement);}
    public static Milestone Find(int id,Catalog catalog=null){return Source(catalog).Milestones.Values.FirstOrDefault(g=>g.Id>0&&g.Id==id);}
    public static string GateKey(string target)
    {
        switch(target){case "moms_heart":case "boss_rush":return "womb";case "isaac":case "satan":return "it_lives";case "hush":return "blue_womb";case "blue_baby":return "polaroid";case "lamb":return "negative";case "mega_satan":return "angels";case "delirium":return "void";case "mother":return "secret_exit";case "beast":case "tainted":return "strange_door";case "greedier":return "greedier";case "planetarium":return "planetarium";default:return "";}
    }
    public static int GateFor(string target,Catalog catalog=null){var definition=Definition(GateKey(target),catalog);return definition==null?0:definition.Id;}
    public static string Target(Entry goal,Catalog catalog=null)
    {
        if(goal==null)return "";
        if(Source(catalog).Characters.TaintedBase(goal)>=0)return "tainted";
        if(goal.Target=="greed"&&((goal.OriginalRule??"").IndexOf("Greedier",StringComparison.OrdinalIgnoreCase)>=0||goal.OriginalRule=="hard mode"))return "greedier";
        if(!String.IsNullOrEmpty(goal.Target))return goal.Target;
        var milestone=Find(goal.Id,catalog);return milestone==null?"":milestone.Target;
    }
    static bool? And(params bool?[] values){return values.Any(v=>v==false)?false:values.Any(v=>!v.HasValue)?(bool?)null:true;}
    static bool? Or(params bool?[] values){return values.Any(v=>v==true)?true:values.Any(v=>!v.HasValue)?(bool?)null:false;}
    static bool NormalRoute(string target)
    {return new[]{"moms_heart","boss_rush","isaac","satan","blue_baby","lamb","mega_satan","hush","delirium","mother","beast","tainted"}.Contains(target);}
    static bool? Photograph(SaveState save,Catalog catalog){return Or(StatusOf(save,"polaroid",catalog),StatusOf(save,"negative",catalog));}
    public static bool? Available(SaveState save,string target,Catalog catalog=null)
    {
        string key=GateKey(target);if(key.Length==0)return true;
        bool? state=StatusOf(save,key,catalog);
        if(target=="blue_baby"||target=="lamb")state=And(state,StatusOf(save,"it_lives",catalog));
        if(target=="mega_satan"||target=="beast"||target=="tainted")state=And(state,Photograph(save,catalog));
        return NormalRoute(target)?And(state,StatusOf(save,"womb",catalog)):state;
    }
    public static bool CanTarget(SaveState save,string target,Catalog catalog=null){return Available(save,target,catalog)!=false;}
    public static bool CanGoal(SaveState save,Entry goal,Catalog catalog=null){return CanTarget(save,Target(goal,catalog),catalog);}
    public static string MarkTarget(int mark,bool hard=true){return mark==7&&hard?"greedier":mark>=0&&mark<CompletionMarks.MarkCount?CompletionMarks.Targets[mark]:"";}
    public static bool CanMark(SaveState save,int mark,bool hard=true,Catalog catalog=null){return CanTarget(save,MarkTarget(mark,hard),catalog);}
    public static string Requirement(SaveState save,string target,Catalog catalog=null)
    {
        if(NormalRoute(target)&&StatusOf(save,"womb",catalog)==false)return "先用以撒击败1次妈腿，解锁子宫主线";
        bool noPhoto=Photograph(save,catalog)==false;
        if(target=="mega_satan")
        {
            bool? angels=StatusOf(save,"angels",catalog);
            return Clauses(angels==true?noPhoto?"天使像已解锁，常规进宝箱/黑暗层需先解锁全家福或底片":"":"需先击败???或羔羊1次",angels!=true&&noPhoto?"常规进宝箱/黑暗层还需先解锁全家福或底片":"");
        }
        if(target=="beast"||target=="tainted")
        {
            bool? door=StatusOf(save,"strange_door",catalog);
            return Clauses(door==true?noPhoto?"奇怪的门已解锁，开光门仍需先解锁全家福或底片":"":"需先击败母亲1次，解锁奇怪的门",door!=true&&noPhoto?"开光门还需先解锁全家福或底片":"");
        }
        if(target=="isaac"||target=="satan")return "需累计11次妈心，此前仅能靠天使/恶魔房提前进入";
        var gate=Definition(GateKey(target),catalog);string text=gate==null?"无需上述全局入口前置":gate.Requirement;
        if((target=="blue_baby"||target=="lamb")&&StatusOf(save,"it_lives",catalog)!=true)
            text=Clauses("稳定光柱/活板门需累计11次妈心",StatusOf(save,GateKey(target),catalog)==true?"":text);
        return CleanClause(text);
    }
    public static string StateText(SaveState save,string target,Catalog catalog=null)
    {
        bool? value=Available(save,target,catalog);
        if(!value.HasValue||save==null)return "未读到解锁状态（保守放行）";
        if(value.Value)return "已解锁";
        string prefix=(target=="isaac"||target=="satan")?"未解锁稳定入口：":"未解锁：";
        if((target=="mega_satan"&&StatusOf(save,"angels",catalog)==true||((target=="beast"||target=="tainted")&&StatusOf(save,"strange_door",catalog)==true))&&Photograph(save,catalog)==false)
            prefix="未解锁常规入口：";
        return prefix+Requirement(save,target,catalog);
    }
    public static string Warning(SaveState save,string target,Catalog catalog=null)
    {return Available(save,target,catalog)==false?"当前存档尚未解锁该入口，需先完成前置条件："+Requirement(save,target,catalog):"";}
    public static string Summary(SaveState save,Catalog catalog=null)
    {
        var source=Source(catalog);string summary=String.Join("\r\n",source.Milestones.Values.Select(g=>(g.Achievement==null?g.Name:g.Achievement.Display)+" ["+(save==null||!save.Unlocked(g.Achievement).HasValue?"未读到解锁状态":save.Unlocked(g.Achievement)==true?"已解锁":"未解锁")+"] · "+g.Requirement));
        string cross=source.Milestones.CrossCheck(save);return summary+(cross.Length>0?"\r\n"+cross:"");
    }
    static Entry Goal(Milestone next,int character,string target=null)
    {
        if(next==null||next.Achievement==null)return null;target=target??next.Target;
        return new Entry{Id=next.Id,Chinese="前置 · "+next.Achievement.Display,Name=next.Achievement.Name,
            Rule=next.Key=="womb"?"先用以撒击败1次妈腿，解锁子宫主线，再规划车轮战与终局路线。":(next.Key=="it_lives"?"先刷妈心凑满10/11次，解锁蓝子宫与永久教堂/阴间。":"先完成此项以解锁后续路线：")+next.Requirement+"。累计次数未读取时不猜测剩余次数。",
            OriginalRule=target=="greed"?"normal mode":"route prerequisite",Type="route_prerequisite",Character=character>=0?CompletionMarks.CharacterKey(character):"",Target=target,Reward=""};
    }
    public static Entry EarlyPrerequisite(Catalog catalog,SaveState save,int character,bool hard=true)
    {
        if(save==null||character<0||character>=CompletionMarks.CharacterCount)return null;
        if(StatusOf(save,"womb",catalog)==false)return Goal(Definition("womb",catalog),character);
        if(StatusOf(save,"it_lives",catalog)!=false)return null;
        int threshold=hard?2:1;
        if(!Enumerable.Range(0,CompletionMarks.MarkCount).Any(m=>m!=7&&save.Mark(character,m).HasValue&&save.Mark(character,m)<threshold))return null;
        return Goal(Definition("it_lives",catalog),character);
    }
    public static bool IsEarlyPrerequisite(Entry goal,Catalog catalog=null)
    {return goal!=null&&goal.Type=="route_prerequisite"&&new[]{"womb","it_lives"}.Any(k=>Definition(k,catalog)!=null&&goal.Id==Definition(k,catalog).Id);}
    static Milestone Blocking(SaveState save,string target,Catalog catalog)
    {
        if(NormalRoute(target)&&StatusOf(save,"womb",catalog)==false)return Definition("womb",catalog);
        if((target=="blue_baby"||target=="lamb")&&StatusOf(save,"it_lives",catalog)==false)return Definition("it_lives",catalog);
        if((target=="mega_satan"&&StatusOf(save,"angels",catalog)==true||((target=="beast"||target=="tainted")&&StatusOf(save,"strange_door",catalog)==true))&&Photograph(save,catalog)==false)return Definition("polaroid",catalog);
        return Definition(GateKey(target),catalog);
    }
    public static Entry Prerequisite(Catalog catalog,SaveState save,int character,IEnumerable<int> missing,bool hard=true)
    {
        var blocked=missing.Where(m=>m!=7||hard).ToArray();
        if(save==null||blocked.Length==0||blocked.Any(m=>CanMark(save,m,hard,catalog)))return null;
        string target=MarkTarget(blocked[0],hard);var visited=new HashSet<string>();Milestone next=null;
        while(!CanTarget(save,target,catalog))
        {
            next=Blocking(save,target,catalog);if(next==null||next.Achievement==null||!visited.Add(next.Key))return null;
            target=next.Target;
            if(next.Key=="angels"&&CanTarget(save,"lamb",catalog)&&!CanTarget(save,"blue_baby",catalog))target="lamb";
        }
        return Goal(next,character,target);
    }
    public static Entry PrerequisiteForCharacter(Catalog catalog,SaveState save,int character,bool hard=true,bool includeGreed=false)
    {
        if(save==null||character<0||character>=CompletionMarks.CharacterCount)return null;
        var early=EarlyPrerequisite(catalog,save,character,hard);if(early!=null)return early;
        int[] order={0,2,1,5,4,3,8,6,10,11,9};int threshold=hard?2:1;
        return Prerequisite(catalog,save,character,order.Concat(includeGreed?new[]{7}:new int[0]).Where(m=>save.Mark(character,m).HasValue&&save.Mark(character,m)<threshold),hard);
    }
}
