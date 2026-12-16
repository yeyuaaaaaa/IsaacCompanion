using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using System.Windows.Forms;
internal static class V45OverlayChecks
{
 static int count;
 static void Check(bool ok,string why){if(!ok)throw new Exception("v4.5 overlay: "+why);count++;}
 static GuideTelemetry Guide(string extra){return GuideTelemetry.Read(BridgeFields.Parse(("roomtype=1 clear=1 owned=- red=4 gsoul=5 blackcount=2 bones=0 rotten=0 shield=0 "+extra).Trim()));}
 static SaveState Save(){var s=(SaveState)FormatterServices.GetUninitializedObject(typeof(SaveState));var f=BindingFlags.NonPublic|BindingFlags.Instance;typeof(SaveState).GetField("marks",f).SetValue(s,new byte[34,12]);typeof(SaveState).GetField("items",f).SetValue(s,new byte[733]);typeof(SaveState).GetField("achievements",f).SetValue(s,new byte[642]);return s;}
 public static void Run()
 {
  var run=RunState.Parse("0 1 2 0 200 20 6 5 0 1");var g=Guide("curses=12 planetChance=2100 planetSkipped=1 skipPartial=0 passiveCount=8 passiveCapacity=8");
  var hints=OverlayRunHints.Critical(run,g,null);
  Check(hints.Any(s=>s.Contains("红心2")&&s.Contains("魂心1.5")&&s.Contains("黑心1")),"Black hearts are not counted twice");
  Check(hints.Any(s=>s.Contains("雷达")),"Lost curse points to existing radar");
  Check(OverlayRunTelemetry.Read(BridgeFields.Parse("curses=999999 planetChance=10001 passiveCapacity=99")).Curses==-1,"Malformed telemetry degrades safely");
  Check(OverlayRunHints.Critical(run,Guide(""),null).Length==0,"Old bridge produces no invented warnings");
  run.Player=31;Check(OverlayRunHints.Critical(run,g,null).Any(s=>s.Contains("护盾")),"Tainted Lost missing shield warns");
  run.Player=21;g.Extra.PassiveCapacity=12;Check(!OverlayRunHints.Critical(run,g,null).Any(s=>s.Contains("满")),"Birthright allows twelve slots");
  g.Extra.PassiveCount=12;Check(OverlayRunHints.Critical(run,g,null).Any(s=>s.Contains("12")),"Twelve full slots warn");
  run.Player=0;run.Stage=13;var save=Save();Check(OverlayRunHints.Critical(run,g,save).Any(s=>s.Contains("壁橱")),"Locked tainted variant warns at Home");
  Check(!OverlayRunHints.Critical(run,g,null).Any(s=>s.Contains("壁橱")),"Unknown save is not treated as locked");
  Check(PocketReference.Card(73).Contains("销毁")&&PocketReference.Card(65).Contains("变卖"),"Reversed card risks explicit");
  Check(PocketReference.Card(40).Contains("随机")&&PocketReference.Card(81).Length>0,"Rune and soul references");
  Check(PocketReference.Pill(1,-1)=="","Unknown pill does not reveal effect");
  Check(PocketReference.Pill(2049,15).Contains("超级")&&PocketReference.Pill(2049,15).Contains("射速↓"),"Known horse pill retains effect");
  Check(OverlayRunHints.VoidAdvice(1790,6).Contains("100%")&&OverlayRunHints.VoidAdvice(1810,6).Contains("50%"),"Delirium route changes after timer");
  Check(OverlayRunHints.Sacrifice(run,Guide("sacrifice=6" )).Length==0,"Sacrifice hints hidden outside sacrifice room");
  var sg=Guide("sacrifice=6");sg.Type=13;Check(OverlayRunHints.Sacrifice(run,sg).Contains("第7刺"),"Merged sacrifice uses next threshold");run.Player=31;Check(OverlayRunHints.Sacrifice(run,sg).Contains("勿按血量"),"Special health gets no false safety estimate");
  var forms=PracticeTelemetry.Read(BridgeFields.Parse("transformations=guppy:2 transformationsMethod=observed activeForms=bookworm ownedForms=guppy:1,bookworm:3"));
  Check(forms.FormLine().StartsWith("【已激活：书虫】"),"Activated forms remain first");Check(forms.FormLine().Contains("已拿1")&&forms.FormLine().Contains("历史观测2"),"Ownership and historical observations are distinct");
  var c=new Catalog();var picks=UnlockPriorityPlanner.Build(c,save);Check(picks.Any(p=>p.Goal.Id==90)&&picks.Length<=3,"Priority planner includes unlocked-entry challenges and caps at three");
  var flags=(byte[])typeof(SaveState).GetField("achievements",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(save);flags[90]=1;Check(!UnlockPriorityPlanner.Build(c,save).Any(p=>p.Goal.Id==90),"Unlocked rewards are removed");
  flags[32]=flags[57]=1;Check(UnlockPriorityPlanner.Build(c,save).Any(p=>p.Goal.Id==29),"Blue Baby unlocks D6 through exact achievement");
  Check(!OverlayLockShortcut.Valid((Keys)0)&&OverlayLockShortcut.Valid(Keys.Control|Keys.Shift|Keys.L),"Lock shortcut validation");
  Check(OverlayMenuHints.Describe(c,save,3,false).Contains("手动规划")&&OverlayMenuHints.Describe(c,save,3,true).Contains("选人跟随"),"Menu selection provenance is visible");
  Console.WriteLine("v4.5 additional overlay checks passed: "+count);
 }
}
