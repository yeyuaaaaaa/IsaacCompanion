using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
internal static class RouteGateChecks
{
    static int failures, assertions;
    static void Check(bool ok, string name) { assertions++; if(!ok){failures++;Console.WriteLine("FAIL "+name);} }
    static SaveState Save(int[] open, int[] missing, int flagCount=642)
    {
        // These legacy scenarios start after the first Mom clear; beginner coverage is explicit in GlobalGateAuditChecks.
        var flags=new byte[flagCount];flags[4]=1; foreach(int id in open)if(id<flags.Length)flags[id]=1;
        using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream))
        {
            writer.Write(Encoding.ASCII.GetBytes("ISAACNGSAVE09R  "));writer.Write(0);
            for(int section=1;section<=4;section++){writer.Write(section);writer.Write(0);writer.Write(section==1?flags.Length:section==2?500:section==4?733:0);if(section==1)writer.Write(flags);if(section==2)writer.Write(new byte[2000]);if(section==4)writer.Write(new byte[733]);}
            var save=SaveState.Parse(stream.ToArray());var marks=new byte[34,12];for(int c=0;c<34;c++)for(int m=0;m<12;m++)marks[c,m]=2;
            foreach(int m in missing)marks[0,m]=0;
            typeof(SaveState).GetField("marks",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(save,marks);return save;
        }
    }
    static int Main()
    {
        Console.OutputEncoding=new UTF8Encoding(false);var catalog=new Catalog(new CatalogOverrides());
        var locked=Save(new int[0],new[]{8,9,10,11});
        Check(!CollectionRoute.Build(catalog,locked,0)[2].CanRecommend(locked),"locked Blue Womb must never be recommended");
        var hushOnly=Save(new[]{234},new[]{8,9});var plan=CollectionRoute.Build(catalog,hushOnly,0)[2];
        Check(plan.CanRecommend(hushOnly)&&!plan.Marks.Contains(9)&&plan.Name.Contains("首杀"),"first Hush must be a single destination until Void is unlocked");
        var run=RunState.Parse("0 1 1 0 0 0 0 0 0 1");
        Check(AutomaticMarkChoice.Select(catalog,locked,run)==-1,"auto tracking must exclude every globally locked missing mark");
        var unknown=Save(new[]{34},new[]{10},100);
        Check(CollectionRoute.Build(catalog,unknown,0)[3].CanRecommend(unknown),"missing achievement field must permit route with unknown status");
        var priorities=UnlockPriorityPlanner.All(catalog,Save(new[]{79},new[]{8}));
        Check(!priorities.Any(p=>p.Goal.Target=="hush"&&p.Available),"valuable unlock shortlist must obey Blue Womb gate");
        var next=NextRunAdvisor.Recommend(catalog,locked);
        Check(next==null||!next.Route.Marks.Any(m=>m==8||m==9||m==10||m==11),"opening recommendations must omit locked endpoints");
        int[] ids={234,34,57,78,155,320,407,635,341};
        string[] targets={"hush","isaac","blue_baby","lamb","mega_satan","delirium","mother","beast","greedier"};
        Check(RouteUnlocks.Milestones.Select(g=>g.Id).SequenceEqual(new[]{4}.Concat(ids).Concat(new[]{406})),"eleven catalogue milestones include Womb and Planetarium, and area 320 instead of collectible 295");
        var openSave=Save(ids,Enumerable.Range(0,12).ToArray());
        foreach(string target in targets)
        {
            Check(RouteUnlocks.Available(openSave,target)==true,"opened target "+target);
            Check(RouteUnlocks.Available(null,target)==null&&RouteUnlocks.CanTarget(null,target),"unknown permits "+target);
            Check(RouteTriggerGuide.Short(target).Length>0&&RouteTriggerGuide.Full(target).Length>RouteTriggerGuide.Short(target).Length,"both trigger variants "+target);
        }
        for(int i=0;i<ids.Length;i++)
        {
            var oneLocked=Save(ids.Where(id=>id!=ids[i]).ToArray(),new[]{Array.IndexOf(CompletionMarks.Targets,targets[i])}.Where(m=>m>=0).ToArray());
            Check(RouteUnlocks.Available(oneLocked,targets[i])==false,"independent locked gate "+ids[i]);
            Check(RouteUnlocks.Warning(oneLocked,targets[i]).Contains("当前存档尚未解锁该入口"),"manual warning "+ids[i]);
        }
        Check(RouteUnlocks.PrerequisiteForCharacter(catalog,locked,0).Id==34,"closed Hush and Void fall back to Mom Heart count");
        Check(RouteUnlocks.PrerequisiteForCharacter(catalog,Save(new[]{34,234},new[]{9}),0).Id==320,"first Hush opens Void");
        Check(RouteUnlocks.PrerequisiteForCharacter(catalog,Save(new[]{34,234,320},new[]{10}),0).Id==407,"third Hush opens alternate route");
        Check(RouteUnlocks.PrerequisiteForCharacter(catalog,Save(new[]{34,234,407},new[]{11}),0).Id==635,"Mother opens Home");
        Check(RouteUnlocks.PrerequisiteForCharacter(catalog,Save(new[]{34},new[]{11}),0).Id==234,"Home prerequisite chain resolves to reachable start");
        Check(RouteUnlocks.PrerequisiteForCharacter(catalog,Save(new[]{34},new[]{4}),0).Target=="isaac","locked Chest falls back to Isaac even when mark complete");
        Check(RouteUnlocks.PrerequisiteForCharacter(catalog,Save(new[]{34},new[]{5}),0).Target=="satan","locked Dark Room falls back to Satan");
        Check(RouteUnlocks.PrerequisiteForCharacter(catalog,Save(new[]{34,78},new[]{6}),0).Id==155,"Angel prerequisite uses available lower branch");
        Check(RouteUnlocks.PrerequisiteForCharacter(catalog,Save(ids,new int[0]),0)==null,"completed character remains free to play");
        Check(RouteUnlocks.PrerequisiteForCharacter(catalog,unknown,0)==null,"unknown gate must not invent a prerequisite");
        var greed=RunState.Parse("0 2 1 0 0 0 0 0 0 1");var greedier=RunState.Parse("0 3 1 0 0 0 0 0 0 1");
        Check(AutomaticMarkChoice.Select(catalog,Save(new int[0],new[]{7}),greed)==7,"normal Greed does not require Greedier gate");
        Check(AutomaticMarkChoice.Select(catalog,Save(new int[0],new[]{7}),greedier)==-1,"Greedier auto tracking obeys 500-coin gate");
        Check(AutomaticMarkChoice.Select(catalog,Save(new[]{341},new[]{7}),greedier)==7,"open Greedier remains trackable");
        Check(!RouteUnlocks.CanGoal(locked,new Entry{Target="greed",OriginalRule="hard mode"}),"manual hard Greed mark needs Greedier");
        Check(RouteUnlocks.CanGoal(locked,new Entry{Target="greed",OriginalRule="normal mode"}),"normal Greed mark stays available");
        var startMother=RouteTriggerGuide.Next("mother",run,null,null,openSave);
        var mirror=RunState.Parse("0 1 2 4 0 0 0 0 0 1");var mines=RunState.Parse("0 1 4 4 0 0 0 0 0 1");
        Check(startMother.Contains("1把钥匙"),"Basement reserves alternate-route key");
        Check(RouteTriggerGuide.Next("mother",mirror,null,null,openSave).Contains("白火"),"Downpour II mirror action");
        Check(RouteTriggerGuide.Next("mother",mines,null,null,openSave).Contains("3个黄钮"),"Mines II cart action");
        var depths=RunState.Parse("0 1 6 0 0 0 0 0 0 1");var womb=RunState.Parse("0 1 8 0 0 0 0 0 0 1");
        Check(RouteTriggerGuide.Next("beast",depths,null,null,openSave).Contains("X头骨"),"Home route keeps Fool before Mom");
        Check(RouteTriggerGuide.Next("blue_baby",depths,null,null,openSave).Contains("全家福"),"Mom floor tells upper-route photo");
        Check(RouteTriggerGuide.Next("lamb",depths,null,null,openSave).Contains("底片"),"Mom floor tells lower-route photo");
        Check(RouteTriggerGuide.Next("blue_baby",womb,null,null,openSave).Contains("光柱"),"Mom Heart upper exit");
        Check(RouteTriggerGuide.Next("lamb",womb,null,null,openSave).Contains("跳坑"),"Mom Heart lower exit");
        var hushState=LiveGoalEvaluator.Evaluate(new Entry{Target=plan.Target,OriginalRule="",Character=""},2,run,null,null,null,hushOnly);
        Check(hushState.Nodes.All(n=>!n.Text.Contains("虚空")),"Hush-only recommendation has no Void node");
        var lowerMega=LiveGoalEvaluator.Evaluate(new Entry{Target="mega_satan",OriginalRule="",Character=""},0,run,null,null,null,Save(new[]{34,78,155},new[]{6}));
        Check(lowerMega.Nodes.Any(n=>n.Text.Contains("撒但"))&&lowerMega.Badges.Any(b=>b.Contains("底片")),"Mega Satan uses unlocked lower branch");
        Check(OverlayMenuHints.ToolTip(locked,0,false).Contains("未解锁")&&OverlayMenuHints.ToolTip(locked,0,false).Contains("10次妈心"),"missing-mark hover includes actual locked prerequisites");
        Check(OverlayMenuHints.TaintedToolTip(locked,0).Contains("饰品")&&OverlayMenuHints.TaintedToolTip(locked,0).Contains("左侧"),"tainted hover includes trinket and red door actions");
        Check(CollectionRoute.Build(catalog,unknown,0)[3].Hint.Contains("未读到解锁状态"),"unknown field visibly identified");
        foreach(string release in new[]{"4.6","4.7","5.0"})
            Check(BridgeFields.IsProtocolHello(BridgeFields.Parse("event=hello run=123-456 bridge="+release),true),"display release does not gate DATA_V3 "+release);
        Check(!BridgeFields.IsProtocolHello(BridgeFields.Parse("event=hello run=123-456 bridge=4.7"),false),"unverified token cannot authorize protocol hello");
        Check(!BridgeFields.IsProtocolHello(BridgeFields.Parse("event=hello run=invalid bridge=4.7"),true),"malformed run cannot authorize hello");
        for(int combination=0;combination<512;combination++)
        {
            var progress=Save(ids.Where((id,i)=>(combination&(1<<i))!=0).ToArray(),Enumerable.Range(0,12).ToArray());
            foreach(var route in CollectionRoute.Build(catalog,progress,0).Where(p=>p.CanRecommend(progress)))
                Check(route.Marks.All(m=>RouteUnlocks.CanMark(progress,m)),"every recommended mark is reachable, combination "+combination+" route "+route.Index);
            int automatic=AutomaticMarkChoice.Select(catalog,progress,run);
            Check(automatic<0||RouteUnlocks.CanMark(progress,automatic),"automatic choice is reachable, combination "+combination);
        }
        var greedFallback=RouteUnlocks.PrerequisiteForCharacter(catalog,Save(new int[0],new[]{7}),0,true,true);
        Check(greedFallback!=null&&greedFallback.Id==341&&greedFallback.Target=="greed"&&RouteUnlocks.CanGoal(locked,greedFallback),"Greedier planning falls back to normal Greed donations");
        Check(RouteUnlocks.PrerequisiteForCharacter(catalog,Save(new int[0],new[]{7}),0)==null,"normal-mode auto tracking does not force a Greed run");
        var dead=DeadGodPlanner.Rank(catalog,locked,e=>3);
        Check(dead.Any(p=>p.Tracking.PrerequisiteGoal!=null)&&dead.All(p=>p.Tracking.PrerequisiteGoal!=null||p.Marks.All(m=>RouteUnlocks.CanMark(locked,m))),"Dead God planner filters gates and includes prerequisite fallback");
        Console.WriteLine("Route gates: "+assertions+" assertions, "+failures+" failures");return failures==0?0:1;
    }
}
