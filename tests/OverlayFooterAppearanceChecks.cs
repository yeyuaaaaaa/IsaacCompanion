using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
internal static class OverlayFooterAppearanceChecks
{
 static int checks, failures;
 static void Check(bool ok,string text){checks++;if(!ok){failures++;Console.WriteLine("FAIL "+text);}}
 static object Get(object x,string name){return x.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(x);}
 static void Set(object x,string name,object value){x.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).SetValue(x,value);}
 static object Call(object x,string name,params object[] args){return x.GetType().GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(x,args);}
 static string[] names={"无限生命","无限护盾","一击必杀","无限硬币","无限炸弹","无限钥匙","超级攻速","超级移速","主动道具自动充能"};
 static int[] bits={1,2,4,8,16,64,0,0,128};
 static OverlayShortcutInfo.Row[] Rows(UserSettings s,bool allowed=true,int mask=1,int fire=1){return OverlayShortcutInfo.Build(s,names,bits,mask,0,allowed,false,fire,true);}
 [STAThread] static int Main()
 {
  Console.OutputEncoding=new UTF8Encoding(false);
  string temp=Path.Combine(Path.GetTempPath(),"isaac-footer-check-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
  try{Run(temp);}catch(Exception ex){failures++;Console.WriteLine("FAIL "+ex);}
  finally{Directory.Delete(temp,true);}
  Console.WriteLine("Footer / opacity: "+checks+" checks, "+failures+" failures");return failures==0?0:1;
 }
 static void Run(string temp)
 {
  using(var s=new UserSettings(null))
  {
   Check(s.Opacity==85,"clean opacity defaults to 85");
   Check(s.CompactHotkeyBarVisible&&s.CompactPinnedHotkeys.Length==0,"footer shown with automatic first four");
   Check(s.ModifierBindings.Count(k=>k!=0)==1&&s.ModifierBindings[6]==(int)Keys.NumPad7,"existing clean key bindings remain unchanged");
   Array.Clear(s.ModifierBindings,0,s.ModifierBindings.Length);
   for(int i=0;i<16;i++)s.ModifierBindings[i]=(int)Keys.NumPad0+i;
   var rows=Rows(s);
   var first=OverlayHotkeyFooter.Select(rows,new int[0]);
   Check(first.Select(r=>r.BindingIndex).SequenceEqual(new[]{0,1,2,3}),"default first four actual modifier bindings");
   Check(OverlayHotkeyFooter.Overflow(rows,first)==12,"overflow counts all other bound modifiers and actions");
   var custom=OverlayHotkeyFooter.Select(rows,new[]{15,6});
   Check(custom.Select(r=>r.BindingIndex).SequenceEqual(new[]{15,6}),"explicit pins use stable binding IDs and order");
   Check(OverlayHotkeyFooter.NormalizePins(new[]{-1,6,6,15,1,2,3,999}).SequenceEqual(new[]{6,15,1,2}),"bad/duplicate pins rejected and max four enforced");
   Check(OverlayHotkeyFooter.FullTable(rows).Contains("主动道具自动充能")&&OverlayHotkeyFooter.FullTable(rows).Contains("单次"),"tooltip keeps full effects and one-shot state");
   Check(OverlayHotkeyFooter.FullTable(rows).Contains("已开启")&&OverlayHotkeyFooter.FullTable(rows).Contains("关闭"),"tooltip separates active and inactive");
   Check(OverlayHotkeyFooter.FullTable(Rows(s,false)).Contains("保护锁定"),"tooltip exposes unavailable mutation protection");
   using(var bar=new OverlayHotkeyBar())
   {
    bar.Bind(rows,new int[0],true);
    int h=bar.HeightAt(568);
    foreach(int width in new[]{120,268,348,568})
    {
     Check(bar.HeightAt(width)==h,"fixed one-line height "+width);
     var cells=bar.CellsAt(width);
     Check(cells.All(c=>c.Left>=0&&c.Right<=width)&&cells.Zip(cells.Skip(1),(a,b)=>a.Right<=b.Left).All(v=>v),"footer cells cannot overlap or overflow "+width);
    }
    Check(bar.More==12&&bar.Items.Length==4,"bar exposes four entries and suffix");
    Check(OverlayHotkeyBar.Ink(first[0],true)!=OverlayHotkeyBar.Ink(first[1],true),"enabled state is brighter than disabled");
    Check(OverlayHotkeyBar.Ink(first[0],false)==OverlayHotkeyBar.Ink(first[1],false),"unavailable solo mutations all dim");
    bar.Bind(Rows(s,false),new int[0],false);
    Check(bar.Items.All(r=>!r.Active),"authorization loss cannot leave bright active rows");
    s.ModifierBindings[15]=0;
    Check(!OverlayHotkeyFooter.Select(Rows(s,true,ModifierState.TimerBit),new[]{15}).Any(),"unbound active timer is excluded from bound footer");
    Check(!OverlayHotkeyFooter.FullTable(Rows(s,true,ModifierState.TimerBit)).Contains("未设键"),"unbound rows excluded from full bound table");
    Array.Clear(s.ModifierBindings,0,s.ModifierBindings.Length);
    Check(OverlayHotkeyFooter.Select(Rows(s),new int[0]).Length==0,"no phantom keys when none are bound");
   }
  }
  for(int n=-100;n<=200;n++)
  {
   int clamped=Math.Max(35,Math.Min(100,n));
   Check(OverlayOpacityPolicy.Clamp(n)==clamped,"safe opacity clamp "+n);
   Check(Math.Abs(OverlayOpacityPolicy.Effective(n,false,false)-clamped/100.0)<0.00001,"leave restores chosen opacity "+n);
   Check(Math.Abs(OverlayOpacityPolicy.Effective(n,true,true)-clamped/100.0)<0.00001,"locked ignores pointer hover "+n);
   Check(Math.Abs(OverlayOpacityPolicy.Effective(n,true,false)-Math.Max(92,clamped)/100.0)<0.00001,"unlocked hover readable "+n);
  }
  string cfg=Path.Combine(temp,"settings-v2.txt");
  File.WriteAllText(cfg,"ISAAC_SETTINGS_2\nopacity=1\ncompactHotkeyBarVisible=0\ncompactPinnedHotkeys=15,6,6,-2,7,8,9,999\nmodifierLayout=2\n");
  using(var s=new UserSettings(temp)){s.Load();Check(s.Opacity==35&&!s.CompactHotkeyBarVisible,"low saved opacity clamped with hidden footer");Check(s.CompactPinnedHotkeys.SequenceEqual(new[]{15,6,7,8}),"saved pins normalized");s.Opacity=73;s.CompactPinnedHotkeys=new[]{6,15};s.Changed();s.Flush();}
  using(var s=new UserSettings(temp)){s.Load();Check(s.Opacity==73&&!s.CompactHotkeyBarVisible&&s.CompactPinnedHotkeys.SequenceEqual(new[]{6,15}),"arbitrary opacity and footer preferences round-trip");}
  File.WriteAllText(cfg,"ISAAC_SETTINGS_2\nopacity=999\nmodifierLayout=2\nquiet=0\nfollow=0\n");
  using(var s=new UserSettings(temp)){s.Load();Check(s.Opacity==100,"high saved opacity clamped");}
  using(var panel=new PanelWindow(false))
  {
   var settings=(UserSettings)Get(panel,"userSettings");
   var slider=(TrackBar)Get(panel,"settingsOpacity");
   Check(slider.Minimum==35&&slider.Maximum==100&&slider.Value==85,"main slider safety and default");
   slider.Value=45;
   Check(settings.Opacity==45&&((Label)Get(panel,"settingsOpacityValue")).Text=="45%","main slider updates stored percentage live");
   Call(panel,"SetCompactOpacity",90);
   Check(slider.Value==90&&settings.Opacity==90,"menu opacity mirrors main slider");
   Call(panel,"SetCompactOpacity",1);
   Check(slider.Value==35,"all entry points enforce minimum");
   Call(panel,"SetCompactOpacity",100);
   Check(slider.Value==100,"100 percent remains available");
   var choose=(CheckedListBox)Get(panel,"footerPinChoices");
   for(int i=0;i<5;i++)choose.SetItemChecked(i,true);
   Check(choose.CheckedItems.Count==4&&settings.CompactPinnedHotkeys.Length==4,"UI refuses fifth pin without popup");
   settings.ModifierBindings[0]=(int)Keys.F1;settings.ModifierBindings[15]=(int)Keys.F2;
   Call(panel,"RefreshHotkeyPreferences");
   Check(choose.CheckedItems.Count==4&&settings.CompactPinnedHotkeys.Length==4,"binding label refresh preserves selected pins");
   Check(choose.Items[0].ToString().Contains("F1"),"pin labels reflect binding edits immediately");
   var menu=(ContextMenuStrip)Get(panel,"compactMenu");
   Check(menu.Renderer is DungeonMenuRenderer,"gear/right-click menu uses the shared dark renderer");
   var opacityMenu=(ToolStripMenuItem)menu.Items[0];
   Check(opacityMenu.DropDownItems.Cast<ToolStripItem>().Select(i=>i.Text).SequenceEqual(new[]{"45%","60%","75%","90%","100%"}),"all requested opacity presets appear");
   foreach(ToolStripMenuItem item in opacityMenu.DropDownItems){item.PerformClick();Check(slider.Value==Int32.Parse(item.Text.TrimEnd('%')),"menu preset updates slider "+item.Text);}
   var picker=(ComboBox)Get(panel,"compactOpacity");picker.SelectedItem="60%";
   Check(settings.Opacity==60&&slider.Value==60,"compact tool picker synchronizes both settings");
   bool shown=settings.CompactHotkeyBarVisible;((ToolStripMenuItem)menu.Items[1]).PerformClick();
   Check(settings.CompactHotkeyBarVisible!=shown,"menu footer visibility toggle works without opening a menu");
   typeof(Control).GetMethod("OnMouseUp",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(Get(panel,"compactKeysToggle"),new object[]{new MouseEventArgs(MouseButtons.Right,1,1,1,0)});
   Check(settings.CompactHotkeyBarVisible==shown,"right-click key button quickly restores footer");
   Call(panel,"SetCompactHotkeyBarVisible",false);
   Check(!settings.CompactHotkeyBarVisible&&!((CheckBox)Get(panel,"settingsHotkeyBarVisible")).Checked,"visibility mirrors settings");
   Call(panel,"SetCompactHotkeyBarVisible",true);
   var bar=(OverlayHotkeyBar)Get(panel,"compactHotkeyBar");
   var rows=(OverlayShortcutInfo.Row[])Call(panel,"CompactShortcutRows");
   Call(panel,"RefreshCompactHotkeyBar");
   var tips=(ToolTip)Get(panel,"compactTips");
   Check(tips.OwnerDraw&&tips.ShowAlways&&tips.GetToolTip(bar)==tips.GetToolTip((Control)Get(panel,"compactKeysToggle")),"footer/key button share the same dark full tooltip");
   Check(((TableLayoutPanel)Get(panel,"compactHost")).GetControlFromPosition(0,1)==bar,"footer stays outside scrolling content at the bottom");
   Check(((Control)Get(panel,"compactLayout")).Margin==Padding.Empty,"nested content does not acquire extra clipping margins");
   Call(panel,"SetCompactOpacity",45);Set(panel,"compactHoverReadable",true);
   Check(Math.Abs((double)Call(panel,"CompactOpacity")-.92)<.001,"form policy raises unlocked hover");
   ((CheckBox)Get(panel,"compactPassThrough")).Checked=true;
   Check(Math.Abs((double)Call(panel,"CompactOpacity")-.45)<.001,"locked form policy ignores hover");
   Check(!panel.Visible,"headless checks never display forms");
  }
  var area=new Rectangle(-1280,30,1280,690);
  Check(area.Contains(OverlayWindowBounds.Fit(new Point(-1300,-30),new Size(348,2000),area)),"working-area clamp preserved with taller content");
 }
}
