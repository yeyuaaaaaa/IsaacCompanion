using System;
using System.Linq;

internal sealed class CollectionRoute
{
    static readonly string[] Names={"大教堂 → 宝箱层","阴间 → 黑暗层","蓝子宫 → 虚空","替代层 → 母亲","返程 → 家","贪婪+"};
    static readonly int[][] RouteMarks={new[]{3,0,8,1,4,6},new[]{3,0,8,2,5,6},new[]{3,0,8,9},new[]{10},new[]{11},new[]{7}};
    public readonly int Index;
    public readonly bool Known;
    public readonly int[] Missing,Marks;
    public readonly Entry[] Unlocks;
    public readonly string Name,Progress,Hint;
    readonly bool available;
    readonly Catalog sourceCatalog;
    public bool CanRecommend(SaveState save)
    {return RouteUnlocks.CanTarget(save,Index==0?"isaac":Index==1?"satan":Index==2?"hush":Index==3?"mother":Index==4?"beast":"greedier",sourceCatalog);}
    public string Target {get{return RouteTriggerGuide.RouteTarget(Index,this);}}
    public string GateState(SaveState save){return RouteUnlocks.StateText(save,Index==2?"hush":Target,sourceCatalog);}
    CollectionRoute(int index,Catalog catalog,SaveState save,int character)
    {
        Index=index;sourceCatalog=catalog;
        // Optional bosses are removed before scoring, rewards and progress are calculated.
        Marks=RouteMarks[index].Where(m=>RouteUnlocks.CanMark(save,m,true,catalog)).ToArray();
        if(index<2&&(index==0?!RouteUnlocks.CanTarget(save,"blue_baby",catalog):!RouteUnlocks.CanTarget(save,"lamb",catalog)))Marks=Marks.Where(m=>m!=6).ToArray();
        Name=index<2&&RouteUnlocks.StatusOf(save,"it_lives",catalog)==false?(index==0?"大教堂[稳定入口未解锁]":"阴间[稳定入口未解锁]"):index==0&&!Marks.Contains(4)?"大教堂（先解锁全家福）":index==1&&!Marks.Contains(5)?"阴间（先解锁底片）":index==2&&!Marks.Contains(9)?"蓝子宫（首杀死寂以解锁虚空）":Names[index];
        available=CanRecommend(save);
        int?[] values=Marks.Select(m=>save==null?null:save.Mark(character,m)).ToArray();
        Known=values.All(v=>v.HasValue);
        Missing=Marks.Where((m,i)=>values[i].HasValue&&values[i]<2).ToArray();
        string key=CompletionMarks.CharacterKey(character);
        Unlocks=save==null?new Entry[0]:catalog.Achievements.Where(e=>{
            if(save.Unlocked(e.Id)!=false||!available||!RouteUnlocks.CanGoal(save,e,catalog))return false;
            if(e.Character.Length>0&&RunState.NormalizeCharacter(e.Character)!=key)return false;
            if(index==4&&catalog.Characters.TaintedBase(e)>=0)return character<17&&catalog.Characters.TaintedBase(e)==character;
            return (e.Type=="boss_first_kill"||e.Type=="character_completion")&&Marks.Any(m=>CompletionMarks.Targets[m]==e.Target);
        }).ToArray();
        string[] gaps=Marks.Select((m,i)=>values[i]==0?CompletionMarks.Names[m]+"（未打）":values[i]==1?CompletionMarks.Names[m]+"（缺困难）":null).Where(x=>x!=null).ToArray();
        Progress=!available?"常规入口未解锁":!Known?"通关标记未知":gaps.Length==0?"本路线标记已齐":String.Join("、",gaps);
        Hint="入口状态 · "+GateState(save)+(available?"":"；手动追踪会持续显示前置警告")+"\r\n\r\n"+RouteTriggerGuide.RouteDetails(index,save);
    }
    public static CollectionRoute[] Build(Catalog catalog,SaveState save,int character)
    {return Enumerable.Range(0,Names.Length).Select(i=>new CollectionRoute(i,catalog,save,character)).ToArray();}
}
