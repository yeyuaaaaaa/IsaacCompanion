using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Drawing;
using System.Windows.Forms;
internal static class MilestoneLayoutChecks
{
    static int checks,failures;
    static void Check(bool condition,string name){checks++;if(!condition){failures++;Console.WriteLine("FAIL "+name);}}
    static SaveState Save(Catalog c,string[] open,int[] missing)
    {return SaveIds(c.Achievements.Where(e=>open.Contains(e.Name)).Select(e=>e.Id).ToArray(),missing);}
    static SaveState SaveIds(int[] open,int[] missing,int flagCount=641)
    {
        // Layout/It Lives scenarios already cleared Mom; new beginner tests keep Womb closed.
        var flags=new byte[flagCount];flags[4]=1;foreach(int id in open)if(id>=0&&id<flags.Length)flags[id]=1;
        using(var stream=new MemoryStream())using(var writer=new BinaryWriter(stream))
        {
            writer.Write(Encoding.ASCII.GetBytes("ISAACNGSAVE09R  "));writer.Write(0);
            for(int section=1;section<=4;section++){writer.Write(section);writer.Write(0);writer.Write(section==1?flags.Length:section==2?500:section==4?733:0);if(section==1)writer.Write(flags);if(section==2)writer.Write(new byte[2000]);if(section==4)writer.Write(new byte[733]);}
            var save=SaveState.Parse(stream.ToArray());var marks=new byte[34,12];for(int character=0;character<34;character++)for(int mark=0;mark<12;mark++)marks[character,mark]=2;
            foreach(int mark in missing)marks[0,mark]=0;typeof(SaveState).GetField("marks",BindingFlags.NonPublic|BindingFlags.Instance).SetValue(save,marks);return save;
        }
    }
    [STAThread]
    static int Main()
    {
        Console.OutputEncoding=new UTF8Encoding(false);var c=new Catalog(new CatalogOverrides());
        string[] open={"Blue Womb","The Polaroid","The Negative","Angels","New Area","A Secret Exit","A Strange Door","Greedier!"};
        var save=Save(c,open,new[]{1,2});
        Check(save.AchievementCount==640,"reserved index zero must not count as a known achievement");
        Check(!RouteUnlocks.CanTarget(save,"isaac"),"Cathedral must not be a stable entrance before It Lives");
        Check(!RouteUnlocks.CanTarget(save,"satan"),"Sheol must not be a stable entrance before It Lives");
        var recommendation=NextRunAdvisor.Recommend(c,save);
        Check(recommendation!=null&&recommendation.PrerequisiteGoal!=null&&recommendation.PrerequisiteGoal.Target=="moms_heart","opening recommendation prioritizes Mom Heart count even when its mark is complete");
        Check(RouteUnlocks.StateText(save,"isaac").Contains("未解锁稳定入口")&&RouteUnlocks.StateText(save,"satan").Contains("天使/恶魔房"),"stable entrance tooltip explains early Angel/Devil exits");
        Check(UnlockPriorityPlanner.Build(c,save).First().Goal.Target=="moms_heart","quick picks prioritize Mom Heart prerequisite");
        Check(AutomaticMarkChoice.Select(c,save,RunState.Parse("0 1 1 0 0 0 0 0 0 1"))<0&&RouteUnlocks.PrerequisiteForCharacter(c,save,0).Target=="moms_heart","automatic tracking chooses prerequisite even when Mom Heart mark is complete");
        Check(RouteUnlocks.EarlyPrerequisite(c,Save(c,open,new int[0]),0)==null,"completed normal marks remain free to play");
        var lives=Save(c,open.Concat(new[]{"It Lives!"}).ToArray(),new[]{1,2});
        Check(RouteUnlocks.CanTarget(lives,"isaac")&&RouteUnlocks.CanTarget(lives,"satan"),"It Lives opens stable exits");
        foreach(var milestone in c.Milestones.Values)
            Check(milestone.Achievement!=null&&Object.ReferenceEquals(milestone.Achievement,c.ByAchievement[milestone.Id]),"gate shares gallery definition "+milestone.Key);
        Check(c.Milestones.Get("void").Achievement.Name=="New Area"&&c.Milestones.Get("void").Achievement.Target=="hush","Void area definition is distinguished from collectible Void");
        Check(Object.ReferenceEquals(c.Milestones.BlueBaby,c.Achievements.Single(e=>e.Name=="???"&&e.IsCharacter)),"Blue Baby cross-check uses gallery definition");
        var remapped=new Catalog(new CatalogOverrides());var original=remapped.Achievements.Single(e=>e.Name=="Blue Womb");int oldId=original.Id;original.Id=620;remapped.ByAchievement.Remove(oldId);remapped.ByAchievement[620]=original;
        Check(RouteUnlocks.Definition("blue_womb",remapped).Id==620&&RouteUnlocks.Available(SaveIds(new[]{620},new[]{8}),"hush",remapped)==true&&RouteUnlocks.Available(SaveIds(new[]{oldId},new[]{8}),"hush",remapped)==false,"gate follows changed catalog ID instead of a hardcoded ID");
        var missingCatalog=new Catalog(new CatalogOverrides());missingCatalog.Achievements.RemoveAll(e=>e.Name=="Blue Womb");
        Check(RouteUnlocks.Available(save,"hush",missingCatalog)==null&&RouteUnlocks.CanTarget(save,"hush",missingCatalog)&&RouteUnlocks.StateText(save,"hush",missingCatalog).Contains("未读到"),"missing definition permits unknown instead of inventing a gate");
        var ambiguous=new Catalog(new CatalogOverrides());ambiguous.Achievements.Add(new Entry{Id=900,Name="Blue Womb"});
        Check(RouteUnlocks.StatusOf(save,"blue_womb",ambiguous)==null,"ambiguous gate definition stays unknown");
        var edges=SaveIds(new[]{0,1,640},new int[0]);
        Check(edges.Unlocked(0)==null&&edges.Unlocked(1)==true&&edges.Unlocked(2)==false&&edges.Unlocked(640)==true&&edges.Unlocked(641)==null,"IDs address exact first/last flags with no off-by-one shift");
        Check(edges.AchievementCount==640&&edges.EditionLabel=="忏悔+"&&SaveIds(new int[0],new int[0],642).AchievementCount==641,"readable achievement count excludes reserved zero while retaining newer saves");
        var mismatch=Save(c,new[]{"Blue Womb"},new[]{8});
        Check(c.Milestones.CrossCheck(mismatch).Length>0&&mismatch.Unlocked(c.Milestones.Get("blue_womb").Achievement)==true&&mismatch.Unlocked(c.Milestones.BlueBaby)==false,"Blue Baby disagreement warns without overwriting either flag");
        Check(c.Milestones.CrossCheck(Save(c,new string[0],new int[0])).Length==0,"matching false values do not imply the gate is open");
        var hushOnly=CollectionRoute.Build(c,mismatch,0)[2];
        Check(hushOnly.CanRecommend(mismatch)&&hushOnly.Name.Contains("首杀")&&hushOnly.Target=="hush"&&!hushOnly.Marks.Contains(9),"Blue Womb without Void permits only first Hush, even before It Lives");
        Check(AutomaticMarkChoice.Select(c,SaveIds(new int[0],new[]{7}),RunState.Parse("0 2 1 0 0 0 0 0 0 1"))==7,"Mom Heart prerequisite does not intercept Greed mode");
        var allMissing=Save(c,new string[0],Enumerable.Range(0,12).ToArray());
        string[] terms=OverlayMenuHints.MissingTerms(allMissing,0);
        Check(terms.Contains("贪婪+[锁]→贪婪+")&&terms.Last()=="祸兽[锁]→回家","missing terms retain complete locked tokens including final Beast route");
        const string prefix="困难缺：";
        foreach(float size in new[]{9f,11.25f,13.5f})using(var font=new Font("Microsoft YaHei UI",size))
        foreach(int width in new[]{268,348,568})
        {
            Func<string,int> measure=t=>TextRenderer.MeasureText(t,font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine).Width;
            var rows=OverlayTextLayout.WrapTerms(prefix,terms,width,measure);
            var recovered=rows.Select(r=>r.StartsWith(prefix)?r.Substring(prefix.Length):r).Where(r=>r.Length>0).SelectMany(r=>r.Split(new[]{" · "},StringSplitOptions.None)).ToArray();
            Check(recovered.SequenceEqual(terms)&&rows.All(r=>measure(r)<=width),"whole-token layout fits width "+width+" font "+size);
            using(var control=new OverlayAssistView())
            {
                control.Font=font;control.Width=width+12;control.Bind(new[]{new OverlayAssistView.Line{Text="all missing",Prefix=prefix,Terms=terms}},"");
                int rowHeight=TextRenderer.MeasureText("国Ag",font,Size.Empty,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Height;
                Check(control.HeightAt(width+12)>=rows.Length*rowHeight+8,"all missing rows have enough vertical space "+width+" font "+size);
            }
        }
        string hover=OverlayMenuHints.ToolTip(allMissing,0,false),tainted=OverlayMenuHints.TaintedToolTip(allMissing,0);
        Check(hover.Contains("11次妈心")&&hover.Contains("未解锁稳定入口")&&hover.Contains("天使/恶魔房"),"missing-mark hover includes It Lives and early exits");
        Check(new[]{hover,tainted}.All(t=>t.Contains("饰品")&&t.Contains("回溯")&&t.Contains("钥匙")&&t.Contains("左侧")),"both missing-mark and tainted hover include red-key unlock steps");
        using(var bitmap=new Bitmap(1,1))using(var graphics=Graphics.FromImage(bitmap))
        {
            var full=CompactToolTips.Measure(graphics,hover,DungeonTheme.LabelType,400);
            var narrow=CompactToolTips.Measure(graphics,tainted,DungeonTheme.LabelType,220);
            Check(full.Width<=418&&full.Height>DungeonTheme.LabelType.Height*12,"all-route hover has bounded width and wraps long lines");
            Check(narrow.Width<=238&&narrow.Height>DungeonTheme.LabelType.Height*2,"tainted unlock hover fits a narrow tooltip with multiple rows");
        }
        Check(!LiveGoalEvaluator.StartAdvice(null,0,null,NextRunAdvisor.Recommend(c,allMissing)).Contains("点击追踪"),"opening line has no orphan click suffix");
        Console.WriteLine("Milestone/layout: "+checks+" checks, "+failures+" failures");return failures==0?0:1;
    }
}
