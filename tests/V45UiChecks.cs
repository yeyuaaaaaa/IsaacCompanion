using System;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Windows.Forms;

internal static class V45UiChecks
{
 const BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Instance;
 static void Assert(bool ok,string why){if(!ok)throw new Exception("Headless view: "+why);}
 static T Read<T>(PanelWindow p,string name){return (T)typeof(PanelWindow).GetField(name,Hidden).GetValue(p);}
 static object Call(PanelWindow p,string name,params object[] args){return typeof(PanelWindow).GetMethod(name,Hidden).Invoke(p,args);}
 public static void Run()
 {
    string temp=Path.Combine(Path.GetTempPath(),"isaac-v45-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
    try
    {
        using(var settings=new UserSettings(temp))
        {settings.Load();settings.OverlayLockKey=(int)(Keys.Control|Keys.Alt|Keys.M);settings.LastPage=3;settings.LastRunView=4;settings.CompactEnabled=true;settings.CompactKeysExpanded=true;settings.ScrollViews["3/0/1/2"]=new[]{17,140};settings.Changed();settings.Flush();}
        using(var restored=new UserSettings(temp))
        {restored.Load();Assert(restored.LastPage==3&&restored.LastRunView==4&&restored.CompactEnabled&&restored.CompactKeysExpanded,"New preferences persist with existing settings schema");Assert(restored.OverlayLockKey==(int)(Keys.Control|Keys.Alt|Keys.M),"Configurable overlay lock shortcut persists");Assert(restored.ScrollViews["3/0/1/2"][1]==140,"Scroll offsets round-trip");}
        using(var panel=new PanelWindow(false))
        {
            Assert(!panel.Visible,"Panel never shown during tests");
            var save=(SaveState)FormatterServices.GetUninitializedObject(typeof(SaveState));
            var marks=new byte[34,12];marks[0,1]=2;marks[0,2]=1;
            typeof(SaveState).GetField("marks",Hidden).SetValue(save,marks);
            typeof(SaveState).GetField("achievements",Hidden).SetValue(save,new byte[642]);
            typeof(SaveState).GetField("items",Hidden).SetValue(save,new byte[733]);
            typeof(PanelWindow).GetField("save",Hidden).SetValue(panel,save);
            Call(panel,"RefreshMissingMarkTargets");
            var rows=Read<DataGridView>(panel,"missingMarkTargets");
            Assert(rows.Rows.Count==11&&!rows.Rows.Cast<DataGridViewRow>().Any(r=>(int)r.Tag==1),"Only unfinished hard marks are offered");
            Call(panel,"TrackMarkTarget",0,2);
            Assert(Read<int>(panel,"trackedMark")==2&&Read<int>(panel,"trackedCharacter")==0&&Read<int>(panel,"trackedRoute")==-1,"Specific mark target survives shared setter");
            var goal=Read<Entry>(panel,"trackedGoal");Assert(goal.Target==CompletionMarks.Targets[2]&&goal.Character=="isaac","Tracked chain uses chosen mark and character");
            Call(panel,"SetTrackedGoal",new Catalog().Achievements.First());Assert(Read<int>(panel,"trackedMark")==-1,"Selecting another target removes old mark lock");
            var query=Read<TextBox>(panel,"globalQuery");query.Text="妈刀";Call(panel,"ClearGlobalSearchAndReturn");
            Assert(query.Text==""&&!Read<bool>(panel,"globalSearchOpen"),"Esc empties search and closes results");
            var compact=Read<Control>(panel,"compactLayout") as TableLayoutPanel;
            Assert(compact.RowCount==16&&compact.GetControlFromPosition(0,13) is OverlayShortcutView,"Shortcut overview mounted without adding navigation");
            typeof(PanelWindow).GetField("linked",Hidden).SetValue(panel,true);
            Call(panel,"ReadAdvancedBridge","DATA_V3 event=menu bridge=4.5 player=3");
            Assert(Read<int>(panel,"menuPlayer")==3,"Optional menu telemetry follows actual highlighted player");
            Assert(Read<bool>(panel,"bridgeLoaded"),"Fresh menu telemetry confirms live bridge availability");
            int menuHeight=(int)Call(panel,"RefreshOverlayAssistance",300,false);
            var assistance=Read<OverlayAssistView>(panel,"overlayAssist");
            Assert(menuHeight>0&&assistance.AccessibleDescription.Contains("犹大")&&assistance.AccessibleDescription.Contains("教堂"),"Narrow menu overlay displays selected character and route gaps without showing a form");
            Call(panel,"RefreshPlanner");
            var priority=Read<DataGridView>(panel,"priorityUnlockGrid");
            Assert(priority.Rows.Count==3&&priority.Rows.Cast<DataGridViewRow>().All(r=>r.Tag is UnlockPriorityPlanner.Pick),"Three concrete one-click unlock recommendations mounted in existing route view");
            var lockInput=Read<TextBox>(panel,"overlayLockInput");Assert(lockInput.ReadOnly&&lockInput.Text.Contains("Ctrl"),"Lock shortcut has a keyboard capture control");
            var pass=Read<CheckBox>(panel,"compactPassThrough");pass.Checked=true;
            Assert(Read<DungeonButton>(panel,"unlockOverlay").Enabled,"Main panel escape hatch remains available while locked");
            pass.Checked=false;Assert(!Read<DungeonButton>(panel,"unlockOverlay").Enabled,"Unlock state updates immediately");
            Assert(!panel.Visible,"View checks never display the main form");
        }
        string game=Path.Combine(temp,"game");Directory.CreateDirectory(game);File.WriteAllText(Path.Combine(game,"isaac-ng.exe"),"");
        string log=Path.Combine(temp,"log.txt");File.WriteAllText(log,"[INFO] - Binding of Isaac: fixture\n[ERR] C:\\Users\\Alice\\Desktop\\game\\mods\\example\\main.lua:12: token=secret-value\nstack traceback\n");
        string options=Path.Combine(temp,"options.ini");File.WriteAllText(options,"EnableMods=0\nLanguage=1\n");
        var diagnostic=EnvironmentDiagnostics.Inspect(game,IsaacEdition.Unknown,log,false,options);
        Assert(diagnostic.BridgeMissing&&diagnostic.CanRepair,"Missing bridge has a repair path");
        string zip=Path.Combine(temp,"diagnostic.zip");diagnostic.Export(zip);
        using(var archive=ZipFile.OpenRead(zip))
        {Assert(archive.Entries.Count==3,"Diagnostic export uses an explicit allowlist");foreach(var entry in archive.Entries)using(var reader=new StreamReader(entry.Open())){string text=reader.ReadToEnd();Assert(!text.Contains("Alice")&&!text.Contains("secret-value"),"Every exported member is redacted");}}
        diagnostic.Repair();
        Assert(File.Exists(Path.Combine(game,"mods","isaac_panel_19710","main.lua")),"Repairs only fixture bridge");
        var after=EnvironmentDiagnostics.Inspect(game,IsaacEdition.Unknown,log,false,options);
        Assert(!after.GlobalOff&&File.ReadAllText(options).Contains("EnableMods=1"),"Repairs only fixture global Mod switch");
        Assert(!after.BridgeMissing&&!after.BridgeChanged,"Bridge bytes match embedded template after repair");
        string fixture=Path.Combine(temp,"rep+persistentgamedata1.dat");
        var bytes=(byte[])typeof(V41Checks).GetMethod("SaveFixture",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{641});
        File.WriteAllBytes(fixture,bytes);V44Checks.Run(fixture);
        Console.WriteLine("v4.5 settings, never-shown WinForms controls, exact mark targets and redacted diagnostics checks passed");
    }
    finally{Directory.Delete(temp,true);}
 }
}
