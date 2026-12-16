using System;
using System.Linq;
using System.Text;
using System.Reflection;
using System.Collections.Generic;
using System.Windows.Forms;
internal static class ActiveGrantChecks
{
 static int checks,failures;
 const BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Instance;
 static void Check(bool yes,string name){checks++;if(!yes){failures++;Console.WriteLine("FAIL "+name);}}
 static object Get(object x,string n){return x.GetType().GetField(n,Hidden).GetValue(x);}
 static void Set(object x,string n,object v){x.GetType().GetField(n,Hidden).SetValue(x,v);}
 static object Call(object x,string n,params object[] args){return x.GetType().GetMethod(n,Hidden).Invoke(x,args);}
 static void Ready(PanelWindow p)
 {
  Set(p,"linked",true);Set(p,"nonce","1234abcd");
  Call(p,"OnLine","[IsaacPanel] DATA_V3 event=hello token=1234abcd run=1234-1");
  Call(p,"OnLine","[IsaacPanel] RUN 0 1 1 0 0 0 6 2 0 1");
  Call(p,"OnLine","[IsaacPanel] 1234abcd 0 READY");
  Call(p,"OnLine","[IsaacPanel] DATA_V3 event=safety token=1234abcd run=1234-1 mode=solo");
 }
 static void Reply(PanelWindow p,string status,int delta=0,string token="1234abcd")
 {Call(p,"OnLine","[IsaacPanel] DATA_V3 event=grant result="+status+" run=1234-1 ticket="+((int)Get(p,"grantTicket")+delta)+" token="+token);}
 [STAThread] static int Main()
 {
  Console.OutputEncoding=new UTF8Encoding(false);
  try{Run();}catch(Exception ex){failures++;Console.WriteLine("FAIL "+ex);}
  Console.WriteLine("Active grant: "+checks+" assertions, "+failures+" failures");return failures==0?0:1;
 }
 static void Run()
 {
  using(var p=new PanelWindow(false))
  {
   Ready(p);var catalog=(Catalog)Get(p,"catalog");var active=catalog.Items.Single(e=>e.Id==33);
   Check((bool)Call(p,"CanQueueGrant",active),"active item is not blocked by a C# occupied-slot assumption");
   Call(p,"QueueGrant",active);Reply(p,"DROPPED",1);Check((int)Get(p,"pendingItem")==active.Id,"foreign ticket never completes a grant");
   Reply(p,"DROPPED",0,"8765abcd");Check((int)Get(p,"pendingItem")==active.Id,"foreign token never completes a grant");
   Reply(p,"DROPPED");
   string feedback=(string)Get(p,"recentGrantFeedback");
   Check((int)Get(p,"pendingItem")==0,"pedestal success acknowledges the pending request");
   Check(feedback.Contains("主动栏已满")&&feedback.Contains("底座")&&feedback.Contains("触碰即可替换")&&feedback.Contains(active.Display),"full active slot gets a named success message");
   Check(!feedback.Contains("腾出"),"no impossible drop-your-active instruction remains");
   Call(p,"QueueGrant",active);Reply(p,"OK");
   Check(((string)Get(p,"recentGrantFeedback")).Contains("已给予")&&!((string)Get(p,"recentGrantFeedback")).Contains("底座"),"free slot keeps the normal direct-grant success");
   Call(p,"QueueGrant",active);Reply(p,"OCCUPIED");
   Check(((string)Get(p,"recentGrantFeedback")).Contains("更新桥接"),"legacy occupied reply requests bridge update without claiming a spawn");
   Check(!p.Visible,"single grant checks never display a form");
  }
  using(var p=new PanelWindow(false))
  {
   Ready(p);var catalog=(Catalog)Get(p,"catalog");var active=catalog.Items.Single(e=>e.Id==33);var passive=catalog.Items.Single(e=>e.Id==1);
   var queue=(Queue<Entry>)Get(p,"presetQueue");queue.Enqueue(active);queue.Enqueue(passive);queue.Enqueue(active);
   Set(p,"presetRun","1234-1");Set(p,"presetPending",true);Call(p,"PumpPresetGrant");
   Check((int)Get(p,"pendingItem")==active.Id,"preset starts with the active item");Reply(p,"DROPPED");
   Check((bool)Get(p,"presetPending")&&queue.Count==2,"spawned pedestal is success and never aborts the preset");
   Call(p,"PumpPresetGrant");Check((int)Get(p,"pendingItem")==passive.Id,"preset continues to the passive after a pedestal");Reply(p,"OK");
   Call(p,"PumpPresetGrant");Check((int)Get(p,"pendingItem")==active.Id,"preset may drop a second full-slot active without losing earlier items");Reply(p,"DROPPED");
   Call(p,"PumpPresetGrant");
   Check(!(bool)Get(p,"presetPending")&&queue.Count==0,"preset finishes successfully after direct and pedestal grants");
   string feedback=(string)Get(p,"recentGrantFeedback");
   Check(feedback.Contains("整套给予完成")&&feedback.Contains("2")&&feedback.Contains("底座"),"final preset summary preserves the number of nearby active pedestals");
   Check(!p.Visible,"preset regression checks never open confirmation or app windows");
  }
  using(var p=new PanelWindow(false))
  {
   Ready(p);var active=((Catalog)Get(p,"catalog")).Items.Single(e=>e.Id==33);
   var queue=(Queue<Entry>)Get(p,"presetQueue");queue.Enqueue(active);queue.Enqueue(active);Set(p,"presetRun","1234-1");Set(p,"presetPending",true);Call(p,"PumpPresetGrant");Reply(p,"FAILED");
   Check(!(bool)Get(p,"presetPending")&&queue.Count==0,"actual spawn failures still stop a preset safely");
  }
  using(var p=new PanelWindow(false))
  {
   Ready(p);var card=V2Catalog.Pocket.First(e=>e.ObjectKind==2);Call(p,"QueueGrant",card);Reply(p,"DROPPED");
   Check(((string)Get(p,"recentGrantFeedback")).Contains("已生成在角色脚下"),"existing card/trinket full-slot wording remains compatible");
  }
 }
}
