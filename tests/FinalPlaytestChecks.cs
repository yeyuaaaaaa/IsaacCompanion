using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
internal static class FinalPlaytestChecks
{
    static int checks,failures;
    static void Check(bool ok,string name){checks++;if(!ok){failures++;Console.WriteLine("FAIL "+name);}}
    internal static byte[] Fixture(int tokens=9,int flags=641,int stats=523,bool open=true)
    {
        using(var memory=new MemoryStream())using(var writer=new BinaryWriter(memory))
        {
            writer.Write(Encoding.ASCII.GetBytes("ISAACNGSAVE09R  "));writer.Write(0);
            for(int section=1;section<=4;section++)
            {
                int count=section==1?flags:section==2?stats:section==4?733:0;
                writer.Write(section);writer.Write(0);writer.Write(count);var bytes=new byte[count*(section==2?4:1)];
                if(section==1&&open)for(int i=1;i<count;i++)bytes[i]=1;
                if(section==2&&stats>21)Buffer.BlockCopy(BitConverter.GetBytes(tokens),0,bytes,21*4,4);
                writer.Write(bytes);
            }
            return memory.ToArray();
        }
    }
    static object Get(object target,string key){return target.GetType().GetField(key,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);}
    static void Set(object target,string key,object value){target.GetType().GetField(key,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(target,value);}
    static object Call(object target,string key,params object[] args){return target.GetType().GetMethod(key,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,args);}
    static RunState Run(int stage=1,int mode=1,int type=0,int seconds=300,int player=0,int challenge=0)
    {return RunState.Parse(player+" "+mode+" "+stage+" "+type+" "+seconds+" 0 6 2 "+challenge+" 1");}
    [STAThread] static int Main()
    {
        Console.OutputEncoding=new UTF8Encoding(false);string temp=Path.Combine(Path.GetTempPath(),"isaac-final-playtest-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
        try{RunChecks(temp);}catch(Exception ex){failures++;Console.WriteLine("FAIL "+ex);}
        finally{if(Path.GetFullPath(temp).StartsWith(Path.GetFullPath(Path.GetTempPath())+"isaac-final-playtest-",StringComparison.OrdinalIgnoreCase))Directory.Delete(temp,true);}
        Console.WriteLine("Final playtest: "+checks+" checks, "+failures+" failures");return failures==0?0:1;
    }
    static void RunChecks(string temp)
    {
        var c=new Catalog(new CatalogOverrides());var save=SaveState.Parse(Fixture());var zero=SaveState.Parse(Fixture(0));
        Check(save.EdenTokens==9&&zero.EdenTokens==0,"Eden tokens read section-2 counter 21");
        Check(!save.SameProgress(zero),"token-only save changes publish a fresh recommendation snapshot");
        Check(!c.Characters.CanRecommend(zero,9)&&!c.Characters.CanRecommend(zero,26),"zero tokens exclude Eden and Tainted Eden");
        Check(c.Characters.CanRecommend(save,9)&&c.Characters.CanRecommend(save,26),"positive tokens allow unlocked Eden variants");
        Check(c.Characters.State(zero,9)==true,"token availability does not rewrite the unlocked achievement");
        Check(!c.Characters.CanRecommend(SaveState.Parse(Fixture(0,641,20)),9),"unknown token counter does not promise a usable Eden start");
        foreach(int stage in Enumerable.Range(1,8))
        {
            var run=Run(stage);run.Curses=2;
            Check(RunFloorProgress.EffectiveStage(run)==(stage%2==1?stage+1:stage),"XL chapter-end mapping "+stage);
            Check(FloorNameHelper.Describe(run,null,false).Contains(" XL"),"XL floor caption "+stage);
        }
        var down=Run(1,1,4);down.Curses=2;
        Check(RouteTriggerGuide.Next("mother",down,null,null,save).Contains("白火"),"Downpour XL has the mirror/knife-handle action");
        var mines=Run(3,1,4);mines.Curses=2;
        Check(RouteTriggerGuide.Next("mother",mines,null,null,save).Contains("3个黄钮"),"Mines XL has the minecart action");
        var depths=Run(5);depths.Curses=2;
        Check(RouteTriggerGuide.Next("beast",depths,null,null,save).Contains("X头骨"),"Depths XL has Fool/X-skull action");
        var conditions=RunConditions.Read(BridgeFields.Parse("customRun=0 victoryLap=0"));
        Check(RunDeadlineGuide.Describe(Run(),save,"",null,conditions).Contains("车轮战"),"both missing deadlines prioritize Boss Rush from early floors");
        Check(RunDeadlineGuide.Describe(Run(7),save,"",null,conditions).Contains("蓝子宫"),"after Depths switch to Hush");
        Check(RunDeadlineGuide.Describe(Run(0),save,"hush",null,conditions)=="","unknown floor does not show a false countdown");
        Check(RunDeadlineGuide.Describe(Run(9),save,"delirium",null,conditions)=="","past Womb hides countdown even for a tracked Void goal");
        var marks=(byte[,])Get(save,"marks");for(int m=0;m<12;m++)marks[0,m]=2;
        Check(RunDeadlineGuide.Describe(Run(),save,"",null,conditions)=="","completed marks hide deadlines");
        Check(RunDeadlineGuide.Describe(Run(),save,"boss_rush",null,conditions).Contains("车轮战"),"explicit Boss Rush target keeps its countdown");
        Check(RunDeadlineGuide.Describe(Run(7),save,"delirium",null,conditions).Contains("蓝子宫"),"Void target permits a Hush countdown");
        foreach(var run in new[]{Run(1,2),Run(1,3),Run(1,1,0,300,0,1)})
        {Check(RunDeadlineGuide.Describe(run,save,"hush",null,conditions)=="","special mode hides deadlines "+run.Mode+" "+run.Challenge);Check(!PlanetariumGuide.Visible(run),"special mode hides Planetarium");}
        var wombXL=Run(7);wombXL.Curses=2;
        Check(RunDeadlineGuide.Describe(wombXL,save,"hush",null,conditions).Contains("蓝子宫"),"Womb XL retains the Hush countdown");
        Check(RunDeadlineGuide.Describe(depths,save,"boss_rush",null,conditions,2)=="","Ascent hides outgoing-run deadlines");
        Check(RunDeadlineGuide.Describe(Run(1),SaveState.Parse(Fixture(9,641,523,false)),"hush",null,conditions)=="","locked Blue Womb never shows its countdown");
        Check(!PlanetariumGuide.Visible(Run(9))&&!PlanetariumGuide.Visible(Run(13)),"post-Womb floors hide Planetarium");
        Check(PlanetariumGuide.Visible(Run(1))&&PlanetariumGuide.Visible(depths),"normal/XL main floors allow Planetarium");
        Check(RunSafetyRules.Warning(SaveState.Parse(Fixture(9,641,523,false)),true,null,false,null,c).Contains("首胜妈腿前开启任意Mod"),"first-Mom bridge warning is explicit");
        Check(RunSafetyRules.Warning(zero,true,null,false,null,c)=="","completed Mom does not warn about the newbie lock");
        Check(RunSafetyRules.Warning(save,true,Run(1,0),true,conditions,c).Contains("普通难度"),"normal run warns for hard target");
        foreach(string packet in new[]{"customRun=1 victoryLap=0","customRun=0 victoryLap=1"})
        {var state=RunConditions.Read(BridgeFields.Parse(packet));Check(RunSafetyRules.Warning(save,true,Run(),true,state,c).Contains("不计"),"ineligible run warns "+packet);Check(RunDeadlineGuide.Describe(Run(),save,"hush",null,state)=="","ineligible run hides deadline");}
        Check(RunSafetyRules.Warning(save,true,Run(1,1,0,300,0,1),true,conditions,c).Contains("挑战"),"challenge warns about normal marks");
        Check(!RouteTriggerGuide.Describe(save,"hush").Contains("累计10次"),"unlocked Hush hover removes historical unlock prefix");
        Check(RouteTriggerGuide.Describe(zero,"hush").Contains("30分钟"),"unlocked Hush retains the entrance deadline");
        var closed=SaveState.Parse(Fixture(9,641,523,false));
        Check(RouteTriggerGuide.Describe(closed,"greedier").Contains("普通贪婪")&&RouteTriggerGuide.Describe(closed,"greedier").Contains("普通贪婪印记"),"locked Greedier describes the normal-mode fallback");
        Check(CompletionMarks.Names[1]=="大教堂(以撒)","Cathedral boss mark label is unambiguous");
        foreach(var area in new[]{new Rectangle(0,40,1920,1040),new Rectangle(-1280,0,1280,720),new Rectangle(2000,-900,900,860)})
        foreach(var size in new[]{new Size(348,180),new Size(348,1500),new Size(2300,1000)})
        {
            var fit=OverlayWindowBounds.Fit(new Point(area.Left-200,area.Top-300),size,area);
            Check(area.Contains(fit)&&fit.Top>=area.Top,"overlay fits the complete current work area "+area+" "+size);
        }
        Check(OverlayWindowBounds.Fit(new Point(50,60),new Size(348,180),new Rectangle(0,0,1920,1080))==new Rectangle(50,60,348,180),"normal overlay anchor stays unchanged");
        Check(ModifierHotkeyManager.AcceptForeground(12,12,"other")&&ModifierHotkeyManager.AcceptForeground(13,12,"isaac-ng"),"modifier keys accept only panel or Isaac");
        Check(!ModifierHotkeyManager.AcceptForeground(13,12,"chat")&&!ModifierHotkeyManager.AcceptForeground(0,12,"isaac-ng"),"other/unknown foreground ignores modifier keys");
        string gse=Path.Combine(temp,"GSE Saves","250900","remote"),docs=Path.Combine(temp,"Documents"),steam=Path.Combine(temp,"userdata","123","250900","remote");
        foreach(string dir in new[]{gse,docs,steam})Directory.CreateDirectory(dir);
        string newest=Path.Combine(gse,"rep+persistentgamedata1.dat"),older=Path.Combine(docs,"rep_persistentgamedata1.dat"),oldest=Path.Combine(steam,"persistentgamedata1.dat");
        File.WriteAllBytes(newest,Fixture());File.WriteAllBytes(older,Fixture(3,637));File.WriteAllBytes(oldest,Fixture(2,642));
        File.SetLastWriteTimeUtc(newest,DateTime.UtcNow);File.SetLastWriteTimeUtc(older,DateTime.UtcNow.AddMinutes(-1));File.SetLastWriteTimeUtc(oldest,DateTime.UtcNow.AddMinutes(-2));
        File.WriteAllText(Path.Combine(docs,"options.ini"),"[Options]\r\nSteamCloud=1\r\n");
        Check(SaveFileLocator.Choose(new[]{docs,steam,gse},1,new[]{steam})==Path.GetFullPath(newest),"newest GSE save beats options/cloud preference");
        Check(SaveFileLocator.Choose(new[]{docs,steam,gse},2,new[]{steam})==null,"slot selection never reuses slot 1");
        File.WriteAllBytes(newest,new byte[]{1,2,3});
        Check(SaveFileLocator.Choose(new[]{docs,steam,gse},1,new[]{steam})==Path.GetFullPath(older),"half-written newest candidate does not replace a valid save");
        Check(SaveFileLocator.Choose(new[]{steam},1)==Path.GetFullPath(oldest),"641-achievement save variant is accepted");
        using(var panel=new PanelWindow(false))
        {
            Set(panel,"save",SaveState.Parse(Fixture()));Set(panel,"linked",true);Set(panel,"ready",true);Set(panel,"bridgeRunActive",true);
            Call(panel,"SetCompletionMarkTarget",0,1,true,false);Set(panel,"automaticTrackingManual",true);Set(panel,"run",Run());
            Set(panel,"guideTelemetry",GuideTelemetry.Read(BridgeFields.Parse("roomtype=1 curses=2 owned=1")));
            Call(panel,"OnLine","[IsaacPanel] RUN 3 1 1 0 400 0 6 2 0 1");
            Check(Get(panel,"guideTelemetry")==null,"live transformation drops the old inventory telemetry");
            Check((int)Get(panel,"trackedCharacter")==3&&((Entry)Get(panel,"trackedGoal")).Character=="judas","live transformation rebinds the mark to the new character");
            Check((bool)Get(panel,"automaticTrackingManual"),"character rebound preserves manual priority");
            Check(((ComboBox)Get(panel,"postItCharacter")).SelectedIndex==3,"remaining-mark view follows the new character");
            var beforeNotice=(string)Get(panel,"runCharacterNotice");
            Set(panel,"runCharacterNotice","same-role sentinel");
            Call(panel,"OnLine","[IsaacPanel] RUN 12 1 1 0 401 0 6 2 0 1");
            Check((string)Get(panel,"runCharacterNotice")=="same-role sentinel","internal body variants do not spam a fake new-role notice");
            Set(panel,"runCharacterNotice",beforeNotice);
            Check(((string)Get(panel,"runCharacterNotice")).Contains("犹大"),"live transformation emits the new-character notice");
            Call(panel,"SetTrackedGoal",new object[]{null});Set(panel,"automaticTrackingManual",true);
            Call(panel,"OnLine","[IsaacPanel] RUN 1 1 1 0 410 0 6 2 0 1");
            Check(Get(panel,"trackedGoal")==null,"manual cancellation stays cancelled across transformations");
            Call(panel,"SetCompletionMarkTarget",1,1,true,false);
            ((ComboBox)Get(panel,"slots")).SelectedIndex=1;
            Check(Get(panel,"trackedGoal")==null&&(int)Get(panel,"trackedRoute")==-1,"slot switch clears stale manual goals before reading the new slot");
            Check(Call(panel,"OpeningRecommendation")==null,"slot switch suppresses old-slot opening advice during reload");
            var statistics=(Label)Get(panel,"saveStatus");
            Check(statistics.Parent.Height>=48,"gallery statistic container reserves enough height for timestamp");
            Check(!statistics.AutoEllipsis,"gallery timestamp does not disappear behind action buttons");
            Call(panel,"ShowLibrary");
            Check(statistics.Text.Contains("\r\n最近更新"),"gallery timestamp has its own line");
            Check(!panel.Visible,"integration checks never display a window");
        }
    }
}
