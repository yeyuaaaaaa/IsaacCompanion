using System;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
internal static class TransformationTooltipChecks
{
 static int checks,failures;
 const BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Instance;
 static void Check(bool yes,string name){checks++;if(!yes){failures++;Console.WriteLine("FAIL "+name);}}
 static object Get(object o,string key){return o.GetType().GetField(key,Hidden).GetValue(o);}
 static object Call(object o,string key,params object[] args){return o.GetType().GetMethod(key,Hidden).Invoke(o,args);}
 static TransformationStatusView.Badge[] Badges(TransformationStatusView v){return (TransformationStatusView.Badge[])Get(v,"badges");}
 static Rectangle[] Boxes(TransformationStatusView v,int width){return (Rectangle[])Call(v,"Boxes",width);}
 static void Hover(TransformationStatusView v,Point p){typeof(Control).GetMethod("OnMouseMove",Hidden).Invoke(v,new object[]{new MouseEventArgs(MouseButtons.None,0,p.X,p.Y,0)});}
 [STAThread] static int Main()
 {
  Console.OutputEncoding=new UTF8Encoding(false);
  try{Run();}catch(Exception e){failures++;Console.WriteLine("FAIL "+e);}
  Console.WriteLine("Transformation tooltip: "+checks+" checks, "+failures+" failures");return failures==0?0:1;
 }
 static void Run()
 {
  using(var v=new TransformationStatusView())
  {
   var tips=(ToolTip)Get(v,"tips");
   Check(tips.OwnerDraw&&tips.ShowAlways&&tips.BackColor==DungeonTheme.Surface&&tips.ForeColor==DungeonTheme.Linen,"all form hints use the existing dark readable tooltip");
   for(int i=0;i<PracticeTelemetry.FormKeys.Length;i++)
   {
    string key=PracticeTelemetry.FormKeys[i],name=PracticeTelemetry.FormNames[i];
    for(int count=1;count<=3;count++)
    {
     var p=new PracticeTelemetry{ExactForms=true};if(count<3)p.Forms[key]=count;else p.ActiveForms.Add(key);
     p.OwnedForms[key]=1;p.FormItems[key]=new[]{33,34,35,36,37};
     v.Bind(p,id=>"相关道具"+id+"。；");var b=Badges(v).Single();
     Check(b.Tip.Contains(name),"form name "+key+count);
     Check(b.Tip.Contains(count==3?"已激活":"当前 "+count+"/3"),"explicit active/progress state "+key+count);
     Check(b.Tip.Contains("集齐 3 件对应套装道具"),"acquisition condition "+key+count);
     Check(b.Tip.Contains("效果："),"practical effect "+key+count);
     Check(!b.Tip.Contains("。；")&&!b.Tip.Contains("。]")&&!b.Tip.Contains("；；"),"trailing punctuation trimmed "+key+count);
     Check(b.Tip.Split(new[]{"\r\n"},StringSplitOptions.None).Length<=6,"compact tooltip row count "+key+count);
     Check(b.Active==(count==3),"active badge preserved "+key+count);
     foreach(int width in new[]{140,268,348,568})
     {
      v.Width=width;var box=Boxes(v,width).Single();Hover(v,new Point(box.Left+2,box.Top+2));
      Check(tips.GetToolTip(v)==b.Tip,"hover resolves the painted badge "+key+count+" "+width);
      Hover(v,new Point(width+20,0));Check(tips.GetToolTip(v)=="","gaps do not retain the old effect "+key+count+" "+width);
     }
    }
   }
   var many=new PracticeTelemetry{ExactForms=true};
   foreach(string key in PracticeTelemetry.FormKeys)many.Forms[key]=2;many.ActiveForms.Add("bookworm");
   v.Bind(many,id=>"道具"+id);
   Check(Badges(v).First().Text.Contains("书虫")&&Badges(v).First().Active,"activated forms stay first");
   foreach(int width in new[]{140,268,348,568})
   {
    v.Width=width;var boxes=Boxes(v,width);var badges=Badges(v);
    for(int i=0;i<boxes.Length;i++)
    {Hover(v,new Point(boxes[i].Left+1,boxes[i].Top+1));Check(tips.GetToolTip(v)==badges[i].Tip,"wrapped row per-badge hit testing "+width+" "+i);}
    Check(boxes.All(b=>b.Left>=0&&b.Right<=width)&&v.HeightAt(width)>=boxes.Max(b=>b.Bottom),"all form badges fit measured height "+width);
   }
   var mixed=new PracticeTelemetry();mixed.Forms["conjoined"]=2;mixed.OwnedForms["conjoined"]=1;
   v.Bind(mixed,id=>"");
   Check(Badges(v)[0].Tip.Contains("历史")&&Badges(v)[0].Tip.Contains("当前持有 1"),"estimated history is distinguished from held items");
   Check(Badges(v)[0].Tip.Contains("斜向")&&Badges(v)[0].Tip.Contains("伤害")&&Badges(v)[0].Tip.Contains("射速")&&Badges(v)[0].Tip.Contains("-0.3"),"Conjoined describes diagonal tears and both stat costs");
   v.Width=348;var last=Boxes(v,348)[0];Hover(v,new Point(last.Left+1,last.Top+1));
   mixed.Forms["conjoined"]=1;v.Bind(mixed,id=>"");
   Check(tips.GetToolTip(v).Contains("当前 1/3"),"stationary hover follows updated progress");
   v.Bind(null,id=>"");Check(Badges(v).Length==0&&tips.GetToolTip(v)==""&&v.HeightAt(348)==0,"end of run clears stale tooltip and badges");
   Check(!v.Visible||v.FindForm()==null,"checks never show an app window");
  }
  var place=typeof(CompactToolTips).GetMethod("Place",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
  var measure=typeof(CompactToolTips).GetMethod("MeasureWithin",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
  Check(place!=null&&measure!=null,"tooltip placement and wrapping enforce the monitor work area");
  if(place!=null&&measure!=null)
  using(var bmp=new Bitmap(1,1))using(var graphics=Graphics.FromImage(bmp))
  foreach(var area in new[]{new Rectangle(0,40,1920,1040),new Rectangle(-1280,-30,1280,690),new Rectangle(2000,-900,900,860),new Rectangle(0,0,320,220)})
  {
   string text=String.Join("\r\n",Enumerable.Repeat("连体套装 · 当前 2/3；集齐对应道具后增加斜向弹幕，伤害和射速各-0.3",5));
   var size=(Size)measure.Invoke(null,new object[]{graphics,text,DungeonTheme.LabelType,area.Size});
   Check(size.Width<=area.Width&&size.Height<=area.Height&&size.Height>20,"bounded tooltip measures wrapped multiline text "+area);
   foreach(var anchor in new[]{new Rectangle(area.Left,area.Top,80,20),new Rectangle(area.Right-90,area.Bottom-25,80,20),new Rectangle(area.Left+area.Width/2,area.Top+area.Height/2,80,20),new Rectangle(area.Left-100,area.Top-100,80,20)})
   foreach(var requested in new[]{size,new Size(area.Width+100,area.Height+100)})
   {var bounds=(Rectangle)place.Invoke(null,new object[]{anchor,requested,area});Check(area.Contains(bounds),"tooltip stays inside working area "+area+" "+anchor);}
  }
 }
}
