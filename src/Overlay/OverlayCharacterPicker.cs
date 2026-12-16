using System;
using System.Drawing;
using System.Windows.Forms;

// A menu-only preview control. It never sends game input or changes the tracked goal.
internal sealed class OverlayCharacterPicker : Control
{
    const TextFormatFlags Wrap=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
    readonly DungeonButton previous=new DungeonButton(),next=new DungeonButton();
    readonly ToolTip tips=new ToolTip{InitialDelay=250,AutoPopDelay=5000,BackColor=DungeonTheme.Surface,ForeColor=DungeonTheme.Linen};
    public event Action<int> Step;
    int ButtonWidth {get{return Math.Max(24,Font.Height+10);}}
    public OverlayCharacterPicker()
    {
        Font=DungeonTheme.LabelType;BackColor=DungeonTheme.Night;Margin=Padding.Empty;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
        Configure(previous,"◀","预览上一角色的困难印记与待解锁项",-1);
        Configure(next,"▶","预览下一角色的困难印记与待解锁项",1);
        tips.SetToolTip(this,"仅切换规划预览，不更改游戏选人。\r\n工具菜单可恢复选人跟随。");
        CompactToolTips.Configure(tips);
        AccessibleName="选人角色规划预览";
    }
    void Configure(DungeonButton button,string text,string tip,int direction)
    {
        button.Text=text;button.Kind=DungeonButtonKind.Quiet;button.CompactBadge=true;
        button.ForeColor=DungeonTheme.Important;button.Margin=Padding.Empty;
        button.AccessibleName=tip;tips.SetToolTip(button,tip);
        button.Click+=delegate{if(Step!=null)Step(direction);};Controls.Add(button);
    }
    public int HeightAt(int width)
    {
        int captionWidth=Math.Max(1,width-ButtonWidth*2-6);
        return Math.Max(Math.Max(24,Font.Height+10),TextRenderer.MeasureText(Text,Font,new Size(captionWidth,4096),Wrap).Height+6);
    }
    protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);Invalidate();}
    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);int w=ButtonWidth,h=Math.Max(Font.Height+8,24);
        previous.SetBounds(Math.Max(0,Width-w*2-3),0,w,h);
        next.SetBounds(Math.Max(0,Width-w),0,w,h);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(0,3,Math.Max(1,Width-ButtonWidth*2-6),Math.Max(1,Height-3)),DungeonTheme.Important,Wrap);
    }
    protected override void Dispose(bool disposing){if(disposing)tips.Dispose();base.Dispose(disposing);}
}
