using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Collections;
using System.Windows.Forms;
internal static class GlobalGateAuditChecks
{
    static int checks,failures;
    static void Check(bool ok,string text){checks++;if(!ok){failures++;Console.WriteLine("FAIL "+text);}}
    static SaveState Save(Catalog c,params string[] names)
    {
        var flags=new byte[641];foreach(var row in c.Achievements.Where(e=>names.Contains(e.Name)))flags[row.Id]=1;
        using(var memory=new MemoryStream())using(var writer=new BinaryWriter(memory))
        {
            writer.Write(Encoding.ASCII.GetBytes("ISAACNGSAVE09R  "));writer.Write(0);
            for(int section=1;section<=4;section++){int count=section==1?641:section==2?500:section==4?733:0;writer.Write(section);writer.Write(0);writer.Write(count);writer.Write(section==1?flags:new byte[count*(section==2?4:1)]);}
            return SaveState.Parse(memory.ToArray());
        }
    }
    [STAThread]
    static int Main()
    {
        Console.OutputEncoding=new UTF8Encoding(false);var c=new Catalog(new CatalogOverrides());
        var angelOnly=Save(c,"The Womb","It Lives!","Angels");
        string gold=RouteUnlocks.StateText(angelOnly,"mega_satan",c);
        Check(!RouteUnlocks.CanTarget(angelOnly,"mega_satan",c),"gold door needs a photograph even after Angels");
        Check(gold.Contains("未解锁常规入口")&&gold.Contains("天使像已解锁")&&!gold.Contains("击败???或羔羊1次"),"gold text identifies only the missing photograph");
        Check(!RouteTriggerGuide.Describe(angelOnly,"mega_satan",true).Contains("先击败1次蓝人或羔羊"),"full gold-door hover does not repeat an already unlocked Angels prerequisite");
        var homeOnly=Save(c,"The Womb","It Lives!","A Strange Door");
        Check(!RouteUnlocks.CanTarget(homeOnly,"beast",c)&&!RouteUnlocks.CanTarget(homeOnly,"tainted",c),"Home and tainted unlock routes require a photograph");
        Check(RouteUnlocks.StateText(homeOnly,"beast",c).Contains("奇怪的门已解锁，开光门仍需先解锁全家福或底片"),"Home text explains the remaining light-door cost");
        Check(!RouteTriggerGuide.Describe(homeOnly,"beast",true).Contains("先击败1次母亲"),"full Home hover does not repeat an already unlocked Strange Door prerequisite");
        Check(RouteUnlocks.Available(Save(c,"The Womb","Angels","The Polaroid"),"mega_satan",c)==true,"Angels and either photograph open the gold gate");
        var beginner=Save(c);
        Check(!RouteUnlocks.CanTarget(beginner,"boss_rush",c),"first-Mom save cannot plan Boss Rush");
        Check(new[]{"moms_heart","isaac","satan","blue_baby","lamb","hush","mega_satan","mother","beast","delirium"}.All(t=>!RouteUnlocks.CanTarget(beginner,t,c)),"first-Mom save filters every later normal endpoint");
        var recommendation=NextRunAdvisor.Recommend(c,beginner);
        Check(recommendation!=null&&recommendation.Character==0&&recommendation.PrerequisiteGoal!=null&&recommendation.PrerequisiteGoal.Target=="mom","beginner recommends Isaac defeating Mom");
        var priority=UnlockPriorityPlanner.Build(c,beginner);
        Check(priority.Length==1&&priority[0].Character==0&&priority[0].Goal.Target=="mom","beginner priority list does not leak challenge/endgame targets");
        foreach(string target in new[]{"hush","delirium","mother","beast","greedier","mega_satan"})
            Check(!Regex.IsMatch(RouteTriggerGuide.Describe(beginner,target),@"[。.;；]\]|[。.]；"),"gate punctuation is clean for "+target);

        string[] gates={"The Womb","Angels","The Polaroid","The Negative","A Strange Door","It Lives!"};
        for(int bits=0;bits<64;bits++)
        {
            var state=Save(c,gates.Where((name,i)=>(bits&(1<<i))!=0).ToArray());
            bool womb=(bits&1)!=0,angels=(bits&2)!=0,photo=(bits&12)!=0,door=(bits&16)!=0;
            Check(RouteUnlocks.Available(state,"mega_satan",c)==(womb&&angels&&photo),"gold composite truth table "+bits);
            Check(RouteUnlocks.Available(state,"beast",c)==(womb&&door&&photo),"Home composite truth table "+bits);
            Check(RouteUnlocks.Available(state,"tainted",c)==(womb&&door&&photo),"tainted Home composite truth table "+bits);
        }
        Extra(c);
        return Finish();
    }
    static object Field(object target,string name){return target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);}
    static void Set(object target,string name,object value){target.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(target,value);}
    static object Call(object target,string name,params object[] args){return target.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,args);}
    static void Extra(Catalog c)
    {
        var none=Save(c,"The Womb","It Lives!");
        Check(c.Characters.State(none,0)==true,"Isaac is always unlocked");
        for(int i=1;i<34;i++)
        {
            var row=c.Characters.Definition(i);
            Check(row!=null&&Object.ReferenceEquals(row,c.ByAchievement[row.Id]),"character shares catalogue definition "+i);
            Check(c.Characters.State(none,i)==false,"closed character is not recommended "+i);
            Check(c.Characters.State(Save(c,row.Name),i)==true,"character uses its exact flag "+i);
            if(i>=17)
            {
                Check(OverlayMenuHints.TaintedToolTip(none,i).Length==0,"tainted preview hides red-door tutorial "+i);
                Check(!OverlayMenuHints.ToolTip(none,i,false).Contains("触碰里面的对应里角色"),"tainted missing-mark hover omits closet tutorial "+i);
            }
        }
        Check(c.Achievements.Single(e=>e.Name=="Bethany").IsCharacter&&c.Achievements.Single(e=>e.Name=="Jacob and Esau").IsCharacter,"catalogue character classification includes both Repentance normals");
        Check(c.Characters.Index("tainted_jacob")==33,"Tainted Jacob alias binds to character 34");
        var rolesMissing=new Catalog(new CatalogOverrides());rolesMissing.Achievements.RemoveAll(e=>e.Name=="The Harlot");
        Check(!new CharacterUnlocks(rolesMissing).CanRecommend(none,28),"missing role definition never permits an unknown character");
        var moved=new Catalog(new CatalogOverrides());var judas=moved.Characters.Definition(3);judas.Id=620;
        Check(NextRunAdvisor.CharacterAvailable(Save(moved,"Judas"),3,moved),"character checker follows the catalogue ID after a definition remap");
        var allowed=Save(c,"The Womb","It Lives!","The Polaroid","The Negative","Angels","Blue Womb","New Area","A Secret Exit","A Strange Door","Greedier!");
        var pick=NextRunAdvisor.Recommend(c,allowed);Check(pick!=null&&pick.Character==0,"opening recommendation skips all locked characters");
        Check(UnlockPriorityPlanner.Build(c,allowed).All(p=>p.Character<0||c.Characters.State(allowed,p.Character)==true),"priority recommendations use only unlocked characters");
        var badRole=new Catalog(new CatalogOverrides());badRole.ByAchievement[502].Character="tainted_unknown";
        Check(!UnlockPriorityPlanner.All(badRole,allowed).Single(p=>p.Goal.Id==502).Available,"unknown role is not treated as an unrestricted challenge");
        var g=GuideTelemetry.Read(BridgeFields.Parse("roomtype=1 planetChance=6100 planetSkipped=3 skipPartial=0 owned=-"));
        string closed=OverlayRunHints.Planetarium(g,none),open=OverlayRunHints.Planetarium(g,Save(c,"The Planetarium"));
        Check(closed.Contains("星球房未解锁")&&closed.Contains("3件占星道具")&&!closed.Contains("61%"),"locked Planetarium suppresses boosted probability");
        Check(open.Contains("61%")&&open.Contains("已跳3层"),"unlocked Planetarium shows reported probability and skipped floors");
        Check(!OverlayRunHints.Planetarium(g,null).Contains("61%"),"unknown Planetarium status never invents a chance");
        var run=RunState.Parse("0 1 1 0 0 0 0 0 0 1");var intel=RoomIntel.Read(BridgeFields.Parse("treasure=0 devil=0 pills=-"));
        Check(!OverlayRunHints.Decisions(run,g,intel,null,none).Any(s=>s.Contains("20%")),"locked Planetarium never suggests a skip bonus");
        Check(!intel.RoomState(true,false).Contains("提高后续出现机会"),"room-intel fallback obeys locked Planetarium");
        Check(RouteTriggerGuide.SameTrigger("触发内容。","触发内容"),"duplicate trigger comparison trims trailing punctuation");
        using(var panel=new PanelWindow(false))
        {
            Set(panel,"save",Save(c));Set(panel,"linked",true);Call(panel,"RefreshCompactRouteTrigger",new object[]{null});Call(panel,"RefreshOverlayAssistance",348,false);
            var assist=Field(panel,"overlayAssist");var lines=(Array)Field(assist,"lines");
            Check(lines.Cast<OverlayAssistView.Line>().All(l=>!l.Text.StartsWith("触发：")),"matching top/bottom triggers render only once");
            Set(panel,"trackedGoal",new Entry{Target="moms_heart",Type="route_prerequisite"});
            Call(panel,"RefreshCompactRouteTrigger",new object[]{null});Call(panel,"RefreshOverlayAssistance",348,false);
            lines=(Array)Field(assist,"lines");
            Check(lines.Cast<OverlayAssistView.Line>().Count(l=>l.Text.StartsWith("触发："))==1,"different top/bottom actions keep the bottom trigger");
            Check(!panel.Visible,"overlay checks never display the form");
        }
    }
    static int Finish(){Console.WriteLine("Global gate audit: "+checks+" checks, "+failures+" failures");return failures==0?0:1;}
}
