using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Windows.Forms;
internal static class TrackingCompletionChecks
{
 static int checks,failures;
 const BindingFlags Hidden=BindingFlags.Instance|BindingFlags.NonPublic;
 static void Check(bool yes,string name){checks++;if(!yes){failures++;Console.WriteLine("FAIL "+name);}}
 static object Get(object o,string name){return o.GetType().GetField(name,Hidden).GetValue(o);}
 static void Set(object o,string name,object value){o.GetType().GetField(name,Hidden).SetValue(o,value);}
 static object Call(object o,string name,params object[] args){return o.GetType().GetMethod(name,Hidden).Invoke(o,args);}
 static SaveState Save(bool open=true,int flags=641,int[] locked=null,int[] collected=null)
 {
  using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms))
  {
   w.Write(Encoding.ASCII.GetBytes("ISAACNGSAVE09R  "));w.Write(0);
   for(int s=1;s<=4;s++)
   {
    int count=s==1?flags:s==2?523:s==4?733:0;w.Write(s);w.Write(0);w.Write(count);var bytes=new byte[count*(s==2?4:1)];
    if(s==1){for(int i=1;i<count;i++)bytes[i]=open?(byte)1:(byte)0;if(locked!=null)foreach(int id in locked)if(id<count)bytes[id]=0;}
    if(s==2)Buffer.BlockCopy(BitConverter.GetBytes(9),0,bytes,21*4,4);
    if(s==4&&collected!=null)foreach(int id in collected)bytes[id]=1;
    w.Write(bytes);
   }
   return SaveState.Parse(ms.ToArray());
  }
 }
 static void Publish(PanelWindow p,SaveState s,int n=1,string file="completion-fixture.dat")
 {Call(p,"ApplySaveReload",new SaveReloadSnapshot(Path.Combine(Path.GetTempPath(),file),s,DateTime.UtcNow,1,1,n));}
 [STAThread] static int Main()
 {
  Console.OutputEncoding=new UTF8Encoding(false);
  try{Run();}catch(Exception ex){failures++;Console.WriteLine("FAIL "+ex);}
  Console.WriteLine("Tracking completion: "+checks+" assertions, "+failures+" failures");return failures==0?0:1;
 }
 static void Run()
 {
  var c=new Catalog(new CatalogOverrides());var dagger=c.Achievements.Single(e=>e.Name=="Sacrificial Dagger");
  Check(dagger.Id==53&&dagger.Chinese=="献祭匕首","dagger test binds the existing gallery definition, never item ID 172");
  foreach(int flagCount in new[]{641,642})
  {
   var closed=Save(false,flagCount);var open=Save(true,flagCount);
   foreach(var e in c.Achievements)
   {Check(!TrackedGoalCompletion.Complete(c,closed,e),"locked achievement preserved "+flagCount+"/"+e.Id);Check(TrackedGoalCompletion.Complete(c,open,e)==(e.Id<flagCount),"gallery IDs use actual available flag range "+flagCount+"/"+e.Id);}
  }
  var lockedDagger=Save(true,641,new[]{dagger.Id});var completed=Save();
  Check(!TrackedGoalCompletion.Complete(c,null,dagger),"unknown save never completes target");
  Check(!TrackedGoalCompletion.Complete(c,completed,new Entry{Id=9000,Type="achievement"}),"unknown ID never borrows a different flag");
  Check(!TrackedGoalCompletion.Complete(c,completed,new Entry{Id=4,Item=true,IsMod=true}),"mod item never reads a vanilla collection slot");
  var item=c.Items.Single(e=>e.Name=="Sacrificial Dagger");
  Check(!TrackedGoalCompletion.Complete(c,completed,item),"unlock flag alone never completes an uncollected item");
  Check(TrackedGoalCompletion.Complete(c,Save(collected:new[]{item.Id}),item),"collection target completes from the item collection section");
  Check(!TrackedGoalCompletion.Complete(c,completed,new Entry{Item=true,ObjectKind=1,Id=1}),"unreadable trinket collection stays conservative");
  for(int character=0;character<CompletionMarks.CharacterCount;character++)
  for(int mark=0;mark<CompletionMarks.MarkCount;mark++)
  {
   var s=Save();var marks=(byte[,])Get(s,"marks");
   var goal=new Entry{Id=0,Type="character_completion",Character=CompletionMarks.CharacterKey(character),Target=CompletionMarks.Targets[mark],OriginalRule="hard mode"};
   marks[character,mark]=1;Check(!TrackedGoalCompletion.Complete(c,s,goal),"normal mark cannot complete hard target "+character+"/"+mark);
   marks[character,mark]=2;Check(TrackedGoalCompletion.Complete(c,s,goal),"hard target completes for exact character/mark "+character+"/"+mark);
  }
  Check(!TrackedGoalCompletion.Complete(c,lockedDagger,dagger,5,4,false),"real achievement still requires its flag even if route metadata is available");
  var multi=c.ByAchievement[157];var near=Save(true,641,new[]{157});((byte[,])Get(near,"marks"))[5,0]=2;
  Check(!TrackedGoalCompletion.Complete(c,near,multi),"multi-condition achievement is not completed from a single boss mark");
  var noMarks=Save();Set(noMarks,"marks",null);
  Check(!TrackedGoalCompletion.Complete(c,noMarks,new Entry{Id=0,Type="character_completion",Character="isaac",Target="isaac",OriginalRule="hard mode"}),"missing mark section never clears a goal");
  using(var p=new PanelWindow(false))
  {
   Publish(p,lockedDagger);Set(p,"run",RunState.Parse("5 1 1 0 300 0 6 2 0 1"));Call(p,"SetTrackedGoal",dagger);
   Check((bool)Get(p,"automaticTrackingManual"),"ordinary achievement starts as a manual lock");
   Publish(p,completed,2);
   Check(!Object.ReferenceEquals(Get(p,"trackedGoal"),dagger),"hot reload clears completed manual Sacrificial Dagger");
   Check(!(bool)Get(p,"automaticTrackingManual")&&!(bool)Get(p,"automaticTrackingManualBeforeKey"),"completion clears old manual flags");
   Check((int)Get(p,"trackedMark")>=0||(int)Get(p,"trackedRoute")>=0||Get(p,"trackedGoal")!=null,"completion switches directly to an automatic successor");
   Check(!((Label)Get(p,"trackingTitle")).Text.Contains("献祭匕首"),"main panel no longer displays the old completed target");
   Check(((string)Get(p,"recentGrantFeedback")).Contains("已完成：献祭匕首")&&((string)Get(p,"recentGrantFeedback")).Contains("已自动切换推荐"),"status completion notice survives generic save-sync feedback");
   string notice=(string)p.GetType().GetProperty("TrackingCompletionNotice",Hidden).GetValue(p,null);
   Check(notice.Contains("献祭匕首"),"compact overlay has a nonblocking completion notice");
   var current=Get(p,"trackedGoal");int route=(int)Get(p,"trackedRoute");
   Call(p,"SetTrackedGoal",dagger);
   Check(Object.ReferenceEquals(Get(p,"trackedGoal"),current)&&(int)Get(p,"trackedRoute")==route,"already-unlocked click preserves the current valid target");
   Check((string)Get(p,"recentGrantFeedback")=="该目标已解锁","already-unlocked selection provides concise feedback");
   var grid=(DataGridView)Get(p,"library");grid.ClearSelection();var daggerRow=grid.Rows.Cast<DataGridViewRow>().Single(r=>((Entry)r.Tag).Id==dagger.Id);grid.CurrentCell=daggerRow.Cells[0];daggerRow.Selected=true;
   typeof(Control).GetMethod("OnClick",Hidden).Invoke(Get(p,"trackSelected"),new object[]{EventArgs.Empty});
   Check(Object.ReferenceEquals(Get(p,"trackedGoal"),current)&&(int)Get(p,"trackedRoute")==route,"actual gallery tracking button rejects an already unlocked row");
   Check(!(bool)Get(p,"automaticTrackingManual"),"rejected click does not recreate a manual lock");
   Call(p,"SetTrackedGoal",new object[]{null});Publish(p,Save(true,642),3);
   Check(Get(p,"trackedGoal")==null&&(int)Get(p,"trackedRoute")==-1&&(bool)Get(p,"automaticTrackingManual"),"explicit cancellation remains respected on ordinary reload");
   Check(!p.Visible,"all integration checks remain hidden");
  }
  using(var p=new PanelWindow(false))
  {
   // A target chosen before the initial read is checked by the same publication path.
   Call(p,"SetTrackedGoal",dagger);Publish(p,completed);
   Check(!Object.ReferenceEquals(Get(p,"trackedGoal"),dagger),"startup snapshot clears an already completed pending target");
   var tracked=Get(p,"trackedGoal");var route=(int)Get(p,"trackedRoute");Publish(p,completed,2);
   Check(Object.ReferenceEquals(Get(p,"trackedGoal"),tracked)&&(int)Get(p,"trackedRoute")==route,"unchanged save does not advance the successor twice");
  }
  using(var p=new PanelWindow(false))
  {
   Publish(p,completed);Call(p,"SetTrackedGoal",item);Publish(p,Save(collected:new[]{item.Id}),2);
   Check(!Object.ReferenceEquals(Get(p,"trackedGoal"),item),"item collection completion advances on reload");
  }
  using(var p=new PanelWindow(false))
  {
   var challenge=ChallengeInfo.All.First(e=>e.Achievement>0);var goal=c.ByAchievement[challenge.Achievement];
   Publish(p,Save(true,641,new[]{goal.Id}));Call(p,"SetTrackedGoal",goal);Publish(p,completed,2);
   Check(!Object.ReferenceEquals(Get(p,"trackedGoal"),goal),"challenge target uses its actual achievement unlock flag");
  }
  using(var p=new PanelWindow(false))
  {
   Publish(p,completed);Set(p,"run",RunState.Parse("0 1 1 0 300 0 6 2 0 1"));
   Call(p,"SetCompletionMarkTarget",0,1,true,false);var previous=Get(p,"trackedGoal");
   var normal=Save();((byte[,])Get(normal,"marks"))[0,1]=1;Publish(p,normal,2);
   Check(Object.ReferenceEquals(Get(p,"trackedGoal"),previous)&&(bool)Get(p,"automaticTrackingManual"),"hard mark tracking persists after a normal clear");
   var hard=Save();((byte[,])Get(hard,"marks"))[0,1]=2;Publish(p,hard,3);
   Check(!Object.ReferenceEquals(Get(p,"trackedGoal"),previous)&&!(bool)Get(p,"automaticTrackingManual"),"hard mark completion automatically releases manual tracking");
  }
  using(var p=new PanelWindow(false))
  {
   var untouched=Save(true,641,new[]{dagger.Id});Publish(p,untouched);Call(p,"SetTrackedGoal",dagger);Publish(p,Save(true,641,new[]{dagger.Id}),2);
   Check(Object.ReferenceEquals(Get(p,"trackedGoal"),dagger),"incomplete manual target survives unrelated progress changes");
   ((ComboBox)Get(p,"slots")).SelectedIndex=1;Publish(p,completed,3,"slot2-completion-fixture.dat");
   Check(!Object.ReferenceEquals(Get(p,"trackedGoal"),dagger),"slot change never resurrects a completed old-slot target");
  }
  var finished=Save();var finishedMarks=(byte[,])Get(finished,"marks");for(int ch=0;ch<34;ch++)for(int m=0;m<12;m++)finishedMarks[ch,m]=2;
  Check(TrackedGoalCompletion.CompleteRoute(CollectionRoute.Build(c,finished,0)[0],finished),"fully completed route can retire");
  Check(!TrackedGoalCompletion.CompleteRoute(CollectionRoute.Build(c,Save(false),0)[0],Save(false)),"zero reachable marks on locked route do not imply completion");
  var brief=RouteTriggerGuide.Brief(completed,"hush");
  Check(!brief.Contains("累计10次")&&brief.Contains("30分钟"),"unlocked Hush brief removes historical prerequisite prefix");
  Check(RouteTriggerGuide.Brief(Save(false),"hush").Contains("累计10次"),"locked Hush brief retains prerequisite guidance");
  Check(RouteTriggerGuide.Describe(completed,"hush").Contains(brief),"compact brief and hover use one shared unlocked-action text");
 }
}
