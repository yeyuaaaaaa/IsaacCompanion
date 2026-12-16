using System;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
internal sealed class TransformationStatusView : Control
{
    internal sealed class Badge {public string Text,Tip;public bool Active;}
    readonly ToolTip tips=new ToolTip{InitialDelay=250,AutoPopDelay=15000};
    Badge[] badges=new Badge[0];int hover=-1;Point lastPointer;bool pointerInside;
    public TransformationStatusView(){Dock=DockStyle.Fill;Margin=Padding.Empty;Font=DungeonTheme.LabelType;BackColor=DungeonTheme.Night;SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw,true);AccessibleName="已激活与积累中的套装";CompactToolTips.Configure(tips,HoverAnchor);}
    public void Bind(PracticeTelemetry p,Func<int,string> name)
    {
        var next=p==null?new Badge[0]:PracticeTelemetry.FormKeys.Where(k=>p.ActiveForms.Contains(k)||p.Forms.ContainsKey(k)).OrderByDescending(p.ActiveForms.Contains).Select(k=>{
            string tip=p.FormToolTip(k,name);
            return new Badge{Text=p.FormCaption(k),Tip=tip,Active=p.ActiveForms.Contains(k)};
        }).ToArray();
        string signature=String.Join("|",next.Select(b=>b.Text+b.Tip));if(signature==AccessibleDescription)return;
        badges=next;AccessibleDescription=signature;RefreshHoveredBadge();Invalidate();
    }
    Rectangle[] Boxes(int width)
    {
        var result=new List<Rectangle>();int x=4,y=3;
        foreach(var b in badges)
        {
            int w=Math.Min(Math.Max(1,width-8),TextRenderer.MeasureText(b.Text,Font).Width+12);
            if(x>4&&x+w>width-4){x=4;y=result.Last().Bottom+4;}
            int h=TextRenderer.MeasureText(b.Text,Font,new Size(Math.Max(1,w-8),1000),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+6;
            result.Add(new Rectangle(x,y,w,h));x+=w+6;
        }
        return result.ToArray();
    }
    public int HeightAt(int width){var r=Boxes(width);return r.Length==0?0:r.Max(b=>b.Bottom)+3;}
    protected override void OnPaint(PaintEventArgs e)
    {base.OnPaint(e);var rects=Boxes(Width);for(int i=0;i<badges.Length;i++){var r=rects[i];using(var fill=new SolidBrush(badges[i].Active?DungeonTheme.TableSelection:DungeonTheme.TableBase))e.Graphics.FillRectangle(fill,r);using(var pen=new Pen(badges[i].Active?DungeonTheme.Important:DungeonTheme.Edge))e.Graphics.DrawRectangle(pen,r);TextRenderer.DrawText(e.Graphics,badges[i].Text,Font,Rectangle.Inflate(r,-4,-2),badges[i].Active?DungeonTheme.Important:DungeonTheme.Paper,TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix);}}
    Rectangle HoverAnchor()
    {
        var boxes=Boxes(Width);
        return RectangleToScreen(hover>=0&&hover<boxes.Length?boxes[hover]:ClientRectangle);
    }
    void RefreshHoveredBadge()
    {
        var boxes=Boxes(Width);hover=pointerInside?Array.FindIndex(boxes,b=>b.Contains(lastPointer)):-1;
        string tip=hover<0?"":badges[hover].Tip;
        if(tips.GetToolTip(this)!=tip)tips.SetToolTip(this,tip);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {base.OnMouseMove(e);lastPointer=e.Location;pointerInside=true;RefreshHoveredBadge();}
    protected override void OnMouseLeave(EventArgs e)
    {base.OnMouseLeave(e);pointerInside=false;hover=-1;tips.SetToolTip(this,"");}
    protected override void OnSizeChanged(EventArgs e)
    {base.OnSizeChanged(e);if(tips!=null)RefreshHoveredBadge();}
    protected override void Dispose(bool disposing){if(disposing)tips.Dispose();base.Dispose(disposing);}
}
