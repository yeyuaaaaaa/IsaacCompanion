using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

internal static class OverlayHotkeyFooter
{
    internal static readonly string[] EffectNames={"无限生命","无限护盾","一击必杀","无限硬币","无限炸弹","无限钥匙","超级攻速","超级移速","主动道具自动充能","清除本房敌人","主动满充能","移除诅咒","生成十硬币","生成十炸弹","生成十钥匙","停止计时"};
    static readonly string[] ShortNames={"无敌","护盾","秒杀","硬币","炸弹","钥匙","攻速","移速","充能","清敌","满充","除咒","十币","十弹","十钥","停表"};
    public static int[] NormalizePins(IEnumerable<int> pins)
    {return (pins??new int[0]).Where(i=>i>=0&&i<ModifierState.BindingCount).Distinct().Take(4).ToArray();}
    public static int[] ParsePins(string value)
    {return NormalizePins((value??"").Split(',').Select(s=>{int n;return Int32.TryParse(s,out n)?n:-1;}));}
    public static OverlayShortcutInfo.Row[] Select(OverlayShortcutInfo.Row[] rows,int[] pins)
    {
        var bound=rows.Where(r=>r.BindingIndex>=0&&r.IsBound).ToArray();
        var chosen=NormalizePins(pins);
        return chosen.Length==0?bound.Take(4).ToArray():chosen.Select(i=>bound.FirstOrDefault(r=>r.BindingIndex==i)).Where(r=>r!=null).ToArray();
    }
    public static int Overflow(OverlayShortcutInfo.Row[] rows,OverlayShortcutInfo.Row[] shown)
    {return Math.Max(0,rows.Count(r=>r.BindingIndex>=0&&r.IsBound)-shown.Length);}
    public static string ShortCaption(OverlayShortcutInfo.Row row)
    {return row.Key+ShortNames[row.BindingIndex]+(row.Active?row.Suffix:"");}
    public static string FullTable(OverlayShortcutInfo.Row[] rows)
    {
        return "按键 | 完整效果 | 当前状态\r\n"+String.Join("\r\n",rows.Where(r=>r.IsBound).Select(r=>r.Key+" | "+r.Name+" | "+
            (r.BindingIndex<0?r.State:!r.Modifier?"单次"+(r.Locked?"（"+r.State+"）":""):r.Pending?"待确认":r.Locked?"关闭（"+r.State+"）":r.Active?"已开启"+r.Suffix:"关闭")))
            +"\r\n键按钮：左键展开两列，右键显隐底栏。";
    }
}

internal sealed class OverlayHotkeyBar : Control
{
    public OverlayShortcutInfo.Row[] Items {get;private set;}
    public int More {get;private set;}
    bool allowed;
    string signature="";
    const TextFormatFlags Single=TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
    public OverlayHotkeyBar()
    {
        Items=new OverlayShortcutInfo.Row[0];Dock=DockStyle.Fill;Margin=Padding.Empty;BackColor=DungeonTheme.Night;
        Font=new Font(DungeonTheme.LabelType.FontFamily,8.0f,FontStyle.Regular);TabStop=false;
        AccessibleName="常驻修改器热键条";
        SetStyle(ControlStyles.UserPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.ResizeRedraw,true);
    }
    public int HeightAt(int width){return Math.Max(Font.Height+6,20);}
    public void Bind(OverlayShortcutInfo.Row[] rows,int[] pins,bool canModify)
    {
        Items=OverlayHotkeyFooter.Select(rows,pins);More=OverlayHotkeyFooter.Overflow(rows,Items);allowed=canModify;
        string key=String.Join("/",Items.Select(r=>r.Text+r.Suffix+r.Active+r.Pending))+":"+More+":"+allowed;
        if(key==signature)return;signature=key;
        AccessibleDescription=Items.Length==0?(More>0?"所选常驻项未绑定，其他已绑定 "+More+" 项":"暂无已绑定的修改器热键"):String.Join("；",Items.Select(r=>r.Text));
        Invalidate();
    }
    public static Color Ink(OverlayShortcutInfo.Row row,bool canModify)
    {return !canModify?Color.FromArgb(91,86,80):row.Active&&!row.Locked&&!row.Pending?Color.FromArgb(251,191,36):Color.FromArgb(123,116,105);}
    public Rectangle[] CellsAt(int width)
    {
        width=Math.Max(0,width);int left=Math.Min(5,width),right=Math.Max(left,width-5);
        int tail=More>0?Math.Min(Math.Max(0,right-left),TextRenderer.MeasureText("· +"+More,Font).Width+3):0;
        int available=Math.Max(0,right-left-tail),count=Items.Length;
        var result=new List<Rectangle>();
        // Equal cells guarantee that long key chords cannot steal space from +N.
        for(int i=0;i<count;i++)result.Add(new Rectangle(left+available*i/count,0,available*(i+1)/count-available*i/count,HeightAt(width)));
        if(More>0)result.Add(new Rectangle(right-tail,0,tail,HeightAt(width)));
        return result.ToArray();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using(var border=new Pen(DungeonTheme.Edge))e.Graphics.DrawLine(border,5,0,Math.Max(5,Width-5),0);
        var cells=CellsAt(Width);
        for(int i=0;i<Items.Length;i++)
        {
            var cell=cells[i];cell.Height=ClientSize.Height;
            TextRenderer.DrawText(e.Graphics,(i>0?"· ":"")+OverlayHotkeyFooter.ShortCaption(Items[i]),Font,cell,Ink(Items[i],allowed),Single);
        }
        if(More>0){var tail=cells[cells.Length-1];tail.Height=ClientSize.Height;TextRenderer.DrawText(e.Graphics,"· +"+More,Font,tail,allowed?Color.FromArgb(123,116,105):Color.FromArgb(91,86,80),Single);}
        else if(Items.Length==0)TextRenderer.DrawText(e.Graphics,"未绑定修改热键 · 在主面板设置",Font,new Rectangle(5,0,Math.Max(0,Width-10),Height),allowed?Color.FromArgb(123,116,105):Color.FromArgb(91,86,80),Single);
    }
    protected override void Dispose(bool disposing){if(disposing)Font.Dispose();base.Dispose(disposing);}
}

internal sealed partial class PanelWindow
{
    readonly OverlayHotkeyBar compactHotkeyBar=new OverlayHotkeyBar();
    TableLayoutPanel compactHost;
    string compactHotkeyTip="";
    void MountCompactFooter(TableLayoutPanel layout)
    {
        compactHost=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=1,RowCount=2,Margin=Padding.Empty,Padding=Padding.Empty,BackColor=DungeonTheme.Night,Visible=false};
        compactHost.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        compactHost.RowStyles.Add(new RowStyle(SizeType.Percent,100));
        compactHost.RowStyles.Add(new RowStyle(SizeType.Absolute,compactHotkeyBar.HeightAt(430)));
        layout.Margin=Padding.Empty;
        compactHost.Controls.Add(layout,0,0);compactHost.Controls.Add(compactHotkeyBar,0,1);
        compactHost.ContextMenuStrip=compactMenu;layout.ContextMenuStrip=compactMenu;compactHotkeyBar.ContextMenuStrip=compactMenu;
        Controls.Add(compactHost);
        RefreshCompactHotkeyBar();
    }
    void RefreshCompactHotkeyBar()
    {
        var rows=CompactShortcutRows();
        compactHotkeyBar.Bind(rows,userSettings.CompactPinnedHotkeys,MutationAllowed);
        string tip=OverlayHotkeyFooter.FullTable(rows);
        if(compactHotkeyTip!=tip)
        {
            compactHotkeyTip=tip;compactTips.SetToolTip(compactHotkeyBar,tip);compactTips.SetToolTip(compactKeysToggle,tip);
        }
        int height=userSettings.CompactHotkeyBarVisible?compactHotkeyBar.HeightAt(ClientSize.Width):0;
        if(compactHost!=null){compactHost.RowStyles[1].Height=height;compactHotkeyBar.Visible=height>0;}
    }
    void SetCompactHotkeyBarVisible(bool visible)
    {
        userSettings.CompactHotkeyBarVisible=visible;userSettings.Changed();
        UpdateCompactSettingsMirror();RefreshCompactHotkeyBar();RefreshCompact();
    }
    void RefreshHotkeyPreferences()
    {UpdateFooterPinLabels();RefreshCompactHotkeyBar();RefreshCompact();}
}
