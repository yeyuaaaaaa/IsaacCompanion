using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using System.Reflection;
using System.Windows.Forms;
internal static class SaveHotReloadChecks
{
    static int assertions;
    static void Check(bool ok,string name){assertions++;if(!ok)throw new InvalidOperationException(name);}
    static byte[] Fixture(bool unlocked,int flagCount=641)
    {
        using(var memory=new MemoryStream())using(var writer=new BinaryWriter(memory))
        {
            writer.Write(Encoding.ASCII.GetBytes("ISAACNGSAVE09R  "));writer.Write(0);
            for(int section=1;section<=4;section++)
            {
                int count=section==1?flagCount:section==2?500:section==4?733:0;
                writer.Write(section);writer.Write(0);writer.Write(count);
                var bytes=new byte[count*(section==2?4:1)];
                if(section==1){bytes[4]=1;if(unlocked)bytes[34]=1;}
                writer.Write(bytes);
            }
            return memory.ToArray();
        }
    }
    static async Task Wait(Func<bool> predicate,string name,int timeout=3500)
    {var end=DateTime.UtcNow.AddMilliseconds(timeout);while(!predicate()&&DateTime.UtcNow<end)await Task.Delay(15);Check(predicate(),name);}
    static async Task Run(string root)
    {
        string a=Path.Combine(root,"rep+persistentgamedata1.dat"),b=Path.Combine(root,"rep+persistentgamedata2.dat");
        File.WriteAllBytes(a,Fixture(false));File.WriteAllBytes(b,Fixture(true));
        var events=new ConcurrentQueue<SaveReloadSnapshot>();var logs=new ConcurrentQueue<string>();int reads=0;
        using(var monitor=new SaveReloadMonitor(logs.Enqueue,60000,600,200,true,p=>{Interlocked.Increment(ref reads);return SaveState.Read(p);}))
        {
            monitor.Reloaded+=events.Enqueue;monitor.SetTarget(a);
            await Task.Delay(220);Check(events.Count==0,"default debounce does not publish during first 600ms");
            await Wait(()=>events.Count==1,"initial snapshot loads without showing a window");
            SaveReloadSnapshot initial;events.TryPeek(out initial);Check(initial.State.Unlocked(34)==false&&monitor.IsCurrent(initial),"initial snapshot belongs to selected slot");
            string temporary=Path.Combine(root,"save-writing.tmp");File.WriteAllBytes(temporary,Fixture(true));File.Replace(temporary,a,null);
            await Wait(()=>events.Count==2,"watcher detects temp-file replacement without polling");
            Check(events.Last().State.Unlocked(34)==true,"replacement publishes newly unlocked achievement");
            Check(!monitor.IsCurrent(initial),"older same-slot callback is rejected after a newer snapshot");
            for(int i=0;i<8;i++)monitor.RequestCheck();await Task.Delay(750);
            Check(events.Count==2,"unchanged probes do not duplicate UI sync messages");
            File.WriteAllBytes(a,new byte[]{1,2,3});await Wait(()=>logs.Any(s=>s.Contains("InvalidDataException")),"invalid save is logged silently");
            Check(events.Count==2&&events.Last().State.Unlocked(34)==true,"parse failure preserves the last valid snapshot");
            File.WriteAllBytes(a,Fixture(false));await Wait(()=>events.Count==3,"watcher recovers after a half-written save");
            File.Delete(a);await Wait(()=>logs.Any(s=>s.Contains("FileNotFoundException")),"temporary missing target exhausts retries silently");
            Check(events.Count==3,"temporary target deletion keeps the last valid snapshot");
            File.WriteAllBytes(a,Fixture(true));await Wait(()=>events.Count==4,"watcher recovers when the selected filename is recreated");
            monitor.SetTarget(b);await Wait(()=>events.Count==5,"slot switch loads new target");
            Check(!monitor.IsCurrent(initial)&&events.Last().Path==Path.GetFullPath(b),"old-slot callbacks cannot commit after a switch");
            int count=events.Count;File.WriteAllBytes(a,Fixture(true));await Task.Delay(800);
            Check(events.Count==count,"old-slot writes no longer trigger publication");
        }
        int pollReads=0;var polled=new ConcurrentQueue<SaveReloadSnapshot>();
        using(var monitor=new SaveReloadMonitor(logs.Enqueue,80,30,30,false,p=>{Interlocked.Increment(ref pollReads);return SaveState.Read(p);}))
        {
            monitor.Reloaded+=polled.Enqueue;monitor.SetTarget(a);await Wait(()=>polled.Count==1,"poll-only initial load");
            DateTime stamp=File.GetLastWriteTimeUtc(a);File.WriteAllBytes(a,Fixture(false,642));File.SetLastWriteTimeUtc(a,stamp);
            await Wait(()=>polled.Count==2,"polling compares size even when write timestamp is unchanged");
            Check(polled.Last().State.Unlocked(34)==false,"poll fallback refreshes unlock state");
            File.WriteAllBytes(a,Fixture(true,642));File.SetLastWriteTimeUtc(a,stamp.AddSeconds(2));
            await Wait(()=>polled.Count==3,"polling compares timestamp for same-size writes");
            int baseline=pollReads;monitor.RequestCheck();await Task.Delay(200);Check(pollReads==baseline,"transition probe skips unchanged bytes");
        }
        int attempts=0;var retried=new ConcurrentQueue<SaveReloadSnapshot>();
        using(var monitor=new SaveReloadMonitor(logs.Enqueue,60000,20,30,false,p=>{if(Interlocked.Increment(ref attempts)<=3)throw new IOException("busy fixture");return SaveState.Read(p);}))
        {
            monitor.Reloaded+=retried.Enqueue;monitor.SetTarget(a);await Wait(()=>retried.Count==1,"busy save succeeds after three retries");
            Check(attempts==4,"initial attempt plus exactly three IO retries");
        }
        bool fail=false;int failedAttempts=0;var retained=new ConcurrentQueue<SaveReloadSnapshot>();
        using(var monitor=new SaveReloadMonitor(logs.Enqueue,60000,20,30,false,p=>{if(fail){Interlocked.Increment(ref failedAttempts);throw new IOException("locked fixture");}return SaveState.Read(p);}))
        {
            monitor.Reloaded+=retained.Enqueue;monitor.SetTarget(a);await Wait(()=>retained.Count==1,"retry exhaustion baseline");
            fail=true;File.WriteAllBytes(a,Fixture(true));monitor.RequestCheck();await Wait(()=>failedAttempts==4,"retry limit stops a locked-file burst");await Task.Delay(80);
            Check(retained.Count==1,"exhausted retries never publish an empty snapshot");
            fail=false;monitor.RequestCheck();await Wait(()=>retained.Count==2,"same failed metadata can be retried on a later probe");
        }
        var started=new ManualResetEventSlim();var release=new ManualResetEventSlim();var switched=new ConcurrentQueue<SaveReloadSnapshot>();
        using(var monitor=new SaveReloadMonitor(logs.Enqueue,60000,20,30,false,p=>{if(p==Path.GetFullPath(a)){started.Set();release.Wait(2000);}return SaveState.Read(p);}))
        {
            monitor.Reloaded+=switched.Enqueue;monitor.SetTarget(a);await Wait(()=>started.IsSet,"slow old-slot read started");monitor.SetTarget(b);release.Set();
            await Wait(()=>switched.Count==1,"new target loads after old read is discarded");Check(switched.Single().Path==Path.GetFullPath(b),"in-flight old target is never published");
            var old=switched.Single();monitor.SetTarget(a);monitor.SetTarget(b);Check(!monitor.IsCurrent(old),"generation rejects stale A-B-A callbacks");
        }
        started.Dispose();release.Dispose();
        var catalog=new Catalog(new CatalogOverrides());var goal=new Entry{Id=34,Type="route_prerequisite",Target="moms_heart",Chinese="前置 · 它还活着"};
        var previous=SaveState.Parse(Fixture(false));var updated=SaveState.Parse(Fixture(true));var run=RunState.Parse("0 1 1 0 0 0 0 0 0 1");
        Check(PrerequisiteProgression.Evaluate(catalog,previous,goal,run)==null,"locked prerequisite remains tracked");
        var advance=PrerequisiteProgression.Evaluate(catalog,updated,goal,run);
        Check(advance!=null&&advance.Character==0&&advance.Mark>=0,"completed prerequisite advances to a current-character mark");
        Check(RouteUnlocks.CanMark(updated,advance.Mark,true,catalog),"successor goal passes the latest global gates");
        Check(TrackedGoalCompletion.Complete(catalog,updated,new Entry{Id=34,Type="achievement"}),"ordinary achievements use the common completion validator");
        Check(PrerequisiteProgression.Evaluate(catalog,null,goal,run)==null,"unknown snapshot cannot clear a prerequisite");
        var nextMenu=PrerequisiteProgression.Evaluate(catalog,updated,goal,null);
        Check(nextMenu!=null&&(nextMenu.Recommendation!=null||nextMenu.Goal!=null),"menu completion recalculates the next recommended run or priority unlock");
        using(var stream=new FileStream(a,FileMode.Open,FileAccess.ReadWrite,FileShare.ReadWrite|FileShare.Delete))
        {Check(SaveState.Read(a).Unlocked(34)==true,"shared save reader coexists with game read/write/delete access");}
        Console.WriteLine("Save hot reload: "+assertions+" assertions passed; watcher, poll, debounce, retry, retention, stale reads and prerequisite progression.");
    }
    static object Get(object target,string field){return target.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(target);}
    static void Set(object target,string field,object value){target.GetType().GetField(field,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(target,value);}
    static object Call(object target,string method,params object[] args){return target.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(target,args);}
    static void CheckUiRefresh(string root)
    {
        using(var panel=new PanelWindow(false))
        {
            Check(!panel.Visible,"UI integration starts without showing a form");
            var catalog=(Catalog)Get(panel,"catalog");var before=SaveState.Parse(Fixture(false));
            string path=Path.Combine(root,"ui-fixture.dat");
            Call(panel,"ApplySaveReload",new SaveReloadSnapshot(path,before,DateTime.UtcNow,100,1,1));
            Set(panel,"run",RunState.Parse("0 1 1 0 0 0 0 0 0 1"));
            var goal=RouteUnlocks.PrerequisiteForCharacter(catalog,before,0);Call(panel,"SetTrackedGoal",goal);
            byte[] bytes=Fixture(true);foreach(var milestone in catalog.Milestones.Values)bytes[32+milestone.Id]=1;
            int statsOffset=32+641+12;Buffer.BlockCopy(BitConverter.GetBytes(2),0,bytes,statsOffset+27*4,4);
            var after=SaveState.Parse(bytes);
            Call(panel,"ApplySaveReload",new SaveReloadSnapshot(path,after,DateTime.UtcNow,bytes.Length,1,2));
            Check(Object.ReferenceEquals(Get(panel,"save"),after),"UI accepts the new valid snapshot");
            var rows=((DataGridView)Get(panel,"library")).Rows.Cast<DataGridViewRow>();
            Check(rows.Single(r=>((Entry)r.Tag).Id==34).Cells[2].Value.ToString()=="已解锁","achievement gallery reflects newly opened It Lives");
            Check(((Label)Get(panel,"saveStatus")).Text.Contains("成就 11 / 640"),"achievement count refreshes without resetting to zero");
            var routes=(DataGridView)Get(panel,"routeGrid");Check(routes.Rows[0].Cells[3].Value.ToString()=="已解锁","route entry gates refresh on the same UI commit");
            Check(((DataGridView)Get(panel,"missingMarkTargets")).Rows.Count==11,"completed hard mark disappears from missing-mark list");
            Check(Object.ReferenceEquals(Get(panel,"postItSave"),after)&&Object.ReferenceEquals(Get(panel,"prioritySave"),after),"post-it and priority recommendation caches use latest snapshot");
            var tracked=(Entry)Get(panel,"trackedGoal");
            Check(tracked!=null&&tracked.Type=="character_completion"&&tracked.Id!=34,"completed prerequisite immediately advances to the next formal goal");
            Check(!(bool)Get(panel,"automaticTrackingManual"),"completed prerequisite releases the old manual lock");
            Set(panel,"save",before);Call(panel,"SetTrackedGoal",goal);Set(panel,"automaticTrackingManual",false);Set(panel,"automaticTrackingGoal",true);Set(panel,"automaticTrackingAssigned",true);Set(panel,"automaticTrackingSavePath",path);
            string nextPath=Path.Combine(root,"slot2-fixture.dat");
            Call(panel,"ApplySaveReload",new SaveReloadSnapshot(nextPath,after,DateTime.UtcNow,bytes.Length,2,1));
            Check(Get(panel,"trackedGoal")!=null,"newly advanced automatic target survives a selected-path change");
            Call(panel,"SetTrackedGoal",new object[]{null});Call(panel,"ApplySaveReload",new SaveReloadSnapshot(path,before,DateTime.UtcNow,100,1,3));
            Check(Get(panel,"trackedGoal")==null,"manual cancellation is not replaced on ordinary reload");
            Set(panel,"linked",true);Set(panel,"run",RunState.Parse("0 1 1 0 0 0 0 0 0 1"));
            Call(panel,"ReadAdvancedBridge","DATA_V3 event=menu bridge=4.7 player=0");
            Check((bool)Get(panel,"saveMenuObserved"),"menu event requests a save probe even if cached run state is stale");
            Check(!panel.Visible,"UI refresh never shows or activates the form");
        }
        using(var panel=new PanelWindow(false))
        {
            var catalog=(Catalog)Get(panel,"catalog");var dagger=catalog.Achievements.Single(e=>e.Name=="Sacrificial Dagger");
            string path=Path.Combine(root,"manual-dagger-fixture.dat");byte[] before=Fixture(false);
            Call(panel,"ApplySaveReload",new SaveReloadSnapshot(path,SaveState.Parse(before),DateTime.UtcNow,before.Length,1,1));
            Set(panel,"run",RunState.Parse("5 1 1 0 300 0 6 2 0 1"));Call(panel,"SetTrackedGoal",dagger);
            Check((bool)Get(panel,"automaticTrackingManual"),"manual Sacrificial Dagger tracking is initially locked");
            var after=(byte[])before.Clone();after[32+dagger.Id]=1;
            Call(panel,"ApplySaveReload",new SaveReloadSnapshot(path,SaveState.Parse(after),DateTime.UtcNow,after.Length,1,2));
            Check(!Object.ReferenceEquals(Get(panel,"trackedGoal"),dagger),"hot reload automatically ends completed manual Sacrificial Dagger tracking");
            Check(!(bool)Get(panel,"automaticTrackingManual"),"ordinary achievement completion clears the manual lock");
            Check(Get(panel,"trackedGoal")!=null||(int)Get(panel,"trackedRoute")>=0,"ordinary achievement completion selects the next recommendation");
            Check(((string)Get(panel,"recentGrantFeedback")).Contains("已完成：献祭匕首"),"completion toast is not overwritten by generic save-sync text");
            Call(panel,"RefreshCompactSections",new object[]{null,"next recommendation"});
            Check(((Label)Get(panel,"compactSafetyMessage")).Text.Contains("已完成：献祭匕首"),"compact overlay displays the nonblocking completion notice");
            Check(!panel.Visible,"ordinary completion integration never displays a window");
        }
        Console.WriteLine("Save hot reload UI integration: achievement counts, gates, marks, recommendations, ordinary manual completion and cancellation passed without displaying forms.");
    }
    [STAThread]
    static int Main()
    {
        Console.OutputEncoding=new UTF8Encoding(false);string root=Path.Combine(Path.GetTempPath(),"isaac-save-hot-reload-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try{Run(root).GetAwaiter().GetResult();CheckUiRefresh(root);Console.WriteLine("Total hot reload assertions: "+assertions);return 0;}catch(Exception ex){Console.WriteLine("FAIL "+ex);return 1;}
        finally{string full=Path.GetFullPath(root);if(full.StartsWith(Path.GetFullPath(Path.GetTempPath())+"isaac-save-hot-reload-",StringComparison.OrdinalIgnoreCase))Directory.Delete(full,true);}
    }
}
