using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal static class OverlayShortcutInfo
{
    internal sealed class Row
    {
        public string Text, Suffix="", Key="", Name="", State="";
        public int BindingIndex=-1;
        public bool Active, Locked, Pending, Modifier, LockToggle, IsBound;
        public string Caption { get { return Text.Split(new[] { " · " }, StringSplitOptions.None)[0]+Suffix; } }
    }
    static Row Shortcut(int key,string name,string state,bool active=false,bool lockToggle=false)
    {return new Row{Key=ModifierHotkeyManager.Label(key),Name=name,State=state,IsBound=key!=0,Text="["+ModifierHotkeyManager.Label(key)+"] "+name+" · "+state,Active=active,LockToggle=lockToggle};}
    public static Row[] Build(UserSettings settings,string[] names,int[] bits,int mask,int pace,bool allowed,bool quiet,int fireRate=0,bool fireRateSupported=true)
    {
        var rows=new List<Row>();
        rows.Add(Shortcut(settings.Shortcuts[0],"显隐小窗","单次"));
        rows.Add(Shortcut(settings.Shortcuts[1],"安静模式",quiet?"已开启":"关闭",quiet));
        rows.Add(Shortcut(settings.Shortcuts[2],"全关修改","单次"));
        rows.Add(Shortcut(settings.OverlayLockKey,"穿透锁定",settings.ClickThrough?"已锁定":"未锁定",settings.ClickThrough,true));
        for(int i=0;i<settings.ModifierBindings.Length;i++)
        {
            bool timer=i==ModifierState.TimerIndex,modifier=i<9||timer;
            bool active=ModifierState.Active(i,bits,mask,pace,fireRate);
            if(settings.ModifierBindings[i]==0&&!(timer&&active))continue;
            string name=i<9&&i<names.Length?names[i]:OverlayHotkeyFooter.EffectNames[i];
            bool unsupported=i==ModifierState.AttackIndex&&!fireRateSupported;
            string state=!allowed?"保护锁定":unsupported?"需更新桥接":!modifier?"待按键":active?"已开启":"未启动";
            string key=settings.ModifierBindings[i]==0?"未设键":ModifierHotkeyManager.Label(settings.ModifierBindings[i]);
            rows.Add(new Row{BindingIndex=i,Key=key,Name=name,State=state,IsBound=settings.ModifierBindings[i]!=0,Text="["+key+"] "+name+" · "+state,Active=active&&allowed&&!unsupported,Locked=!allowed||unsupported,Modifier=modifier,Suffix=i==ModifierState.AttackIndex&&active?" · "+fireRate+"档":i==ModifierState.SpeedIndex&&active?" · "+pace+"档":""});
        }
        return rows.ToArray();
    }
}

internal sealed class OverlayShortcutView : Control
{
    const TextFormatFlags Wrap=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
    OverlayShortcutInfo.Row[] rows=new OverlayShortcutInfo.Row[0];
    readonly ToolTip tips=new ToolTip{InitialDelay=250,AutoPopDelay=6000,BackColor=DungeonTheme.Surface,ForeColor=DungeonTheme.Linen};
    string signature="";int hovered=-1;
    public OverlayShortcutView()
    {
        Dock=DockStyle.Fill;Margin=Padding.Empty;BackColor=DungeonTheme.Night;Font=DungeonTheme.LabelType;
        SetStyle(ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);
        AccessibleName="两列快捷键与启用状态";
        CompactToolTips.Configure(tips);
    }
    public void Bind(OverlayShortcutInfo.Row[] value)
    {
        string key=String.Join("/",value.Select(r=>r.Text+r.Suffix+":"+r.Active+":"+r.Locked+":"+r.Pending));
        if(key==signature)return;signature=key;rows=value;hovered=-1;tips.SetToolTip(this,"");
        AccessibleDescription=String.Join("；",rows.Select(r=>r.Text));Invalidate();
    }
    // Measurement, painting and hit testing share the same two-column cell bounds.
    Rectangle[] Cells(int width)
    {
        int gap=Math.Max(8,Font.Height/2),left=6,cellWidth=Math.Max(1,(width-12-gap)/2),y=4;
        var cells=new Rectangle[rows.Length];
        for(int i=0;i<rows.Length;i+=2)
        {
            int height=TextRenderer.MeasureText(rows[i].Caption,Font,new Size(cellWidth,4096),Wrap).Height;
            if(i+1<rows.Length)height=Math.Max(height,TextRenderer.MeasureText(rows[i+1].Caption,Font,new Size(cellWidth,4096),Wrap).Height);
            height=Math.Max(Font.Height,height)+6;
            cells[i]=new Rectangle(left,y,cellWidth,height);
            if(i+1<rows.Length)cells[i+1]=new Rectangle(left+cellWidth+gap,y,cellWidth,height);
            y+=height;
        }
        return cells;
    }
    public int HeightAt(int width)
    {var cells=Cells(width);return cells.Length==0?0:cells[cells.Length-1].Bottom+4;}
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);var cells=Cells(Width);
        for(int i=0;i<rows.Length;i++)
        {
            var row=rows[i];
            Color color=row.Locked||row.Pending||row.LockToggle&&row.Active?DungeonTheme.ShortcutLocked:row.Active?DungeonTheme.ShortcutActive:DungeonTheme.ShortcutInactive;
            var cell=cells[i];cell.Y+=2;cell.Height-=4;
            TextRenderer.DrawText(e.Graphics,row.Caption,Font,cell,color,Wrap);
        }
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);var cells=Cells(Width);int index=Array.FindIndex(cells,r=>r.Contains(e.Location));
        if(index==hovered)return;hovered=index;
        string text=index<0?"":rows[index].Text+(rows[index].Locked?"\r\n联机／每日等保护生效，当前不会执行修改。":"");
        tips.SetToolTip(this,text);
    }
    protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);hovered=-1;tips.SetToolTip(this,"");}
    protected override void Dispose(bool disposing){if(disposing)tips.Dispose();base.Dispose(disposing);}
}

internal sealed partial class PanelWindow
{
    readonly OverlayShortcutView compactShortcuts=new OverlayShortcutView();
    readonly DungeonButton compactKeysToggle=new DungeonButton();
    void AddShortcutToggle(TableLayoutPanel header)
    {
        header.ColumnCount++;
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,31));
        AddCompactButton(header,compactKeysToggle,6,"键","左键展开／折叠两列热键；右键显示／隐藏底栏",delegate {userSettings.CompactKeysExpanded=!userSettings.CompactKeysExpanded;userSettings.Changed();RefreshCompact();});
        compactKeysToggle.MouseUp+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Right)SetCompactHotkeyBarVisible(!userSettings.CompactHotkeyBarVisible);};
        // The key button uses its right click for the footer rather than opening the parent menu.
        var keyMenu=new DungeonContextMenu();keyMenu.Opening+=delegate(object sender,System.ComponentModel.CancelEventArgs e){e.Cancel=true;};
        compactKeysToggle.ContextMenuStrip=keyMenu;Disposed+=delegate{keyMenu.Dispose();};
    }
    OverlayShortcutInfo.Row[] CompactShortcutRows()
    {
        var rows=OverlayShortcutInfo.Build(userSettings,features,bits,mask,pace,MutationAllowed,quietMode.Checked,fireRate,bridgeFireRateSupported);
        if(ready&&confirmedRevision!=revision)
            foreach(var row in rows.Where(r=>r.Modifier&&r.Active))
            {row.Text=row.Text.Replace("已开启","待确认");row.State="待确认";row.Active=false;row.Pending=true;}
        return rows;
    }
    int RefreshCompactShortcuts(int width)
    {
        compactKeysToggle.IsLit=userSettings.CompactKeysExpanded;
        compactKeysToggle.Invalidate();
        RefreshCompactHotkeyBar();
        if(!userSettings.CompactKeysExpanded)return 0;
        compactShortcuts.Bind(CompactShortcutRows());
        return compactShortcuts.HeightAt(width);
    }
}
